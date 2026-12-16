using UnityEngine;
using UnityEngine.SceneManagement;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Lightweight cross-scene portal &amp; state carrier seamlessly linking:
    /// - KenyaTownStreets (46-Town National Kenya Highway Network: Kisii, Mombasa, Kisumu, Nakuru, Eldoret, Narok, etc.)
    /// - NairobiHubWorld  (Full 1:1 OpenStreetMap + SRTM Real Nairobi City: 12,063 roads, 32,402 buildings, Expressway flyover, KICC!)
    /// Preserves the player's ENA Coach (KDL 166V) lighting preset, camera view &amp; exact highway gateway entry/exit!
    /// </summary>
    public static class KenyaWorldPortalManager
    {
        public const string KenyaMapSceneName = "KenyaTownStreets";
        public const string NairobiFullSceneName = "NairobiHubWorld";

        public static bool HasPendingNairobiEntry { get; private set; }
        public static int PendingNairobiJumpIndex { get; private set; } = 3; // Default: Waiyaki Way / Westlands

        public static bool HasPendingKenyaReturn { get; private set; }
        public static int PendingKenyaGatewayIndex { get; private set; } = 0;

        public static bool HasSavedCoachState { get; private set; }
        public static int SavedLightingPreset { get; private set; }
        public static int SavedCameraMode { get; private set; }

        public static void EnterFullNairobiCity(int nairobiJumpPresetIndex, int lightingPreset = 0, int cameraMode = 0)
        {
            HasPendingNairobiEntry = true;
            HasPendingKenyaReturn = false;
            PendingNairobiJumpIndex = Mathf.Clamp(nairobiJumpPresetIndex, 0, 7);
            SavedLightingPreset = lightingPreset;
            SavedCameraMode = cameraMode;
            HasSavedCoachState = true;
            SceneManager.LoadScene(NairobiFullSceneName, LoadSceneMode.Single);
        }

        public static void ReturnToNationalKenyaMap(int kenyaGatewayIndex, int lightingPreset = 0, int cameraMode = 0)
        {
            HasPendingKenyaReturn = true;
            HasPendingNairobiEntry = false;
            PendingKenyaGatewayIndex = Mathf.Clamp(kenyaGatewayIndex, 0, Mathf.Max(0, KenyaNetworkData.NairobiGateways.Length - 1));
            SavedLightingPreset = lightingPreset;
            SavedCameraMode = cameraMode;
            HasSavedCoachState = true;
            SceneManager.LoadScene(KenyaMapSceneName, LoadSceneMode.Single);
        }

        public static bool ConsumePendingNairobiEntry(out int jumpPresetIndex)
        {
            jumpPresetIndex = PendingNairobiJumpIndex;
            if (!HasPendingNairobiEntry) return false;
            HasPendingNairobiEntry = false;
            return true;
        }

        public static bool ConsumePendingKenyaReturn(out int gatewayIndex)
        {
            gatewayIndex = PendingKenyaGatewayIndex;
            if (!HasPendingKenyaReturn) return false;
            HasPendingKenyaReturn = false;
            return true;
        }
    }
}
