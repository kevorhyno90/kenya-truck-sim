using System.Collections.Generic;
using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// ETS2-Style ENA Coach Dispatch Job Market ([F9] or JOBS button on HUD / [M] Map).
    /// Lets the driver choose a starting Kenyan city (Nairobi, Mombasa, Kisii, Migori, Kisumu, Busia,
    /// Nakuru, Eldoret — or ANY of the 47 towns), browse real ENA Coach VIP passenger &amp; courier dispatch jobs,
    /// inspect distance/corridor/payout, and accept a job to spawn engine-OFF in the origin terminal's BAY 1
    /// with the exact road-following blue GPS route locked all the way to the destination!
    /// </summary>
    public static class KenyaEts2JobBoard
    {
        public struct DispatchJob
        {
            public string code;
            public string title;
            public int startHub;
            public int endHub;
            public string corridor;
            public string departureTime;
            public int passengers;
            public int parcels;
            public int payoutKes;
            public float approxKm;
            public bool isFlagship;
        }

        public static bool HasActiveJob { get; private set; }
        public static DispatchJob ActiveJob { get; private set; }
        public static int LastCompletedHub { get; private set; } = -1;

        public static int OnboardPassengerCount =>
            EnaCoachPassengerManifest.Instance != null ? EnaCoachPassengerManifest.Instance.OnboardCount : 0;

        public static bool HasUndeliveredParcels
        {
            get
            {
                var man = EnaCoachUpgradeAndEconomy.Instance != null ? EnaCoachUpgradeAndEconomy.Instance.CurrentManifest : null;
                return man != null && man.loadedOnBus && !man.delivered && man.totalItems > 0;
            }
        }

        public static int CurrentDestinationHub
        {
            get
            {
                if (HasActiveJob) return ActiveJob.endHub;
                var loop = StreetGameLoop.Instance;
                var stops = loop != null ? loop.ActiveRoute.stopHubIndices : null;
                if (stops != null && stops.Length >= 2) return stops[stops.Length - 1];
                return -1;
            }
        }

        public static string CurrentDestinationName
        {
            get
            {
                int dh = CurrentDestinationHub;
                if (dh >= 0 && dh < KenyaNetworkData.Hubs.Length) return KenyaNetworkData.Hubs[dh].name.ToUpperInvariant();
                return "DESTINATION";
            }
        }

        /// <summary>
        /// True once the driver has boarded passengers OR loaded EPH parcels for the active trip.
        /// While true, the driver must deliver them to the destination before switching jobs, routes, or teleporting
        /// (unless explicitly cancelling the active job with a fine in [F9]).
        /// </summary>
        public static bool IsTripLockedInProgress => OnboardPassengerCount > 0 || HasUndeliveredParcels;

        public static void AssignManifestDestination(KenyaRegionalParcelCatalog.ParcelManifest man, int endHub)
        {
            if (man == null) return;
            man.destinationHub = endHub;
            man.destinationName = (endHub >= 0 && endHub < KenyaNetworkData.Hubs.Length)
                ? KenyaNetworkData.Hubs[endHub].name.ToUpperInvariant()
                : "DESTINATION";
        }

        public static bool TryGuardJobChange(out string reason, bool showFeedback = true)
        {
            reason = string.Empty;
            if (!IsTripLockedInProgress) return true;
            int pax = OnboardPassengerCount;
            var man = EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest;
            int parcels = (man != null && man.loadedOnBus && !man.delivered) ? man.totalItems : 0;
            string loadStr = (pax > 0 && parcels > 0) ? $"{pax} PAX & {parcels} EPH PARCELS"
                : (pax > 0 ? $"{pax} PAX" : $"{parcels} EPH PARCELS");
            reason = $"Deliver {loadStr} to {CurrentDestinationName} first (or Cancel Job in [F9]).";
            if (showFeedback)
            {
                var bridge = EnaCoachKenyaMapBridge.Instance;
                bridge?.rig?.ShowHudToast($"FINISH ACTIVE TRIP: {reason}", 4.2f);
                bridge?.ShowDiscoveryBanner("TRIP IN PROGRESS — DELIVER FIRST!", reason, 4.5f);
            }
            return false;
        }

        public static void SetLastCompletedHub(int hubIdx) => LastCompletedHub = hubIdx;

        public static void EnsureActiveJobForCurrentRoute()
        {
            if (HasActiveJob) return;
            var loop = StreetGameLoop.Instance;
            var stops = loop != null ? loop.ActiveRoute.stopHubIndices : null;
            if (stops == null || stops.Length < 2) return;
            int s = stops[0];
            int e = stops[stops.Length - 1];
            float dKm = Mathf.Max(2f, Vector2.Distance(KenyaNetworkData.Hubs[s].xz, KenyaNetworkData.Hubs[e].xz) / 100f * 1.18f);
            ActiveJob = new DispatchJob
            {
                code = "EXPRESS",
                title = $"{KenyaNetworkData.Hubs[s].name.ToUpperInvariant()}  ->  {KenyaNetworkData.Hubs[e].name.ToUpperInvariant()}",
                startHub = s,
                endHub = e,
                corridor = loop.ActiveRoute.shortName,
                departureTime = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : "NOW",
                passengers = Mathf.Max(1, OnboardPassengerCount),
                parcels = EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest != null ? EnaCoachUpgradeAndEconomy.Instance.CurrentManifest.totalItems : 0,
                payoutKes = Mathf.Max(loop.ActiveRoute.bonusKes, Mathf.RoundToInt(4200 + dKm * 150f)),
                approxKm = dKm,
                isFlagship = false
            };
            HasActiveJob = true;
            AssignManifestDestination(EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest, e);
        }

        public static void CancelActiveJobWithPenalty(int penaltyKes = 2500)
        {
            if (!HasActiveJob && !IsTripLockedInProgress) return;
            string code = HasActiveJob ? ActiveJob.code : "EXPRESS";
            HasActiveJob = false;
            ActiveJob = default;
            if (penaltyKes > 0)
            {
                StreetGameLoop.Instance?.DeductFineKes(penaltyKes, $"CANCELLED JOB {code}");
                EnaCoachPassengerManifest.RecordBankTransaction("JOB CANCEL", $"Abandoned {code} mid-trip", -penaltyKes);
            }
            EnaCoachPassengerManifest.Instance?.ClearForCancellation();
            EnaCoachPassengerCrew.Instance?.SetVisiblePassengerCount(0);
            EnaCoachPassengerCrew.Instance?.ClearStowedCargoVisuals();
            var eco = EnaCoachUpgradeAndEconomy.Instance;
            if (eco != null && eco.CurrentManifest != null)
            {
                eco.CurrentManifest.loadedOnBus = false;
                eco.CurrentManifest.delivered = false;
            }
            StreetGameLoop.Instance?.ClearActiveStageAfterCancel();
            EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
            var bridge = EnaCoachKenyaMapBridge.Instance;
            bridge?.ShowDiscoveryBanner($"JOB {code} CANCELLED (-KES {penaltyKes:N0})", "Passengers & parcels returned. You may now pick any new job [F9] or Free Roam.", 4.8f);
        }

        private static readonly List<DispatchJob> catalog = new(24);
        private static bool built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            HasActiveJob = false;
            ActiveJob = default;
            LastCompletedHub = -1;
            built = false;
        }

        public static readonly int[] FilterHubs = { -1, 0, 38, 9, 23, 13, 46, 32, 35 };

        public static IReadOnlyList<DispatchJob> GetAllJobs()
        {
            if (built && catalog.Count > 0) return catalog;
            built = true;
            catalog.Clear();

            void Add(string code, int s, int e, string corr, string dep, int pax, int parcels, int pay, bool flag = true)
            {
                if (s < 0 || s >= KenyaNetworkData.Hubs.Length || e < 0 || e >= KenyaNetworkData.Hubs.Length) return;
                float dKm = Vector2.Distance(KenyaNetworkData.Hubs[s].xz, KenyaNetworkData.Hubs[e].xz) / 100f;
                catalog.Add(new DispatchJob
                {
                    code = code,
                    title = $"{KenyaNetworkData.Hubs[s].name.ToUpperInvariant()}  ->  {KenyaNetworkData.Hubs[e].name.ToUpperInvariant()}",
                    startHub = s,
                    endHub = e,
                    corridor = corr,
                    departureTime = dep,
                    passengers = pax,
                    parcels = parcels,
                    payoutKes = pay,
                    approxKm = Mathf.Max(2f, dKm * 1.18f),
                    isFlagship = flag
                });
            }

            // Signature real Kenyan ENA Coach departures!
            Add("ENA-101",  0,  9, "A2 -> B3 (Mai Mahiu • Narok • Bomet • Sotik)",      "08:00 AM", 42, 18,  8800);
            Add("ENA-102",  0, 38, "A109 (Mlolongo • Mtito Andei • Voi • Mariakani)",    "10:30 AM", 44, 24, 12500);
            Add("ENA-103", 38,  0, "A109 (Mariakani • Voi • Mtito Andei • Mlolongo)",    "09:00 AM", 44, 22, 12800);
            Add("ENA-104",  0, 23, "A104 -> B1 (Naivasha • Nakuru • Kericho • Ahero)",   "08:30 AM", 40, 16,  9600);
            Add("ENA-105",  0, 13, "B3 -> A1 (Narok • Kisii • Rongo • Awendo • Migori)", "07:30 AM", 42, 20, 10200);
            Add("ENA-106",  0, 46, "A104 -> B1 (Nakuru • Kericho • Kisumu • Busia)",     "07:00 AM", 38, 26, 11400);
            Add("ENA-107",  0, 35, "A104 (Naivasha • Nakuru • Salgaa • Timboroa)",       "09:30 AM", 39, 14,  8400);
            Add("ENA-108",  0, 30, "A104 -> C33 (Nakuru • Eldoret • Webuye • Malaba)",   "06:30 AM", 40, 20, 11800);
            Add("ENA-201",  9,  0, "B3 -> A2 (Sotik • Bomet • Narok • Mai Mahiu)",       "08:00 AM", 43, 19,  8900);
            Add("ENA-202",  9, 38, "B3 -> A109 (Narok • Nairobi • Voi • Mombasa)",       "04:30 PM", 44, 28, 16800);
            Add("ENA-203",  9, 23, "A1 (Oyugis • Sondu • Ahero • Kisumu)",               "11:00 AM", 36, 12,  5600);
            Add("ENA-301", 38, 40, "B8 Coastal Express (Kilifi • Malindi)",              "10:00 AM", 34, 10,  5800);
            Add("ENA-302", 38,  9, "A109 -> B3 (Voi • Nairobi • Narok • Kisii)",         "05:00 PM", 44, 26, 17200);
            Add("ENA-401", 23,  0, "B1 -> A104 (Ahero • Kericho • Nakuru • Naivasha)",   "08:15 AM", 41, 16,  9700);
            Add("ENA-402", 23, 28, "A1 Western (Vihiga • Kakamega • Webuye • Kitale)",   "09:00 AM", 35, 14,  7400);
            Add("ENA-403", 23, 46, "B1 Border Express (Kisumu • Busia)",                 "11:30 AM", 32, 18,  5200);
            Add("ENA-501", 13,  0, "A1 -> B3 (Rongo • Kisii • Narok • Nairobi)",         "07:00 AM", 42, 22, 10400);
            Add("ENA-502", 46,  0, "B1 -> A104 (Kisumu • Kericho • Nakuru • Nairobi)",   "07:15 AM", 39, 24, 11500);
            Add("ENA-503", 13, 38, "A1 -> B3 -> A109 (Kisii • Keroka • Bomet • Narok • Nairobi • Voi • Mombasa)", "04:30 PM", 44, 28, 19500);
            Add("ENA-601", 32,  0, "A104 Rift Express (Naivasha • Mai Mahiu • Nairobi)", "10:15 AM", 37, 11,  5900, false);
            Add("ENA-602", 35,  0, "A104 (Timboroa • Salgaa • Nakuru • Nairobi)",        "08:45 AM", 40, 15,  8600, false);
            return catalog;
        }

        public static bool AcceptJob(DispatchJob job, bool allowOverride = false)
        {
            if (!allowOverride && !TryGuardJobChange(out _)) return false;

            ActiveJob = job;
            HasActiveJob = true;
            EnaCoachJourneyDirector.SetFreeRoamMode(false, silent: true);
            KenyaWorldPortalManager.SaveCurrentRoute(KenyaRouteCatalog.CustomRouteId, job.startHub, job.endHub);
            EnaDriverWalkController.Instance?.BoardBus();
            EnaCoachUpgradeAndEconomy.Instance?.CloseAllModals();
            BusStageZone.ClearActiveInsideStage();
            EnaDashScreensRenderer.ActiveNavigator?.ClearTemporaryGpsTarget();

            var loop = StreetGameLoop.Instance;
            if (loop != null)
            {
                loop.SelectCustomTownRoute(job.startHub, job.endHub, moveToStartIfRunning: true);
                BusStageZone.ClearActiveInsideStage();
                // Start EVERY new job genuinely EMPTY (0/44 passengers & 0 bay parcels) so waiting commuters & trolley parcels load visibly!
                EnaCoachPassengerCrew.Instance?.SetVisiblePassengerCount(0);
                EnaCoachPassengerCrew.Instance?.ClearStowedCargoVisuals();
                EnaCoachPassengerManifest.Instance?.CloseAll();
                EnaCoachPassengerManifest.Instance?.GenerateForRoute(loop.ActiveRoute.stopHubIndices, $"[{job.code}] {job.title}");
                EnaCoachUpgradeAndEconomy.Instance?.RefreshCurrentManifestForActiveHub();
                AssignManifestDestination(EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest, job.endHub);
                EnaCoachFrontAndMirrorUpgrade.UpdateDestinationPlacard(CurrentDestinationName);
                var originStage = loop.ActiveStage;
                if (originStage != null && originStage.stageIndex == job.startHub)
                    originStage.ResetStage(active: true);
                var bridge = EnaCoachKenyaMapBridge.Instance;
                if (bridge != null && bridge.bus != null)
                {
                    bridge.bus.SetParkedInStationEngineOff();
                    EnaCoachJourneyDirector.ApplyDepartureTimeMode(bridge.rig, bridge.bus);
                    string cargoTag = KenyaRegionalParcelCatalog.GetHubSpecialtyTag(job.startHub);
                    string nightNote = EnaCoachJourneyDirector.SelectedDepartureTimeMode == 2 ? " • NIGHT-RUNNER +30%" : "";
                    bridge.ShowDiscoveryBanner(
                        $"JOB {job.code}: {job.title}{nightNote}",
                        $"Pay KES {job.payoutKes:N0} on delivery • Cargo: {cargoTag} • Open Door [O] & Bay [Y], then [U] Engine",
                        6.2f);
                }
            }
            EnaDashScreensRenderer.ActiveNavigator?.ForceRebuild();
            return true;
        }

        public static bool AcceptCustomTrip(int startHub, int endHub)
        {
            if (startHub < 0 || startHub >= KenyaNetworkData.Hubs.Length) startHub = 0;
            if (endHub < 0 || endHub >= KenyaNetworkData.Hubs.Length) endHub = (startHub == 0 ? 9 : 0);
            if (startHub == endHub) endHub = (startHub == 0 ? 9 : 0);
            float dKm = Mathf.Max(2f, Vector2.Distance(KenyaNetworkData.Hubs[startHub].xz, KenyaNetworkData.Hubs[endHub].xz) / 100f * 1.18f);
            int pay = Mathf.Clamp(Mathf.RoundToInt(4200 + dKm * 180f), 4500, 22000);
            return AcceptJob(new DispatchJob
            {
                code = "CUSTOM",
                title = $"{KenyaNetworkData.Hubs[startHub].name.ToUpperInvariant()}  ->  {KenyaNetworkData.Hubs[endHub].name.ToUpperInvariant()}",
                startHub = startHub,
                endHub = endHub,
                corridor = "Custom ETS2 Dispatch (Shortest Highway Route)",
                departureTime = "NOW",
                passengers = 40,
                parcels = 16,
                payoutKes = pay,
                approxKm = dKm,
                isFlagship = false
            });
        }

        public static int CompleteActiveJobIfMatching(int arrivedHub)
        {
            if (!HasActiveJob) return 0;
            if (ActiveJob.endHub != arrivedHub) return 0;
            int bonus = ActiveJob.payoutKes;
            HasActiveJob = false;
            LastCompletedHub = arrivedHub;
            return bonus;
        }

        public static void ForceMarkArrived(int arrivedHub)
        {
            HasActiveJob = false;
            ActiveJob = default;
            if (arrivedHub >= 0) LastCompletedHub = arrivedHub;
        }
    }
}
