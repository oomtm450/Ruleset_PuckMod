using oomtm450PuckMod_Ruleset.UI.RefUI.Game;
using oomtm450PuckMod_Ruleset.UI.RefUI.Components;
using UnityEngine;
using UnityEngine.UIElements;

namespace oomtm450PuckMod_Ruleset.UI.RefUI.Panels {
    /// <summary>Rink map to pick the next faceoff spot, then "Set Next Faceoff Spot".</summary>
    public sealed class FaceoffSpotPanel : RefPanel {
        // Matches the UXML element names faceoff-spot-{code}.
        private static readonly string[] SpotCodes = {
            "bdzr", "bdzl", "bblr", "bbll", "c", "rbll", "rblr", "rdzl", "rdzr"
        };

        private readonly SingleSelection<string> _selectedSpot =
            new SingleSelection<string>(UiClasses.FaceoffSpotSelected);

        public FaceoffSpotPanel(VisualElement root, ICommandSender commands, Texture2D rinkBackground)
            : base(root, commands) {
            ApplyRinkBackground(rinkBackground);

            foreach (string code in SpotCodes) {
                VisualElement spot = root.Q<VisualElement>(UiNames.FaceoffSpotPrefix + code);
                if (spot == null) continue;
                spot.OnPointerButtons(onLeft: () => {
                    if (_selectedSpot.Toggle(code, spot))
                        RefUILog.Log($"Faceoff spot selected: {code}");
                });
            }

            root.BindClick(UiNames.FaceoffSetButton, OnSetClicked);
        }

        public override void OnShow() => _selectedSpot.Clear();

        private void ApplyRinkBackground(Texture2D rinkBackground) {
            VisualElement rink = Root.Q<VisualElement>(UiNames.FaceoffRinkContainer);
            if (rink == null) {
                RefUILog.LogError("faceoff-rink-container not found in UXML!");
                return;
            }
            if (rinkBackground == null) return; // already logged by UiAssetLoader

            rink.style.backgroundImage = rinkBackground;
            rink.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
        }

        private void OnSetClicked() {
            if (!_selectedSpot.HasValue) {
                RefUILog.Log("No faceoff spot selected.");
                return;
            }
            Send(RefCommands.NextFaceoffSpot(_selectedSpot.Value));
        }
    }
}
