using UnityEngine;
using UnityEngine.SceneManagement;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Lightweight cross-scene portal &amp; state carrier seamlessly linking:
    /// - KenyaTownStreets (47-Town National Kenya Highway Network: Kisii, Mombasa, Kisumu, Nakuru, Eldoret, Narok, Busia, etc.)
    /// - NairobiHubWorld  (Full 1:1 OpenStreetMap + SRTM Real Nairobi City: 12,063 roads, 32,402 buildings, Expressway flyover, KICC!)
    /// Preserves the player's ENA Coach (KDL 166V) active destination/route, camera view, engine state &amp; exact highway exit!
    /// </summary>
    public static class KenyaWorldPortalManager
    {
        public const string KenyaMapSceneName = "KenyaTownStreets";
        public const string NairobiFullSceneName = "NairobiHubWorld";

        public static bool HasPendingNairobiEntry { get; private set; }
        public static int PendingNairobiJumpIndex { get; private set; }

        public static bool HasPendingKenyaReturn { get; private set; }
        public static int PendingKenyaGatewayIndex { get; private set; }

        public static bool HasSavedCoachState { get; private set; }
        public static bool SavedEngineRunning { get; private set; }
        public static int SavedLightingPreset { get; private set; }
        public static int SavedCameraMode { get; private set; }

        // Preserve active GPS destination & job across scene loads (so choosing Nairobi -> Kisii stays locked!)
        public static bool HasSavedRoute { get; private set; }
        public static int SavedRouteIndex { get; private set; } = -1;
        public static int SavedCustomStartHub { get; private set; }
        public static int SavedCustomEndHub { get; private set; } = 9; // Default: Kisii Town

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnPlayStart()
        {
            HasPendingNairobiEntry = false;
            PendingNairobiJumpIndex = 0;
            HasPendingKenyaReturn = false;
            PendingKenyaGatewayIndex = 0;
            HasSavedCoachState = false;
            SavedEngineRunning = false;
            SavedLightingPreset = 0;
            SavedCameraMode = 0;
            HasSavedRoute = false;
            SavedRouteIndex = -1;
            SavedCustomStartHub = 0;
            SavedCustomEndHub = 9;
        }

        public static void SaveCurrentRoute(int routeIndex, int startHub, int endHub)
        {
            HasSavedRoute = true;
            SavedRouteIndex = routeIndex;
            SavedCustomStartHub = startHub;
            SavedCustomEndHub = endHub;
        }

        /// <summary>Returns the exact NairobiGatewayDef index in KenyaNetworkData matching a destination Kenyan hub.</summary>
        public static int GetExitGatewayForDestinationHub(int destHubIdx)
        {
            // B3 West (Mai Mahiu, Narok, Bomet, Kaplong, Sotik, Chebilat, Keroka, Kisii, Suneka, Rongo, Awendo, Migori, Homa Bay, Sori)
            if ((destHubIdx >= 2 && destHubIdx <= 21)) return 3; // GW[3] = B3 Mai Mahiu / Narok / Kisii!
            // A109 East (Mlolongo, Emali, Makindu, Mtito Andei, Voi, Mariakani, Mombasa, Kilifi, Malindi)
            if (destHubIdx >= 36 && destHubIdx <= 45) return 1;  // GW[1] = A109 Mombasa Rd!
            // A2 North (Thika)
            if (destHubIdx == 1) return 2;                       // GW[2] = A2 Thika Superhighway!
            // A104 North-West (Naivasha, Nakuru, Salgaa, Kericho, Ahero, Kisumu, Kakamega, Eldoret, Webuye, Kitale, Malaba, Busia)
            return 0;                                            // GW[0] = A104 Waiyaki Way / Nakuru / Eldoret!
        }

        public static void EnterFullNairobiCity(int nairobiJumpPresetIndex, int lightingPreset = 0, int cameraMode = 0, bool engineRunning = false)
        {
            HasPendingNairobiEntry = true;
            HasPendingKenyaReturn = false;
            PendingNairobiJumpIndex = Mathf.Clamp(nairobiJumpPresetIndex, 0, 7);
            SavedLightingPreset = lightingPreset;
            SavedCameraMode = cameraMode;
            SavedEngineRunning = engineRunning;
            HasSavedCoachState = true;
            SceneManager.LoadScene(NairobiFullSceneName, LoadSceneMode.Single);
        }

        public static void ReturnToNationalKenyaMap(int kenyaGatewayIndex, int lightingPreset = 0, int cameraMode = 0, bool engineRunning = true, int destinationHubOverride = -1)
        {
            HasPendingKenyaReturn = true;
            HasPendingNairobiEntry = false;
            PendingKenyaGatewayIndex = Mathf.Clamp(kenyaGatewayIndex, 0, Mathf.Max(0, KenyaNetworkData.NairobiGateways.Length - 1));
            SavedLightingPreset = lightingPreset;
            SavedCameraMode = cameraMode;
            SavedEngineRunning = engineRunning;
            HasSavedCoachState = true;
            if (destinationHubOverride >= 0)
            {
                SaveCurrentRoute(KenyaRouteCatalog.CustomRouteId, 0, destinationHubOverride);
            }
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

        public static bool ConsumeSavedRoute(out int routeIndex, out int startHub, out int endHub)
        {
            routeIndex = SavedRouteIndex;
            startHub = SavedCustomStartHub;
            endHub = SavedCustomEndHub;
            if (!HasSavedRoute) return false;
            HasSavedRoute = false;
            return true;
        }
    }
}
