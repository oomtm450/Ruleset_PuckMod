using Codebase;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using static oomtm450PuckMod_Sounds.SoundsSystem;

namespace oomtm450PuckMod_Sounds {
    internal class SoundsSystem : MonoBehaviour {
        #region Constants
        private const string SOUND_EXTENSION = ".ogg";

        private const string SOUNDS_SETTINGS_FILENAME = "settings.json";

        private const float DEFAULT_SOUND_VOLUME = 1f;

        private static float DEFAULT_HORN_VOLUME = DEFAULT_SOUND_VOLUME;

        private const int DEFAULT_SOUND_WEIGHT = 60;

        private const float DEFAULT_SOUND_DELAY = 0;
        #endregion

        #region Fields
        private readonly LockDictionary<string, GameObject> _soundObjects = new LockDictionary<string, GameObject>();
        private readonly LockList<AudioClip> _audioClips = new LockList<AudioClip>();
        private readonly LockDictionary<string, SoundSettings> _soundSettings = new LockDictionary<string, SoundSettings>();

        private static SynchronizationContext _mainThreadContext;

        private AudioSource _currentAudioSource = null;

        private static string _lastRandomSound = "";

        private static Dictionary<SoundType, string> _lastRandomSoundPerType = new Dictionary<SoundType, string>();

        private int _isLoadingValue = 0;

        private readonly object _soundsLock = new object();

        private readonly LockDictionary<string, AudioClip> _pendingHornClips = new LockDictionary<string, AudioClip>();

        /// <summary>
        /// Const string, key of the horn played at the blue goal (when red scores).
        /// </summary>
        internal const string BLUE_GOAL_HORN_KEY = "Blue Goal";

        /// <summary>
        /// Const string, key of the horn played at the red goal (when blue scores).
        /// </summary>
        internal const string RED_GOAL_HORN_KEY = "Red Goal";

        private static AudioSource _blueGoalHornAudioSource = null;

        private static AudioSource _redGoalHornAudioSource = null;

        private static float _lastHornsAudioSourceSearchTime = float.MinValue;
        #endregion

        #region Properties
        internal LockWeightedList<string> FaceoffMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> BlueGoalMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> RedGoalMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> BetweenPeriodsMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> WarmupMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> LastMinuteMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> FirstFaceoffMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> SecondFaceoffMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> GameOverMusicList { get; set; } = new LockWeightedList<string>();
        internal LockWeightedList<string> PowerplayMusicList { get; set; } = new LockWeightedList<string>();

        internal LockList<string> Errors { get; } = new LockList<string>();

        internal LockList<string> Warnings { get; } = new LockList<string>();

        private bool IsLoading {
            get { return Interlocked.CompareExchange(ref _isLoadingValue, 1, 1) == 1; }
            set {
                if (value)
                    Interlocked.CompareExchange(ref _isLoadingValue, 1, 0);
                else
                    Interlocked.CompareExchange(ref _isLoadingValue, 0, 1);
            }
        }
        #endregion

        #region Methods/Functions
        private void Awake() {
            _mainThreadContext = SynchronizationContext.Current;
        }

        internal void SetGoalHornForNext(string clipName, PlayerTeam team) {
            if (string.IsNullOrEmpty(clipName))
                return;

            AudioClip clip = _audioClips.FirstOrDefault(x => x.name == clipName);
            if (clip == null)
                return;

            string targetGoalName = team == PlayerTeam.Blue ? RED_GOAL_HORN_KEY : BLUE_GOAL_HORN_KEY;
            _pendingHornClips.AddOrUpdate(targetGoalName, clip);
        }

        internal bool TryApplyPendingHorn(AudioSource audioSource, string goalHornKey) {
            if (_pendingHornClips.TryGetValue(goalHornKey, out AudioClip clip) && clip != null) {
                audioSource.clip = clip;
                _pendingHornClips.AddOrUpdate(goalHornKey, null);
                return true;
            }

            audioSource.clip = null;
            return false;
        }

