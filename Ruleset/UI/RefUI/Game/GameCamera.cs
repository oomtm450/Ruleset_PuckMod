namespace oomtm450PuckMod_Ruleset.UI.RefUI.Game {
    /// <summary>Reads which camera of the game is active.</summary>
    public static class GameCamera {
        /// <summary>Type of the active camera, or <see cref="GameCameraType.None"/> if there is none.</summary>
        public static GameCameraType ActiveType() {
            BaseCamera activeCamera = CameraManager.GetActiveCamera();
            return activeCamera ? activeCamera.Type : GameCameraType.None;
        }
    }
}
