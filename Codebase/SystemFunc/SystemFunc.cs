using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Codebase {
    public static class SystemFunc {
        public static T GetPrivateField<T>(Type typeContainingField, object instanceOfType, string fieldName) {
            if (instanceOfType == null)
                return (T)typeContainingField.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static).GetValue(instanceOfType);
            else
                return (T)typeContainingField.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instanceOfType);
        }

        public static void AddClientChatMessage(string message) {
            Managers.Chat?.AddChatMessage(ChatMessage.CreateSystem(message));
        }

        public static void SendChatMessageToClients(string message, params ulong[] clientIds) {
            Managers.Chat?.Server_SendChatMessage(ChatMessage.CreateSystem(message), clientIds);
        }

        /// <summary>
        /// Function that returns a Stick instance from a GameObject.
        /// </summary>
        /// <param name="gameObject">GameObject, GameObject to use.</param>
        /// <returns>Stick, found Stick object or null.</returns>
        public static Stick GetStick(GameObject gameObject) {
            return gameObject.GetComponent<Stick>();
        }

        /// <summary>
        /// Function that returns a PlayerBody instance from a GameObject.
        /// </summary>
        /// <param name="gameObject">GameObject, GameObject to use.</param>
        /// <returns>PlayerBody, found PlayerBody object or null.</returns>
        public static PlayerBody GetPlayerBody(GameObject gameObject) {
            return gameObject.GetComponent<PlayerBody>();
        }

        /// <summary>
        /// Function that returns true if the scene is a level (rink) scene, where the game is played.
        /// </summary>
        /// <param name="scene">Scene, scene to check.</param>
        /// <returns>Bool, true if the scene is a level scene.</returns>
        public static bool IsLevelScene(UnityEngine.SceneManagement.Scene scene) {
            return scene.IsValid() && !string.IsNullOrEmpty(scene.name) && scene.name.StartsWith("level_", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Function that returns the directory containing the files of this mod (the directory of the mod's dll).
        /// The game loads mods from a "B{game version}" directory inside the mod's root directory.
        /// </summary>
        /// <returns>String, full path of the content directory of this mod.</returns>
        public static string GetModContentPath() {
            return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        }

        /// <summary>
        /// Function that returns the path of a file or directory of this mod.
        /// It is searched next to the mod's dll first, then in the mod's root directory if the dll is in a "B{game version}" directory.
        /// </summary>
        /// <param name="relativePathParts">Array of string, parts of the path relative to the content directory of the mod.</param>
        /// <returns>String, full path. The file or directory is not guaranteed to exist.</returns>
        public static string GetModContentPath(params string[] relativePathParts) {
            string contentPath = GetModContentPath();
            if (relativePathParts == null || relativePathParts.Length == 0)
                return contentPath;

            string relativePath = Path.Combine(relativePathParts);
            string path = Path.Combine(contentPath, relativePath);
            if (File.Exists(path) || Directory.Exists(path))
                return path;

            if (IsVersionDirectoryName(Path.GetFileName(contentPath))) {
                string rootPath = Path.Combine(Path.GetDirectoryName(contentPath), relativePath);
                if (File.Exists(rootPath) || Directory.Exists(rootPath))
                    return rootPath;
            }

            return path;
        }

        /// <summary>
        /// Function that returns true if the directory name is a game version content directory ("B" followed by the game version).
        /// </summary>
        /// <param name="directoryName">String, name of the directory (not the full path).</param>
        /// <returns>Bool, true if the directory name is a version directory.</returns>
        public static bool IsVersionDirectoryName(string directoryName) {
            return !string.IsNullOrEmpty(directoryName) && directoryName.Length > 1 && (directoryName[0] == 'B' || directoryName[0] == 'b') &&
                ushort.TryParse(directoryName.Substring(1), out _);
        }

        /// <summary>
        /// Function that converts the path of a mod's sub directory that comes from another machine or another mod (ex: ".../{mod folder}/B{version}/sounds")
        /// to the path of the same directory on this machine, using the location of this mod to find where the mods are installed.
        /// </summary>
        /// <param name="path">String, path of a directory located inside a mod's directory.</param>
        /// <returns>String, path of the directory on this machine. The directory is not guaranteed to exist.</returns>
        public static string ResolveModContentPath(string path) {
            string[] splittedPath = path.Split(new char[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (splittedPath.Length < 2)
                return path;

            string leaf = splittedPath[splittedPath.Length - 1];
            int modFolderIndex = splittedPath.Length - 2;
            string versionDirectory = null;
            if (modFolderIndex > 0 && IsVersionDirectoryName(splittedPath[modFolderIndex])) {
                versionDirectory = splittedPath[modFolderIndex];
                modFolderIndex--;
            }

            string ownModRootPath = GetModContentPath();
            if (IsVersionDirectoryName(Path.GetFileName(ownModRootPath)))
                ownModRootPath = Path.GetDirectoryName(ownModRootPath);

            string modRootPath = Path.Combine(Path.GetDirectoryName(ownModRootPath), splittedPath[modFolderIndex]);

            List<string> candidates = new List<string>();
            if (versionDirectory != null)
                candidates.Add(Path.Combine(modRootPath, versionDirectory, leaf));

            try {
                if (Directory.Exists(modRootPath)) {
                    // Same rule as the game : use the highest version directory that is not newer than the game.
                    string bestVersionDirectory = Directory.GetDirectories(modRootPath)
                        .Select(x => Path.GetFileName(x))
                        .Where(x => IsVersionDirectoryName(x) && ushort.Parse(x.Substring(1)) <= ApplicationManager.Version)
                        .OrderByDescending(x => ushort.Parse(x.Substring(1)))
                        .FirstOrDefault();

                    if (bestVersionDirectory != null)
                        candidates.Add(Path.Combine(modRootPath, bestVersionDirectory, leaf));
                }
            }
            catch { }

            candidates.Add(Path.Combine(modRootPath, leaf));

            return candidates.FirstOrDefault(x => Directory.Exists(x)) ?? candidates[0];
        }

        public static string RemoveWhitespace(string input) {
            return new string(input
                .Where(c => !Char.IsWhiteSpace(c))
                .ToArray());
        }

        public static float GetDistance(float x1, float z1, float x2, float z2) {
            Vector2 vector1 = new Vector2(x1, z1);
            Vector2 vector2 = new Vector2(x2, z2);

            return Vector2.Distance(vector1, vector2);
        }
    }
}