        internal bool LoadSounds(bool setCustomGoalHorns, string path) {
            try {
                if (IsLoading)
                    return false;

                if (Sounds.ClientConfig.DisableMod)
                    return true;

                IsLoading = true;

                if (_audioClips.Count == 0)
                    DontDestroyOnLoad(gameObject);

                string[] splittedPath = new string[] { path, };
                if (path.Contains('/')) // Linux path
                    splittedPath = path.Split('/');
                else // Windows path
                    splittedPath = path.Split('\\');

                string fullPath = SystemFunc.ResolveModContentPath(path);

                if (!Directory.Exists(fullPath)) {
                    Logging.LogError($"Sounds not found at: {fullPath}", Sounds.ClientConfig);
                    IsLoading = false;
                    return true;
                }

                Logging.Log($"{nameof(LoadSounds)} launching {nameof(GetAudioClipsAsync)}. ({fullPath})", Sounds.ClientConfig);
                _ = GetAudioClipsAsync(fullPath, setCustomGoalHorns, destroyCancellationToken);
            }
            catch (Exception ex) {
                Logging.LogError($"Error loading Sounds {path}.\n{ex}", Sounds.ClientConfig);
                IsLoading = false;
            }

            return true;
        }

        internal void DestroyGameObjects() {
            while (_soundObjects.Count != 0) {
                var soundObject = _soundObjects.First();
                _soundObjects.Remove(soundObject.Key);
                Destroy(soundObject.Value);
            }

            while (_audioClips.Count != 0) {
                var audioClip = _audioClips.First();
                _audioClips.Remove(audioClip);
                Destroy(audioClip);
            }

            Destroy(gameObject);
        }

