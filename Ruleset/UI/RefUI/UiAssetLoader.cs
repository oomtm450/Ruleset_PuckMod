using Codebase;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI {
    /// <summary>The assets the UI needs, loaded from the AssetBundle.</summary>
    public sealed class UiAssets {
        public VisualTreeAsset VisualTree { get; set; }
        public PanelSettings PanelSettings { get; set; }
        public StyleSheet StyleSheet { get; set; }
        public Texture2D RinkBackground { get; set; }
    }

    /// <summary>Loads <see cref="UiAssets"/> from the bundle in the "ui" folder of the mod, next to the penalty label bundle.</summary>
    public static class UiAssetLoader {
        /// <returns>The loaded assets, or null if anything required is missing.</returns>
        public static UiAssets Load() {
            string bundlePath = SystemFunc.GetModContentPath(UiAssetPaths.BundleFolder, UiAssetPaths.BundleName);
            if (!File.Exists(bundlePath)) {
                RefUILog.LogError($"AssetBundle not found at: {bundlePath}");
                return null;
            }

            AssetBundle bundle = AssetBundle.LoadFromFile(bundlePath);
            if (bundle == null) {
                RefUILog.LogError("Failed to load AssetBundle!");
                return null;
            }

            try {
                var assets = new UiAssets {
                    VisualTree = bundle.LoadAsset<VisualTreeAsset>(UiAssetPaths.VisualTree),
                    PanelSettings = bundle.LoadAsset<PanelSettings>(UiAssetPaths.PanelSettings),
                    StyleSheet = bundle.LoadAsset<StyleSheet>(UiAssetPaths.StyleSheet),
                    RinkBackground = bundle.LoadAsset<Texture2D>(UiAssetPaths.RinkBackground),
                };

                if (assets.VisualTree == null || assets.PanelSettings == null || assets.StyleSheet == null) {
                    RefUILog.LogError("Missing VisualTreeAsset, PanelSettings, or StyleSheet in bundle.");
                    return null;
                }

                if (assets.RinkBackground == null)
                    RefUILog.LogError("Rink background texture not found in bundle!");

                return assets;
            }
            finally {
                // Loaded assets stay alive; only the bundle's container is released.
                bundle.Unload(false);
            }
        }
    }
}
