using Codebase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace oomtm450PuckMod_Ruleset {
    /// <summary>
    /// Class containing code for the 2D UI ref.
    /// </summary>
    internal class RefSignals : MonoBehaviour {
        #region Constants
        private const string IMAGES_FOLDER_PATH_1 = "images";
        private const string IMAGES_FOLDER_PATH_2 = "refsignals";
        private const string IMAGE_EXTENSION = ".png";

        private const string REF_SIGNAL = "refsignal";
        private const string SHOW_SIGNAL = "show" + REF_SIGNAL;
        internal const string STOP_SIGNAL = "stop" + REF_SIGNAL;
        internal const string RED = "r";
        internal const string BLUE = "b";
        internal const string SHOW_SIGNAL_BLUE = SHOW_SIGNAL + BLUE;
        internal const string STOP_SIGNAL_BLUE = STOP_SIGNAL + BLUE;
        internal const string SHOW_SIGNAL_RED = SHOW_SIGNAL + RED;
        internal const string STOP_SIGNAL_RED = STOP_SIGNAL + RED;

        private const string LINESMAN = "linesman";
        private const string REF = "ref";
        internal const string ALL = "all";

        internal const string OFFSIDE_LINESMAN = "offside_" + LINESMAN;
        internal const string ICING_LINESMAN = "icing_" + LINESMAN;
        internal const string HIGHSTICK_LINESMAN = "highstick_" + LINESMAN;
        internal const string HIGHSTICK_REF = "highstick_" + REF;
        internal const string INTERFERENCE_REF = "interference_" + REF;

        private const string SIGNAL_LABEL = REF_SIGNAL + "label";
        internal const string SIGNAL_LABEL_BLUE = SIGNAL_LABEL + BLUE;
        internal const string SIGNAL_LABEL_RED = SIGNAL_LABEL + RED;

        /// <summary>
        /// Char, separator between the signal and the seed of its ref sound in the data of a signal, like the music.
        /// </summary>
        internal const char SIGNAL_SEED_SEPARATOR = ';';
        /// <summary>
        /// Char, separator between the signal and the label in the data of a signal label.
        /// </summary>
        internal const char SIGNAL_LABEL_SEPARATOR = '|';
        private const string LABELS_SEPARATOR = ", ";

        private const float IMAGE_SIZE = 300f;
        private const float LABEL_MARGIN = 4f;

        /// <summary>
        /// Dictionary of string and string, label to write under a signal (key is the first part of the name of the signal) when the server didn't send a label for it.
        /// </summary>
        private static readonly Dictionary<string, string> DEFAULT_LABELS = new Dictionary<string, string> {
            { "offside", "Offsides" },
            { "icing", "Icing" },
            { "highstick", "High stick" },
            { "interference", "Interference" },
        };
        #endregion

        #region Fields
        private readonly Dictionary<string, Image> _images = new Dictionary<string, Image>();
        private readonly List<GameObject> _imageGameObjects = new List<GameObject>();
        private Canvas _canvas;
        private Text _label;
        private PlayerTeam _team = PlayerTeam.None;
        /// <summary>
        /// List of signal and label, labels of the signals that are currently shown, in the order they were shown.
        /// </summary>
        private readonly List<KeyValuePair<string, string>> _activeLabels = new List<KeyValuePair<string, string>>();
        /// <summary>
        /// Dictionary of string and int, number of times a signal is about to be shown with a label sent by the server instead of its default label.
        /// </summary>
        private readonly Dictionary<string, int> _labelledShowsPending = new Dictionary<string, int>();
        private int _wasJustShownOrHidden = 0;
        #endregion

        #region Properties
        internal List<string> Errors { get; } = new List<string>();

        internal int WasJustShownOrHidden {
            get => _wasJustShownOrHidden;
            set => Interlocked.Exchange(ref _wasJustShownOrHidden, value);
        }
        #endregion

        #region Methods/Functions
        internal void DestroyGameObjects() {
            while (_images.Count != 0) {
                var imageObject = _images.First();
                _images.Remove(imageObject.Key);
                Destroy(imageObject.Value);
            }

            while (_imageGameObjects.Count != 0) {
                var imageObject = _imageGameObjects.First();
                _imageGameObjects.Remove(imageObject);
                Destroy(imageObject);
            }

            _label = null;
            _activeLabels.Clear();
            _labelledShowsPending.Clear();

            Destroy(gameObject);
        }

        internal void LoadImages(PlayerTeam team) {
            try {
                if (_images.Count != 0)
                    return;

                DontDestroyOnLoad(gameObject);

                string fullPath = SystemFunc.GetModContentPath(IMAGES_FOLDER_PATH_1, IMAGES_FOLDER_PATH_2);

                if (!Directory.Exists(fullPath)) {
                    Logging.LogError($"Images not found at: {fullPath}", Ruleset.ClientConfig);
                    return;
                }

                CanvasRenderer _canvasRenderer = gameObject.AddComponent<CanvasRenderer>();

                _canvas = gameObject.AddComponent<Canvas>();
                _canvas.name = $"RefSignals_{team}Team_Canvas";
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 0;

                _team = team;
                CreateLabel(team);

                StartCoroutine(GetSprites(fullPath, team));
            }
            catch (Exception ex) {
                Logging.LogError($"Error loading Images.\n{ex}", Ruleset.ClientConfig);
            }
        }

        private IEnumerator GetSprites(string path, PlayerTeam team) {
            foreach (string file in Directory.GetFiles(path, "*" + IMAGE_EXTENSION, SearchOption.AllDirectories)) {
                Uri fileUri = new Uri(Path.GetFullPath(file));
                UnityWebRequest webRequest = UnityWebRequestTexture.GetTexture(fileUri);
                yield return webRequest.SendWebRequest();

                if (webRequest.result != UnityWebRequest.Result.Success)
                    Errors.Add($"Error in {nameof(GetSprites)}. {nameof(webRequest)}.{nameof(webRequest.result)} is not {nameof(UnityWebRequest.Result.Success)} ({fileUri.AbsoluteUri}).\n{webRequest.error}");
                else {
                    try {
                        // Path.GetFileName handles the directory separator of the current OS ("\\" on Windows, "/" on Linux).
                        string fileName = Path.GetFileName(fileUri.LocalPath).Replace(IMAGE_EXTENSION, "");
                        Texture2D texture = DownloadHandlerTexture.GetContent(webRequest);

                        GameObject _gameObject = new GameObject($"RefSignals_{team}Team_Images");
                        DontDestroyOnLoad(_gameObject);
                        _imageGameObjects.Add(_gameObject);

                        Image image = _gameObject.AddComponent<Image>();
                        DontDestroyOnLoad(image);
                        image.name = fileName + "_Image";
                        image.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                        image.preserveAspect = true;
                        image.transform.SetParent(_canvas.transform, false);
                        image.enabled = false;

                        RectTransform rectTransform = image.GetComponent<RectTransform>();
                        rectTransform.sizeDelta = new Vector2(IMAGE_SIZE, IMAGE_SIZE) * Ruleset.ClientConfig.TwoDRefsScale;
                        rectTransform.pivot = new Vector2(0.5f, 0.5f);

                        Vector2 anchor = GetAnchor(team);
                        rectTransform.anchorMin = anchor;
                        rectTransform.anchorMax = anchor;

                        _images.Add(fileName, image);
                    }
                    catch (Exception ex) {
                        Errors.Add($"Error in {nameof(RefSignals)}.{nameof(GetSprites)}.\n{ex}");
                    }
                }
            }
        }

        /// <summary>
        /// Method that creates the label that says what the shown signals are for, under the images.
        /// </summary>
        /// <param name="team">PlayerTeam, team of the signals.</param>
        private void CreateLabel(PlayerTeam team) {
            try {
                Font font = null;
                try {
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                catch { }

                if (font == null)
                    font = Font.CreateDynamicFontFromOSFont("Arial", Ruleset.ClientConfig.RefSignalLabelFontSize);

                GameObject labelGameObject = new GameObject($"RefSignals_{team}Team_Label");
                DontDestroyOnLoad(labelGameObject);
                _imageGameObjects.Add(labelGameObject);

                _label = labelGameObject.AddComponent<Text>();
                _label.font = font;
                _label.fontStyle = FontStyle.Bold;
                _label.color = Color.white;
                _label.alignment = TextAnchor.UpperCenter;
                _label.horizontalOverflow = HorizontalWrapMode.Wrap;
                _label.verticalOverflow = VerticalWrapMode.Overflow;
                _label.raycastTarget = false;
                _label.text = "";
                _label.transform.SetParent(_canvas.transform, false);

                Outline outline = labelGameObject.AddComponent<Outline>();
                outline.effectColor = Color.black;
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                RectTransform rectTransform = _label.GetComponent<RectTransform>();
                rectTransform.pivot = new Vector2(0.5f, 1f);
                Vector2 anchor = GetAnchor(team);
                rectTransform.anchorMin = anchor;
                rectTransform.anchorMax = anchor;

                SetLabelLayout(Ruleset.ClientConfig.TwoDRefsScale);
            }
            catch (Exception ex) {
                _label = null;
                Logging.LogError($"Error in {nameof(RefSignals)}.{nameof(CreateLabel)}.\n{ex}", Ruleset.ClientConfig);
            }
        }

        private static Vector2 GetAnchor(PlayerTeam team) {
            if (team == PlayerTeam.Red)
                return new Vector2(0.925f, 0.37f);
            return new Vector2(0.075f, 0.37f);
        }

        /// <summary>
        /// Method that places the label right under the images, following the scale of the 2D refs, and sets its font size from the client config.
        /// </summary>
        /// <param name="scale">Float, scale of the 2D refs.</param>
        private void SetLabelLayout(float scale) {
            if (_label == null)
                return;

            // Keep the label inside of the screen, the signals being close to its side.
            float distanceFromSide = Mathf.Min(GetAnchor(_team).x, 1f - GetAnchor(_team).x) * Screen.width;
            float width = Mathf.Max(Mathf.Min(IMAGE_SIZE, (distanceFromSide - LABEL_MARGIN) * 2f), 0f);

            RectTransform rectTransform = _label.GetComponent<RectTransform>();
            int fontSize = Mathf.Max(Ruleset.ClientConfig.RefSignalLabelFontSize, 0);
            rectTransform.sizeDelta = new Vector2(width, fontSize * 2f);
            rectTransform.anchoredPosition = new Vector2(0f, -((IMAGE_SIZE * scale / 2f) + LABEL_MARGIN));
            _label.fontSize = fontSize;
        }

        /// <summary>
        /// Method that applies the label settings of the client config (enabled or not and font size) to the label.
        /// </summary>
        internal void ApplyLabelSettings() {
            SetLabelLayout(Ruleset.ClientConfig.TwoDRefsScale);
            RefreshLabel();
        }

        /// <summary>
        /// Method that writes what the shown signals are for in the label, like "Offsides, High stick" if there is more than one.
        /// </summary>
        private void RefreshLabel() {
            if (_label == null)
                return;

            string text = GetLabelsText(_activeLabels.Select(x => x.Value));
            _label.text = text;
            _label.enabled = text.Length != 0 && Ruleset.ClientConfig.RefSignalLabel;
        }

        /// <summary>
        /// Function that joins labels in one text, like "Offsides, High stick", without repeating the same label.
        /// </summary>
        /// <param name="labels">IEnumerable of string, labels to join.</param>
        /// <returns>String, text to write under the signals.</returns>
        internal static string GetLabelsText(IEnumerable<string> labels) {
            return string.Join(LABELS_SEPARATOR, labels.Where(x => !string.IsNullOrEmpty(x)).Distinct());
        }

        /// <summary>
        /// Function that returns the label of a signal when the server didn't send one.
        /// </summary>
        /// <param name="signal">String, name of the signal, with or without the team at the end.</param>
        /// <returns>String, label of the signal or an empty string if it has none.</returns>
        internal static string GetDefaultLabel(string signal) {
            if (string.IsNullOrEmpty(signal))
                return "";

            int separatorIndex = signal.IndexOf('_');
            if (DEFAULT_LABELS.TryGetValue(separatorIndex == -1 ? signal : signal.Substring(0, separatorIndex), out string label))
                return label;
            return "";
        }

        private void AddActiveLabel(string signal, string label) {
            if (string.IsNullOrEmpty(label) || _activeLabels.Any(x => x.Key == signal && x.Value == label))
                return;

            _activeLabels.Add(new KeyValuePair<string, string>(signal, label));
        }

        /// <summary>
        /// Method that adds a label sent by the server to a signal that is about to be shown, to write it instead of the default label of the signal.
        /// </summary>
        /// <param name="signal">String, name of the signal.</param>
        /// <param name="label">String, label to write under the signal.</param>
        internal void AddSignalLabel(string signal, string label) {
            if (string.IsNullOrEmpty(signal) || string.IsNullOrEmpty(label))
                return;

            _labelledShowsPending.TryGetValue(signal, out int pending);
            _labelledShowsPending[signal] = pending + 1;

            AddActiveLabel(signal, label);
            RefreshLabel();
        }

        internal void ShowSignal(string signal) {
            Image image = _images[signal];

            // The server sent a label for this signal, so the default one is not used.
            if (_labelledShowsPending.TryGetValue(signal, out int pending) && pending > 0)
                _labelledShowsPending[signal] = pending - 1;
            else
                AddActiveLabel(signal, GetDefaultLabel(signal));
            RefreshLabel();

            if (image.enabled)
                return;

            WasJustShownOrHidden = 1;
            image.enabled = true;
        }

        internal void StopSignal(string signal) {
            Image image = _images[signal];

            _activeLabels.RemoveAll(x => x.Key == signal);
            _labelledShowsPending.Remove(signal);
            RefreshLabel();

            if (!image.enabled)
                return;

            WasJustShownOrHidden = 1;
            image.enabled = false;
        }

        internal void StopAllSignals() {
            _activeLabels.Clear();
            _labelledShowsPending.Clear();
            RefreshLabel();

            foreach (Image image in _images.Values) {
                if (!image.enabled)
                    continue;

                WasJustShownOrHidden = 1;
                image.enabled = false;
            }
        }

        internal void Change2DRefsScale(float scale) {
            foreach (Image image in _images.Values) {
                RectTransform rectTransform = image.GetComponent<RectTransform>();
                rectTransform.sizeDelta = new Vector2(IMAGE_SIZE, IMAGE_SIZE) * scale;
            }

            SetLabelLayout(scale);
        }

        internal static string GetSignalConstant(bool showSignal, PlayerTeam team) {
            if (showSignal) {
                if (team == PlayerTeam.Blue)
                    return SHOW_SIGNAL_BLUE;
                return SHOW_SIGNAL_RED;
            }

            if (team == PlayerTeam.Blue)
                return STOP_SIGNAL_BLUE;
            return STOP_SIGNAL_RED;
        }

        internal static string GetSignalLabelConstant(PlayerTeam team) {
            if (team == PlayerTeam.Blue)
                return SIGNAL_LABEL_BLUE;
            return SIGNAL_LABEL_RED;
        }

        /// <summary>
        /// Function that formats the data of a signal with the seed of its ref sound.
        /// </summary>
        /// <param name="signal">String, name of the signal.</param>
        /// <param name="seed">Int, seed to pick the random ref sound.</param>
        /// <returns>String, data to send.</returns>
        internal static string FormatSignalData(string signal, int seed) {
            return signal + SIGNAL_SEED_SEPARATOR + seed;
        }

        /// <summary>
        /// Function that splits the data of a signal into the name of the signal and the seed of its ref sound.
        /// </summary>
        /// <param name="dataStr">String, received data.</param>
        /// <returns>Signal and seed, the seed is null if there is none (older server version).</returns>
        internal static (string Signal, int? Seed) ParseSignalData(string dataStr) {
            if (string.IsNullOrEmpty(dataStr))
                return (dataStr, null);

            int separatorIndex = dataStr.IndexOf(SIGNAL_SEED_SEPARATOR);
            if (separatorIndex == -1)
                return (dataStr, null);

            if (int.TryParse(dataStr.Substring(separatorIndex + 1), out int seed))
                return (dataStr.Substring(0, separatorIndex), seed);
            return (dataStr.Substring(0, separatorIndex), null);
        }

        /// <summary>
        /// Function that formats the data of a signal label, to send before showing the signal.
        /// </summary>
        /// <param name="signal">String, name of the signal.</param>
        /// <param name="label">String, label to write under the signal.</param>
        /// <returns>String, data to send.</returns>
        internal static string FormatSignalLabel(string signal, string label) {
            return signal + SIGNAL_LABEL_SEPARATOR + label;
        }
        #endregion
    }
}