        /// <summary>
        /// Function that downloads the streamed audio clips from the mods' folder using WebRequest locally.
        /// </summary>
        /// <param name="path">String, full path to the directory containing the sounds to load.</param>
        /// <param name="setCustomGoalHorns">Bool, true if the custom goal horns has to be set.</param>
        /// <param name="setCustomGoalHorns">Bool, true if the custom goal horns has to be set.</param>
        /// <returns>IEnumerator, enumerator used by the Coroutine to load the audio clips.</returns>
        private async Awaitable GetAudioClipsAsync(string path, bool setCustomGoalHorns, CancellationToken cancellationToken) {
            await Awaitable.BackgroundThreadAsync();

            IEnumerable<string> files = null;

            bool tryGetFiles = true;
            int tryGetFilesCount = 0;
            string jsonPath = "";
            Dictionary<string, SoundSettings> currentConfig = new Dictionary<string, SoundSettings>();
            bool currentConfigWasEmpty = true;
            while (tryGetFiles) {
                tryGetFiles = false;

                try {
                    files = Directory.GetFiles(path, "*" + SOUND_EXTENSION, SearchOption.AllDirectories);
                }
                catch (Exception ex) {
                    tryGetFiles = true;
                    Warnings.Add($"Sounds.{nameof(GetAudioClipsAsync)} 1 : {ex}");
                }

                try {
                    jsonPath = Path.Combine(path, SOUNDS_SETTINGS_FILENAME);

                    if (File.Exists(jsonPath)) {
                        string settingsFileContent = File.ReadAllText(jsonPath);
                        if (!string.IsNullOrEmpty(settingsFileContent)) {
                            currentConfig = settingsFileContent.ToSoundSettings();
                            if (currentConfig.Count != 0) {
                                currentConfigWasEmpty = false;

                                foreach (string key in new List<string>(currentConfig.Keys)) {
                                    if (string.IsNullOrEmpty(key))
                                        continue;

                                    SoundSettings soundSetting = currentConfig[key];
                                    currentConfig[key] = new SoundSettings {
                                        Weight = soundSetting.Weight ?? DEFAULT_SOUND_WEIGHT,
                                        Volume = soundSetting.Volume ?? DEFAULT_SOUND_VOLUME,
                                        Delay = soundSetting.Delay ?? DEFAULT_SOUND_DELAY,
                                    };
                                }
                            }
                        }
                    }
                }
                catch (Exception ex) {
                    tryGetFiles = true;
                    Warnings.Add($"Sounds.{nameof(GetAudioClipsAsync)} 2 : {ex}");
                }

                if (tryGetFiles) {
                    await Awaitable.BackgroundThreadAsync();
                    IsLoading = false;
                    await Awaitable.MainThreadAsync();
                    Warnings.Add($"{nameof(tryGetFilesCount)} has gone over the threshold, check the other warnings.");
                    return;
                }

                if (tryGetFiles)
                    await Task.Delay(1000, cancellationToken);
            }

            await Awaitable.MainThreadAsync();

            try {
                foreach (string key in currentConfig.Keys) {
                    if (string.IsNullOrEmpty(key))
                        continue;

                    _soundSettings.AddOrUpdate(key, currentConfig[key]);
                }
            }
            catch (Exception ex) {
                Warnings.Add($"Sounds.{nameof(GetAudioClipsAsync)} 4 : {ex}");
            }

            try {
                if (!string.IsNullOrEmpty(jsonPath)) {
                    if (!currentConfigWasEmpty && !Sounds.ClientConfig.ForceSaveMusicPacksSettings)
                        File.WriteAllText(jsonPath, currentConfig.ToDictionary((x) => x.Key, (x) => x.Value).ToJSON());
                }
            }
            catch (Exception ex) {
                Warnings.Add($"Sounds.{nameof(GetAudioClipsAsync)} 5 : {ex}");
            }

            try {
                foreach (string file in files) {
                    await CreateAudioClipAsync(file, cancellationToken);
                    await Awaitable.NextFrameAsync(cancellationToken);
                }
            }
            catch (Exception ex) {
                Warnings.Add($"Sounds.{nameof(GetAudioClipsAsync)} 6 : {ex}");
            }

            try {
                if (!string.IsNullOrEmpty(jsonPath) && Sounds.ClientConfig.ForceSaveMusicPacksSettings)
                    File.WriteAllText(jsonPath, _soundSettings.ToDictionary((x) => x.Key, (x) => x.Value).ToJSON());
            }
            catch (Exception ex) {
                Warnings.Add($"Sounds.{nameof(GetAudioClipsAsync)} 7 : {ex}");
            }

            try {
                if (setCustomGoalHorns)
                    SetGoalHorns();
            }
            catch (Exception ex) {
                Errors.Add($"Sounds.{nameof(GetAudioClipsAsync)} 8 : {ex}");
            }

            try {
                // Reorder all lists to get the same index values for all players.
                ReorderAllLists();
            }
            catch (Exception ex) {
                Errors.Add($"Sounds.{nameof(GetAudioClipsAsync)} 9 : {ex}");
            }

            await Awaitable.BackgroundThreadAsync();
            IsLoading = false;
            await Awaitable.MainThreadAsync();
        }

        private async Awaitable CreateAudioClipAsync(string file, CancellationToken cancellationToken = default) {
            await Awaitable.MainThreadAsync();

            string filePath = new Uri(Path.GetFullPath(file)).LocalPath;
            if (Path.GetExtension(filePath).ToLowerInvariant() != SOUND_EXTENSION) {
                await Awaitable.NextFrameAsync(cancellationToken);
                return;
            }

            string clipName = filePath.Substring(filePath.LastIndexOf('\\') + 1, filePath.Length - filePath.LastIndexOf('\\') - 1).Replace(SOUND_EXTENSION, "");

            if (string.IsNullOrEmpty(clipName)) {
                await Awaitable.NextFrameAsync(cancellationToken);
                return;
            }

            if (!_soundSettings.TryGetValue(clipName, out SoundSettings clipSettings)) {
                clipSettings = new SoundSettings {
                    Weight = DEFAULT_SOUND_WEIGHT,
                    Volume = DEFAULT_SOUND_VOLUME,
                    Delay = DEFAULT_SOUND_DELAY,
                    FilePath = filePath,
                };
                _soundSettings.Add(clipName, clipSettings);
            }
            else {
                if (clipSettings.Weight <= 0)
                    return;

                clipSettings.FilePath = filePath;
            }

            AddClipNameToCorrectList(clipName, (int)clipSettings.Weight);

            if (!AudioHasToBePreloaded(clipName))
                return;

            await WebRequestAudioClipAsync(clipName, new Uri(clipSettings.FilePath), cancellationToken);
        }

        private async Awaitable WebRequestAudioClipAsync(string clipName, Uri fileUri, CancellationToken cancellationToken = default) {
            if (fileUri == null || string.IsNullOrEmpty(fileUri.AbsoluteUri) || fileUri.AbsoluteUri.EndsWith('/') || fileUri.AbsoluteUri.EndsWith('\\')) {
                Errors.Add($"{nameof(WebRequestAudioClipAsync)}: empty/invalid URI for \"{clipName}\".");
                return;
            }

            await Awaitable.MainThreadAsync();

            using (UnityWebRequest webRequest = UnityWebRequestMultimedia.GetAudioClip(fileUri, AudioType.OGGVORBIS)) {
                DownloadHandlerAudioClip downloadHandler = (DownloadHandlerAudioClip)webRequest.downloadHandler;

                downloadHandler.streamAudio = true;

                var asyncOp = webRequest.SendWebRequest();

                while (!asyncOp.isDone) {
                    if (cancellationToken.IsCancellationRequested) {
                        await Awaitable.BackgroundThreadAsync();
                        IsLoading = false;
                        await Awaitable.MainThreadAsync();
                        return;
                    }

                    await Awaitable.WaitForSecondsAsync(0.1f, cancellationToken);
                }

                if (webRequest.result != UnityWebRequest.Result.Success)
                    Warnings.Add($"{nameof(WebRequestAudioClipAsync)} {nameof(webRequest)}.{nameof(webRequest.result)} was not {nameof(UnityWebRequest.Result.Success)}. ({fileUri.AbsoluteUri})\n{webRequest.error}");
                else {
                    try {
                        AudioClip clip = downloadHandler.audioClip;

                        if (!clip) {
                            Errors.Add($"Sounds.{nameof(GetAudioClipsAsync)} clip null {clipName}.");
                            RemoveClip(clipName);
                            return;
                        }

                        clip.name = clipName;

                        DontDestroyOnLoad(clip);
                        _audioClips.Add(clip);
                    }
                    catch (Exception ex) {
                        Errors.Add($"Sounds.{nameof(GetAudioClipsAsync)} 3 : {ex}");

                        RemoveClip(clipName);

                        await Awaitable.BackgroundThreadAsync();
                        IsLoading = false;
                        await Awaitable.MainThreadAsync();
                        return;
                    }
                }
            }
        }

        private void RemoveClip(string clipName) {
            FaceoffMusicList.Remove(clipName);
            BlueGoalMusicList.Remove(clipName);
            RedGoalMusicList.Remove(clipName);
            BetweenPeriodsMusicList.Remove(clipName);
            WarmupMusicList.Remove(clipName);
            LastMinuteMusicList.Remove(clipName);
            FirstFaceoffMusicList.Remove(clipName);
            SecondFaceoffMusicList.Remove(clipName);
            GameOverMusicList.Remove(clipName);
            PowerplayMusicList.Remove(clipName);
        }

        private bool AudioHasToBePreloaded(string clipName) {
            if (!Sounds.ClientConfig.LazyLoading)
                return true;
            if (clipName.Contains(Codebase.SoundsSystem.GOAL_HORN))
                return true;

            return false;
        }

        private void AddClipNameToCorrectList(string clipName, int weight = DEFAULT_SOUND_WEIGHT) {
            if (clipName.Contains(Codebase.SoundsSystem.FACEOFF_MUSIC))
                FaceoffMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.BLUE_GOAL_MUSIC))
                BlueGoalMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.RED_GOAL_MUSIC))
                RedGoalMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.BETWEEN_PERIODS_MUSIC))
                BetweenPeriodsMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.WARMUP_MUSIC))
                WarmupMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.LAST_MINUTE_MUSIC))
                LastMinuteMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.FIRST_FACEOFF_MUSIC))
                FirstFaceoffMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.SECOND_FACEOFF_MUSIC))
                SecondFaceoffMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.GAMEOVER_MUSIC))
                GameOverMusicList.Add(clipName, weight);
            if (clipName.Contains(Codebase.SoundsSystem.POWERPLAY_MUSIC))
                PowerplayMusicList.Add(clipName, weight);
        }

        internal async Awaitable PlayAsync(string name, string type, float vol = float.MaxValue, float delay = 0, bool loop = false, bool oneShot = false,
            bool cancelPlaying = false) {
            await Awaitable.MainThreadAsync();

            if (string.IsNullOrEmpty(name))
                return;

            if ((type == Codebase.SoundsSystem.MUSIC || type == Codebase.SoundsSystem.GOAL_MUSIC) && !Sounds.ClientConfig.Music)
                return;

            SoundSettings soundSettings = null;
            float volModifier = DEFAULT_SOUND_VOLUME;
            float delayModifier = DEFAULT_SOUND_DELAY;
            if (_soundSettings.TryGetValue(name, out soundSettings)) {
                volModifier = (float)soundSettings.Volume;
                delayModifier = (float)soundSettings.Delay;
            }
            else
                return;

            AudioClip clip = _audioClips.FirstOrDefault(x => x.name == name);
            if (clip == null) {
                if (!Sounds.ClientConfig.LazyLoading)
                    return;

                if (string.IsNullOrEmpty(soundSettings.FilePath)) {
                    Errors.Add($"{nameof(PlayAsync)}: \"{name}\" has no {nameof(soundSettings.FilePath)} (stale settings.json entry, file missing on disk).");
                    return;
                }

                await WebRequestAudioClipAsync(name, new Uri(soundSettings.FilePath));
                clip = _audioClips.FirstOrDefault(x => x.name == name);
                if (clip == null)
                    return;
            }

            if (!_soundObjects.TryGetValue(type, out GameObject soundObject)) {
                soundObject = new GameObject(type);
                DontDestroyOnLoad(soundObject);
                DontDestroyOnLoad(soundObject.AddComponent<AudioSource>());
                _soundObjects.Add(type, soundObject);
            }

            lock (_soundsLock) {
                AudioSource audioSource = soundObject.GetComponent<AudioSource>();

                audioSource.loop = loop;
                delay += delayModifier;

                _currentAudioSource = audioSource;

                if (vol == float.MaxValue)
                    vol = 1f;

                vol *= SettingsManager.GlobalVolume * volModifier;

                if (type == Codebase.SoundsSystem.MUSIC || type == Codebase.SoundsSystem.GOAL_MUSIC) {
                    _currentAudioSource = audioSource;

                    audioSource.priority = 0;
                }
                else {
                    _currentAudioSource = null;

                    vol *= SettingsManager.GameVolume;
                }

                if (!audioSource.isPlaying) {
                    audioSource.clip = clip;
                    audioSource.volume = vol;
                    if (delay <= 0)
                        audioSource.Play();
                    else if (!oneShot)
                        audioSource.PlayDelayed(delay);
                    else
                        audioSource.PlayOneShot(clip, vol);
                }
                else {
                    if (cancelPlaying)
                        audioSource.Stop();

                    _ = ApplyPendingClipWhenIdleAsync(audioSource, clip, true, delay, oneShot, vol);
                }
            }
        }

        internal void Stop(string type) {
            if (string.IsNullOrEmpty(type) || !_soundObjects.TryGetValue(type, out GameObject soundObject))
                return;

            if (_mainThreadContext == null) {
                Errors.Add($"{nameof(_mainThreadContext)} was not initialized on the main thread.");
                return;
            }

            _mainThreadContext.Post(_ => {
                try {
                    lock (_soundsLock) {
                        AudioSource audioSource = soundObject.GetComponent<AudioSource>();
                        if (audioSource.isPlaying)
                            audioSource.Stop();
                    }
                }
                catch (Exception ex) {
                    Errors.Add($"Error in {nameof(SoundsSystem)}.{nameof(Stop)} ({type}).\n{ex}");
                }
            }, null);
        }

        /// <summary>
        /// Method that stops all sound and music.
        /// </summary>
        internal void StopAll() {
            if (_mainThreadContext == null) {
                Errors.Add($"{nameof(_mainThreadContext)} was not initialized on the main thread.");
                return;
            }

            _mainThreadContext.Post(_ => {
                try {
                    lock (_soundsLock) {
                        foreach (GameObject soundObject in _soundObjects.Values) {
                            AudioSource audioSource = soundObject.GetComponent<AudioSource>();
                            if (audioSource.isPlaying)
                                audioSource.Stop();
                        }
                    }
                }
                catch (Exception ex) {
                    Errors.Add($"Error in {nameof(SoundsSystem)}.{nameof(StopAll)} _mainThreadContext.Post.\n{ex}");
                }
            }, null);
        }

        internal void ChangeVolume(float vol, bool applyGlobalVolume = true) {
            if (_currentAudioSource == null)
                return;

            if (applyGlobalVolume)
                vol = SettingsManager.GlobalVolume * vol;

            _currentAudioSource.volume = vol;
        }

        internal static void ChangeHornVolume(float hornVol, AudioSource hornAudioSource) {
            hornAudioSource.volume = DEFAULT_HORN_VOLUME * hornVol;
        }

        internal static void ChangeHornsVolume(float hornVol, List<AudioSource> hornsAudioSource) {
            foreach (AudioSource hornAudioSource in hornsAudioSource) {
                if (hornAudioSource)
                    ChangeHornVolume(hornVol, hornAudioSource);
            }
        }

        internal static string GetRandomSound(LockWeightedList<string> soundList, SoundType type = SoundType.None, int? seed = null) {
            soundList = new LockWeightedList<string>(soundList, soundList.GetWeightOf);
            int soundListCount = soundList.Count();

            string lastRandomSoundOfType = "";
            if (type != SoundType.None)
                _lastRandomSoundPerType.TryGetValue(type, out lastRandomSoundOfType);

            if (soundListCount == 0)
                return "";
            else if (soundListCount == 1)
                return soundList.First();
            else if (soundListCount == 2) {
                string _sound = soundList.First();
                if (_sound != _lastRandomSound && _sound != lastRandomSoundOfType)
                    _lastRandomSound = _sound;
                else
                    _lastRandomSound = _sound = soundList.ElementAt(1);

                if (type != SoundType.None) {
                    if (!_lastRandomSoundPerType.TryAdd(type, _lastRandomSound))
                        _lastRandomSoundPerType[type] = _lastRandomSound;
                }

                return _sound;
            }

            string sound = _lastRandomSound;

            if (seed != null)
                soundList.SetRandomSeed((int)seed);

            while (string.IsNullOrEmpty(sound) || sound == _lastRandomSound || sound == lastRandomSoundOfType) {
                sound = soundList.Next();
                soundList.Remove(sound);
            }

            _lastRandomSound = sound;
            if (type != SoundType.None) {
                if (!_lastRandomSoundPerType.TryAdd(type, _lastRandomSound))
                    _lastRandomSoundPerType[type] = _lastRandomSound;
            }

            return sound;
        }

        /// <summary>
        /// Method that sets the custom goal horns.
        /// </summary>
        internal void SetGoalHorns() {
            (AudioSource blueGoalAudioSource, AudioSource redGoalAudioSource) = GetHornsAudioSource(Errors);
            if (blueGoalAudioSource == null || redGoalAudioSource == null)
                return;

            try {
                _pendingHornClips.AddOrUpdate(BLUE_GOAL_HORN_KEY, _audioClips.FirstOrDefault(x => x.name.Contains(Codebase.SoundsSystem.RED_GOAL_HORN)));
                blueGoalAudioSource.maxDistance = 400f;
                DEFAULT_HORN_VOLUME = blueGoalAudioSource.volume;

                _pendingHornClips.AddOrUpdate(RED_GOAL_HORN_KEY, _audioClips.FirstOrDefault(x => x.name.Contains(Codebase.SoundsSystem.BLUE_GOAL_HORN)));
                redGoalAudioSource.maxDistance = 400f;

                ChangeHornsVolume(Sounds.ClientConfig.HornVolume, new List<AudioSource> { blueGoalAudioSource, redGoalAudioSource, });
            }
            catch (Exception ex) {
                Errors.Add($"Error in {nameof(SoundsSystem)}.{nameof(SetGoalHorns)} _mainThreadContext.Post.\n{ex}");
            }
        }

        /// <summary>
        /// Function that returns the audio sources of the goal horns of the current level.
        /// </summary>
        /// <param name="errors">LockList of string, list where to add the errors, or null.</param>
        /// <returns>(AudioSource, AudioSource), audio sources of the blue goal and red goal horns, or nulls if there is no level.</returns>
        internal static (AudioSource BlueGoalAudioSource, AudioSource RedGoalAudioSource) GetHornsAudioSource(LockList<string> errors = null) {
            if (_blueGoalHornAudioSource && _redGoalHornAudioSource)
                return (_blueGoalHornAudioSource, _redGoalHornAudioSource);

            _blueGoalHornAudioSource = null;
            _redGoalHornAudioSource = null;

            // Searching for the level is costly, so don't do it more than once per second.
            if (errors == null && Time.unscaledTime - _lastHornsAudioSourceSearchTime < 1f)
                return (null, null);
            _lastHornsAudioSourceSearchTime = Time.unscaledTime;

            Level level = FindFirstObjectByType<Level>();
            if (!level)
                return (null, null);

            try {
                SynchronizedAudio blueGoalSound = SystemFunc.GetPrivateField<SynchronizedAudio>(typeof(Level), level, "blueGoalSound");
                SynchronizedAudio redGoalSound = SystemFunc.GetPrivateField<SynchronizedAudio>(typeof(Level), level, "redGoalSound");

                if (!blueGoalSound || !redGoalSound) {
                    errors?.Add("Cant't find the goal sounds of the level !");
                    return (null, null);
                }

                _blueGoalHornAudioSource = blueGoalSound.GetComponent<AudioSource>();
                _redGoalHornAudioSource = redGoalSound.GetComponent<AudioSource>();
            }
            catch (Exception ex) {
                errors?.Add($"Cant't find the goal sounds of the level !\n{ex}");
                return (null, null);
            }

            if (!_blueGoalHornAudioSource || !_redGoalHornAudioSource) {
                errors?.Add("Cant't find the AudioSource of the goal sounds of the level !");
                _blueGoalHornAudioSource = null;
                _redGoalHornAudioSource = null;
            }

            return (_blueGoalHornAudioSource, _redGoalHornAudioSource);
        }

        /// <summary>
        /// Function that returns the goal horn key of an audio source.
        /// </summary>
        /// <param name="audioSource">AudioSource, audio source to check.</param>
        /// <returns>String, BLUE_GOAL_HORN_KEY, RED_GOAL_HORN_KEY, or null if the audio source is not a goal horn.</returns>
        internal static string GetGoalHornKey(AudioSource audioSource) {
            if (!audioSource)
                return null;

            (AudioSource blueGoalAudioSource, AudioSource redGoalAudioSource) = GetHornsAudioSource();
            if (blueGoalAudioSource && audioSource == blueGoalAudioSource)
                return BLUE_GOAL_HORN_KEY;
            if (redGoalAudioSource && audioSource == redGoalAudioSource)
                return RED_GOAL_HORN_KEY;

            return null;
        }

        internal static string FormatSoundStrForCommunication(string sound, string chosenClipName = "") {
            if (!string.IsNullOrEmpty(chosenClipName))
                sound += $";{chosenClipName}";
            else
                sound += $";{new System.Random().Next(0, 100000)}";
            return sound;
        }

        private async Awaitable ApplyPendingClipWhenIdleAsync(AudioSource audioSource, AudioClip clip, bool play = false, float delay = 0, bool oneShot = false,
            float vol = float.MaxValue) {
            while (audioSource != null && audioSource.isPlaying)
                await Awaitable.NextFrameAsync();

            if (audioSource == null || clip == null)
                return;

            if (vol == float.MaxValue)
                vol = SettingsManager.GlobalVolume;

            audioSource.clip = clip;
            audioSource.volume = vol;

            if (play) {
                if (delay <= 0)
                    audioSource.Play();
                else if (!oneShot)
                    audioSource.PlayDelayed(delay);
                else {
                    if (vol == float.MaxValue)
                        audioSource.PlayOneShot(clip);
                    else
                        audioSource.PlayOneShot(clip, vol);
                }
            }
        }

        private void ReorderAllLists() {
            FaceoffMusicList = new LockWeightedList<string>(FaceoffMusicList.OrderBy(x => x), FaceoffMusicList.GetWeightOf);
            BlueGoalMusicList = new LockWeightedList<string>(BlueGoalMusicList.OrderBy(x => x), BlueGoalMusicList.GetWeightOf);
            RedGoalMusicList = new LockWeightedList<string>(RedGoalMusicList.OrderBy(x => x), RedGoalMusicList.GetWeightOf);
            BetweenPeriodsMusicList = new LockWeightedList<string>(BetweenPeriodsMusicList.OrderBy(x => x), BetweenPeriodsMusicList.GetWeightOf);
            WarmupMusicList = new LockWeightedList<string>(WarmupMusicList.OrderBy(x => x), WarmupMusicList.GetWeightOf);
            LastMinuteMusicList = new LockWeightedList<string>(LastMinuteMusicList.OrderBy(x => x), LastMinuteMusicList.GetWeightOf);
            FirstFaceoffMusicList = new LockWeightedList<string>(FirstFaceoffMusicList.OrderBy(x => x), FirstFaceoffMusicList.GetWeightOf);
            SecondFaceoffMusicList = new LockWeightedList<string>(SecondFaceoffMusicList.OrderBy(x => x), SecondFaceoffMusicList.GetWeightOf);
            GameOverMusicList = new LockWeightedList<string>(GameOverMusicList.OrderBy(x => x), GameOverMusicList.GetWeightOf);
            PowerplayMusicList = new LockWeightedList<string>(PowerplayMusicList.OrderBy(x => x), PowerplayMusicList.GetWeightOf);
        }
        #endregion

        internal class SoundSettings {
            public float? Volume { get; set; } = DEFAULT_SOUND_VOLUME;

            public int? Weight { get; set; } = DEFAULT_SOUND_WEIGHT;

            public float? Delay { get; set; } = DEFAULT_SOUND_DELAY;

            [JsonIgnore]
            public string FilePath { get; set; } = "";
        }

        internal enum SoundType {
            None = 0,
            Faceoff = 1,
            BetweenPeriods = 2,
            Warmup = 3,
            RedGoal = 4,
            BlueGoal = 5,
            FirstFaceoff = 6,
            SecondFaceoff = 7,
            LastMinuteFaceoff = 8,
            Powerplay = 9,
        }
    }

    internal static class SoundSettingsExtension {
        /// <summary>
        /// Function that serialize the config object.
        /// </summary>
        /// <returns>String, serialized config.</returns>
        internal static string ToJSON(this Dictionary<string, SoundSettings> soundSettings) => JsonConvert.SerializeObject(soundSettings, Formatting.Indented);

        /// <summary>
        /// Function that unserialize a ServerConfig.
        /// </summary>
        /// <param name="json">String, JSON that is the serialized ServerConfig.</param>
        /// <returns>ServerConfig, unserialized ServerConfig.</returns>
        internal static Dictionary<string, SoundSettings> ToSoundSettings(this string json) => JsonConvert.DeserializeObject<Dictionary<string, SoundSettings>>(json);
    }
}
