using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// BUSSID/ETS2 Coach Ownership, Economy &amp; Garage Workshop Manager:
    /// - Dedicated PARCEL ACCOUNT (separate from Bus Account) with transfer-to-bus-account &amp; manifest log.
    /// - Trip Complete &amp; Payout Receipt modal triggered the moment passengers finish alighting at destination.
    /// - Low-fuel (&lt;= 28%) &amp; poor-condition (&lt;= 65%) advisor suggesting nearest Garage / Petrol Station with 1-click GPS.
    /// - Interactive BUSSID-style Garage Workshop: paid repair, diesel refuel, wash/detail, plus 7 persisted
    ///   upgrades (Engine Stage 2, Twin Diesel Tank, Heavy Air-Ride, VIP Roof LED Bar &amp; Horns, VIP Skirt Underglow,
    ///   VIP Cabin Mood LEDs, Nano-Ceramic Coat) that visibly mount onto and upgrade the player's Marcopolo G7!
    /// - Station Manager interactive panel when walking up to the manager on foot.
    /// </summary>
    public sealed class EnaCoachUpgradeAndEconomy : MonoBehaviour
    {
        public static EnaCoachUpgradeAndEconomy Instance { get; private set; }

        public enum UpgradeId
        {
            EngineStage2,
            TwinDieselTank,
            ReinforcedChassis,
            VipRoofLedBar,
            VipUnderglow,
            VipCabinMoodLed,
            CeramicCoat,
        }

        public readonly struct UpgradeDef
        {
            public readonly UpgradeId id;
            public readonly string title;
            public readonly string desc;
            public readonly int costKes;
            public UpgradeDef(UpgradeId id, string title, string desc, int costKes)
            { this.id = id; this.title = title; this.desc = desc; this.costKes = costKes; }
        }

        public static readonly UpgradeDef[] Upgrades =
        {
            new(UpgradeId.EngineStage2,      "Scania DC13 Stage 2 VIP Tune",    "+18% torque, brisk hill climbs, 112 km/h",     18000),
            new(UpgradeId.TwinDieselTank,    "Long-Range Twin Diesel Tank",     "-35% diesel burn across Kenya highways",       12000),
            new(UpgradeId.ReinforcedChassis, "Heavy-Duty Air-Ride & Armor",     "-45% wear & flatter cornering stability",      15000),
            new(UpgradeId.VipRoofLedBar,     "VIP Roof LED Bar & Chrome Horns", "Glowing roof lightbar + twin chrome horns",    14000),
            new(UpgradeId.VipUnderglow,      "VIP Amber Skirt Underglow",       "Glowing amber neon strips along coach skirts", 10000),
            new(UpgradeId.VipCabinMoodLed,   "VIP Cabin Mood LED Strips",       "Royal blue/gold interior ceiling cove lights",  8500),
            new(UpgradeId.CeramicCoat,       "Nano-Ceramic Gloss & Shield",     "-65% dust buildup + showroom shine + wash",     9000),
        };

        public sealed class JobReceipt
        {
            public string jobCode;
            public string routeTitle;
            public string arrivalTown;
            public int passengersDropped;
            public int passengerFareKes;
            public int jobBonusKes;
            public int parcelCount;
            public string parcelSummary;
            public int parcelPaidKes;
            public int safetyBonusKes;
            public int cleanBonusKes;
            public int moodPercent;
            public int tipBonusKes;
            public int onTimeBonusKes;
            public int nightBonusKes;
            public float starsEarned;
            public int xpEarned;
            public string rankTitle;
            public bool rankedUp;
            public int totalBusCreditedKes;
        }

        private const string PrefParcelAc = "ENA_ParcelAccountKes";
        private const string PrefJobsDone = "ENA_TotalJobsDone";
        private const string PrefParcelsDone = "ENA_TotalParcelsDone";
        private const string PrefUpgPrefix = "ENA_Upg_";

        public int ParcelAccountKes { get; private set; }
        public int TotalJobsCompleted { get; private set; }
        public int TotalParcelsDelivered { get; private set; }
        public KenyaRegionalParcelCatalog.ParcelManifest CurrentManifest { get; private set; }

        public bool IsGarageOpen { get; private set; }
        public bool IsReceiptOpen { get; private set; }
        public bool IsManagerOpen { get; private set; }
        public bool UnderglowEnabled { get; set; } = true;
        public static bool AnyModalOpenStatic => (Instance != null && (Instance.IsGarageOpen || Instance.IsReceiptOpen || Instance.IsManagerOpen))
            || EnaCoachPassengerManifest.AnyModalOpenStatic;

        private int garageTab = 0; // 0 = Service & Upgrades, 1 = Controls & Settings

        private MarcopoloBusController bus;
        private EnaCoachG7RigController rig;
        private KenyaServiceGarageZone activeGarage;
        private JobReceipt latestReceipt;
        private BusStageZone managerStage;
        private GameObject visualUpgradesRoot;
        private GameObject underglowObj;
        private Vector2 garageScroll;
        private float advisorDismissUntil;
        private float lastAdviceToastTime = -30f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            bus = GetComponent<MarcopoloBusController>();
            rig = GetComponent<EnaCoachG7RigController>();
            ParcelAccountKes = PlayerPrefs.GetInt(PrefParcelAc, 0);
            TotalJobsCompleted = PlayerPrefs.GetInt(PrefJobsDone, 0);
            TotalParcelsDelivered = PlayerPrefs.GetInt(PrefParcelsDone, 0);
        }

        private void Start()
        {
            RefreshCurrentManifestForActiveHub();
            ApplyAllOwnedUpgrades();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool HasUpgrade(UpgradeId id) => PlayerPrefs.GetInt(PrefUpgPrefix + id, 0) == 1;

        public void SetCurrentManifest(KenyaRegionalParcelCatalog.ParcelManifest manifest)
        {
            CurrentManifest = manifest;
        }

        public void RefreshCurrentManifestForActiveHub()
        {
            int hub = 0;
            if (KenyaEts2JobBoard.HasActiveJob) hub = KenyaEts2JobBoard.ActiveJob.startHub;
            else if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveRoute.stopHubIndices != null && StreetGameLoop.Instance.ActiveRoute.stopHubIndices.Length > 0)
                hub = StreetGameLoop.Instance.ActiveRoute.stopHubIndices[0];
            else if (BusStageZone.ActiveInsideStage != null) hub = BusStageZone.ActiveInsideStage.stageIndex;
            CurrentManifest = KenyaRegionalParcelCatalog.GenerateManifest(hub, TotalJobsCompleted);
            KenyaEts2JobBoard.AssignManifestDestination(CurrentManifest, KenyaEts2JobBoard.CurrentDestinationHub);
        }

        public int SettleLoadedManifestOnDelivery(string arrivalTown)
        {
            if (CurrentManifest == null) return 0;
            CurrentManifest.delivered = true;
            if (!CurrentManifest.loadedOnBus || CurrentManifest.paidToParcelAccount) return 0;
            CurrentManifest.paidToParcelAccount = true;
            int paid = CurrentManifest.totalFeeKes;
            string dest = string.IsNullOrEmpty(arrivalTown) ? KenyaEts2JobBoard.CurrentDestinationName : arrivalTown;
            CreditParcelAccount(paid, CurrentManifest.totalItems, CurrentManifest.originName, $"{CurrentManifest.shortSummary} -> {dest}");
            return paid;
        }

        public void CreditParcelAccount(int amountKes, int itemCount, string originTown, string summary)
        {
            if (amountKes <= 0) return;
            ParcelAccountKes += amountKes;
            TotalParcelsDelivered += Mathf.Max(0, itemCount);
            PlayerPrefs.SetInt(PrefParcelAc, ParcelAccountKes);
            PlayerPrefs.SetInt(PrefParcelsDone, TotalParcelsDelivered);
            PlayerPrefs.Save();

            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null)
                bridge.ShowDiscoveryBanner($"EPH PARCEL PAID: +KES {amountKes:N0} -> EPH PARCEL A/C",
                    $"{originTown}: {summary}  (EPH Bal: KES {ParcelAccountKes:N0})", 5.2f);
            EnaCoachPassengerManifest.RecordBankTransaction("EPH PARCEL", $"{originTown} ({itemCount} items -> EPH)", amountKes);
        }

        public bool TransferAllParcelsToBusAccount()
        {
            if (ParcelAccountKes <= 0) return false;
            int amt = ParcelAccountKes;
            ParcelAccountKes = 0;
            PlayerPrefs.SetInt(PrefParcelAc, 0);
            PlayerPrefs.Save();
            StreetGameLoop.Instance?.AwardBonusKes(amt, "EPH PARCEL A/C TRANSFER");
            EnaCoachPassengerManifest.RecordBankTransaction("EPH XFER", "EPH Parcel A/C -> Bus Bank", amt);
            KenyaStreetAudio.Instance?.PlayPickupBlip();
            rig?.ShowHudToast($"TRANSFERRED KES {amt:N0} FROM EPH PARCEL A/C TO BUS A/C!", 2.8f);
            return true;
        }

        public void ShowJobCompleteReceipt(JobReceipt receipt)
        {
            latestReceipt = receipt;
            TotalJobsCompleted++;
            PlayerPrefs.SetInt(PrefJobsDone, TotalJobsCompleted);
            PlayerPrefs.Save();
            IsReceiptOpen = true;
            IsGarageOpen = false;
            IsManagerOpen = false;
            EnaCoachPassengerManifest.Instance?.CloseAll();
            rig?.SetMouseLookEnabled(false, showToast: false);
            KenyaStreetAudio.Instance?.PlayMilestoneSting();
        }

        public void OpenGarage(KenyaServiceGarageZone zone)
        {
            activeGarage = zone;
            garageTab = 0;
            IsGarageOpen = true;
            IsReceiptOpen = false;
            IsManagerOpen = false;
            EnaCoachPassengerManifest.Instance?.CloseAll();
            rig?.SetMouseLookEnabled(false, showToast: false);
            EnaDashScreensRenderer.ActiveNavigator?.ClearTemporaryGpsTarget();
        }

        public void OpenStationManager(BusStageZone stage)
        {
            managerStage = stage;
            bool carryingActive = CurrentManifest != null && CurrentManifest.loadedOnBus && !CurrentManifest.delivered;
            if (!carryingActive && stage != null && (CurrentManifest == null || CurrentManifest.originHub != stage.stageIndex))
            {
                CurrentManifest = KenyaRegionalParcelCatalog.GenerateManifest(stage.stageIndex, TotalJobsCompleted);
                KenyaEts2JobBoard.AssignManifestDestination(CurrentManifest, KenyaEts2JobBoard.CurrentDestinationHub);
            }
            IsManagerOpen = true;
            IsGarageOpen = false;
            IsReceiptOpen = false;
            EnaCoachPassengerManifest.Instance?.CloseAll();
            rig?.SetMouseLookEnabled(false, showToast: false);
        }

        public void CloseAllModals()
        {
            IsGarageOpen = false;
            IsReceiptOpen = false;
            IsManagerOpen = false;
        }

        public bool TryBuyUpgrade(UpgradeDef def)
        {
            if (HasUpgrade(def.id)) return true;
            var loop = StreetGameLoop.Instance;
            if (loop == null || !loop.TrySpendKes(def.costKes))
            {
                rig?.ShowHudToast($"NEED KES {def.costKes:N0} IN BUS A/C (TRANSFER EPH PARCEL A/C?)", 2.6f);
                return false;
            }
            EnaCoachPassengerManifest.RecordBankTransaction("UPGRADE", def.title, -def.costKes);
            PlayerPrefs.SetInt(PrefUpgPrefix + def.id, 1);
            PlayerPrefs.Save();
            if (def.id == UpgradeId.CeramicCoat && bus != null) bus.WashBus(100f);
            ApplyAllOwnedUpgrades();
            KenyaStreetAudio.Instance?.PlayMilestoneSting();
            rig?.ShowHudToast($"INSTALLED: {def.title.ToUpperInvariant()}!", 3.0f);
            return true;
        }

        public void ApplyAllOwnedUpgrades()
        {
            if (bus != null)
            {
                bus.ApplyUpgradeModifiers(
                    stage2Engine: HasUpgrade(UpgradeId.EngineStage2),
                    twinTank: HasUpgrade(UpgradeId.TwinDieselTank),
                    reinforcedChassis: HasUpgrade(UpgradeId.ReinforcedChassis),
                    ceramicCoat: HasUpgrade(UpgradeId.CeramicCoat));
            }
            RebuildVisualUpgrades();
        }

        private void RebuildVisualUpgrades()
        {
            if (visualUpgradesRoot != null) Destroy(visualUpgradesRoot);
            bool roof = HasUpgrade(UpgradeId.VipRoofLedBar);
            bool under = HasUpgrade(UpgradeId.VipUnderglow);
            bool mood = HasUpgrade(UpgradeId.VipCabinMoodLed);
            if (!roof && !under && !mood) return;

            visualUpgradesRoot = new GameObject("ENA_VIP_InstalledUpgrades");
            visualUpgradesRoot.transform.SetParent(transform, false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");

            Material Mk(string nm, Color c, float sm, float mt, Color? emit = null)
            {
                var m = new Material(lit) { name = nm };
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", sm);
                m.SetFloat("_Metallic", mt);
                if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
                return m;
            }
            void P(PrimitiveType pt, string nm, Transform par, Vector3 lp, Vector3 sc, Material m, Vector3 eul = default)
            {
                var g = GameObject.CreatePrimitive(pt);
                g.name = nm;
                var c = g.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c); // Safe under dynamic Rigidbody!
                g.transform.SetParent(par, false);
                g.transform.localPosition = lp;
                g.transform.localRotation = Quaternion.Euler(eul);
                g.transform.localScale = sc;
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (roof)
            {
                var mBar = Mk("Upg_LedWhite", Color.white, 0.85f, 0.1f, new Color(1f, 0.96f, 0.85f) * 3.8f);
                var mAmber = Mk("Upg_LedAmber", new Color(1f, 0.56f, 0.06f), 0.7f, 0.1f, new Color(1f, 0.52f, 0.04f) * 3.4f);
                var mChrome = Mk("Upg_Chrome", new Color(0.90f, 0.92f, 0.95f), 0.95f, 0.96f);
                // Sleek LED lightbar mounted cleanly on front roof brow (above windshield)
                P(PrimitiveType.Cube, "RoofLedHousing", visualUpgradesRoot.transform, new(-0.12f, 3.66f, 5.75f), new(1.75f, 0.09f, 0.14f), mChrome);
                P(PrimitiveType.Cube, "RoofLedCore", visualUpgradesRoot.transform, new(-0.12f, 3.66f, 5.83f), new(1.45f, 0.06f, 0.03f), mBar);
                P(PrimitiveType.Cube, "RoofStrobeL", visualUpgradesRoot.transform, new(-0.92f, 3.66f, 5.83f), new(0.14f, 0.06f, 0.03f), mAmber);
                P(PrimitiveType.Cube, "RoofStrobeR", visualUpgradesRoot.transform, new( 0.68f, 3.66f, 5.83f), new(0.14f, 0.06f, 0.03f), mAmber);
                // Twin gleaming chrome roof express air-horns
                P(PrimitiveType.Cylinder, "AirHornL", visualUpgradesRoot.transform, new(-0.78f, 3.74f, 5.35f), new(0.10f, 0.36f, 0.10f), mChrome, new(90f, 0f, 0f));
                P(PrimitiveType.Cylinder, "AirHornR", visualUpgradesRoot.transform, new( 0.54f, 3.74f, 5.35f), new(0.10f, 0.36f, 0.10f), mChrome, new(90f, 0f, 0f));
            }
            if (under)
            {
                underglowObj = new GameObject("VipUnderglowStrips");
                underglowObj.transform.SetParent(visualUpgradesRoot.transform, false);
                var mGlow = Mk("Upg_Underglow", new Color(1f, 0.44f, 0.04f), 0.7f, 0.0f, new Color(1f, 0.42f, 0.02f) * 3.0f);
                P(PrimitiveType.Cube, "SkirtGlowL", underglowObj.transform, new(-1.34f, 0.36f, 0.0f), new(0.05f, 0.04f, 10.2f), mGlow);
                P(PrimitiveType.Cube, "SkirtGlowR", underglowObj.transform, new( 1.12f, 0.36f, 0.0f), new(0.05f, 0.04f, 10.2f), mGlow);
                underglowObj.SetActive(UnderglowEnabled);
            }
            if (mood)
            {
                var mBlue = Mk("Upg_CabinMood", new Color(0.22f, 0.62f, 1.0f), 0.7f, 0.0f, new Color(0.20f, 0.58f, 1.0f) * 2.4f);
                P(PrimitiveType.Cube, "MoodStripL", visualUpgradesRoot.transform, new(-1.12f, 3.22f, -0.9f), new(0.04f, 0.04f, 9.8f), mBlue);
                P(PrimitiveType.Cube, "MoodStripR", visualUpgradesRoot.transform, new( 0.88f, 3.22f, -0.9f), new(0.04f, 0.04f, 9.8f), mBlue);
            }
        }

        private void Update()
        {
            if (bus == null) return;
            if (underglowObj != null && underglowObj.activeSelf != UnderglowEnabled)
                underglowObj.SetActive(UnderglowEnabled);

            // Periodic low-fuel / low-condition audio-toast reminder (never spams!)
            bool lowFuel = bus.FuelPercent <= 28f;
            bool lowCond = bus.ConditionPercent <= 65f;
            if ((lowFuel || lowCond) && !IsGarageOpen && Time.unscaledTime - lastAdviceToastTime > 45f && bus.CurrentSpeedKmh > 5f)
            {
                lastAdviceToastTime = Time.unscaledTime;
                string why = lowFuel && lowCond ? "LOW DIESEL & BUS SERVICE DUE" : (lowFuel ? $"LOW DIESEL ({bus.FuelPercent:0}%)" : $"BUS CONDITION LOW ({bus.ConditionPercent:0}%)");
                rig?.ShowHudToast($"{why} — CLICK GPS -> GARAGE!", 3.6f);
            }
        }

        public bool RouteToNearestGarage()
        {
            if (bus == null || KenyaServiceGarageZone.All.Count == 0) return false;
            var best = KenyaServiceGarageZone.FindNearest(bus.transform.position);
            if (best == null) return false;
            Vector3 wp = best.transform.TransformPoint(best.bayLocalCenter);
            EnaDashScreensRenderer.ActiveNavigator?.SetTemporaryGpsTarget(wp, best.garageName);
            rig?.ShowHudToast($"GPS ROUTING TO {best.garageName}!", 2.8f);
            return true;
        }

        public bool RouteToNearestFuel()
        {
            if (bus == null || KenyaFuelStationZone.All.Count == 0) return false;
            var best = KenyaFuelStationZone.FindNearest(bus.transform.position);
            if (best == null) return false;
            EnaDashScreensRenderer.ActiveNavigator?.SetTemporaryGpsTarget(best.transform.position, best.stationName.ToUpperInvariant());
            rig?.ShowHudToast($"GPS ROUTING TO {best.stationName.ToUpperInvariant()}!", 2.8f);
            return true;
        }

        public void TowToNearestGarage()
        {
            if (bus == null) return;
            var best = KenyaServiceGarageZone.FindNearest(bus.transform.position);
            if (best == null) return;
            const int towFee = 1500;
            StreetGameLoop.Instance?.TrySpendKes(towFee);
            EnaCoachPassengerManifest.RecordBankTransaction("TOW", best.garageName, -towFee);
            Vector3 wp = best.transform.TransformPoint(best.bayLocalCenter + new Vector3(0f, 0.25f, 0f));
            BusStageZone.ClearActiveInsideStage();
            bus.transform.SetPositionAndRotation(wp, best.transform.rotation);
            bus.SetParkedInStationEngineOff();
            OpenGarage(best);
            rig?.ShowHudToast($"TOWED TO {best.garageName} (-KES {towFee:N0})", 3.0f);
        }

        public void DrawModalsAndAdvisor(GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnAmber, GUIStyle btnWarn)
        {
            if (bus == null) return;
            var loop = StreetGameLoop.Instance;
            int busKes = loop != null ? loop.TotalKesEarned : 50000;

            // 1. Maintenance suggestion banner (strictly when fuel <= 28% or condition <= 65% and no modal is open!)
            bool mapOpen = EnaCoachKenyaMapBridge.IsFullMapOpenStatic || (rig != null && rig.IsJobBoardOpen);
            bool needAlert = (bus.FuelPercent <= 28f || bus.ConditionPercent <= 65f) && !AnyModalOpenStatic && !mapOpen && Time.unscaledTime >= advisorDismissUntil;
            if (needAlert)
            {
                float bw = 540f, bh = 50f;
                float bx = (Screen.width - bw) * 0.5f;
                float by = 62f;
                string headline = bus.FuelPercent <= 28f && bus.ConditionPercent <= 65f
                    ? $"LOW FUEL ({bus.FuelPercent:0}%) & SERVICE NEEDED ({bus.ConditionPercent:0}%)"
                    : (bus.FuelPercent <= 28f ? $"LOW DIESEL ({bus.FuelPercent:0}%) — REFUEL SOON!" : $"BUS CONDITION ({bus.ConditionPercent:0}%) — VISIT GARAGE!");
                GUI.Box(new Rect(bx, by, bw, bh), $"<size=11><color=#FFD24A><b>! {headline}</b></color></size>", panel);
                float rx = bx + 8f, ry = by + 23f;
                if (GUI.Button(new Rect(rx, ry, 118f, 22f), "GPS -> GARAGE", btnAmber)) RouteToNearestGarage();
                if (GUI.Button(new Rect(rx + 122f, ry, 108f, 22f), "GPS -> FUEL", btnOn)) RouteToNearestFuel();
                if (bus.FuelPercent <= 10f || bus.ConditionPercent <= 30f)
                {
                    if (GUI.Button(new Rect(rx + 234f, ry, 148f, 22f), "TOW GARAGE (1,500)", btnWarn)) TowToNearestGarage();
                }
                else if (EnaDashScreensRenderer.ActiveNavigator != null && EnaDashScreensRenderer.ActiveNavigator.HasTemporaryGpsTarget)
                {
                    if (GUI.Button(new Rect(rx + 234f, ry, 120f, 22f), "CLEAR DETOUR", btnOff))
                        EnaDashScreensRenderer.ActiveNavigator.ClearTemporaryGpsTarget();
                }
                if (GUI.Button(new Rect(bx + bw - 68f, ry, 60f, 22f), "LATER", btnOff)) advisorDismissUntil = Time.unscaledTime + 60f;
            }
            else if (!AnyModalOpenStatic && !mapOpen && EnaDashScreensRenderer.ActiveNavigator != null && EnaDashScreensRenderer.ActiveNavigator.HasTemporaryGpsTarget)
            {
                float bx = (Screen.width - 360f) * 0.5f;
                GUI.Box(new Rect(bx, 62f, 360f, 26f), $"<size=10><color=#42D8FF><b>DETOUR: {EnaDashScreensRenderer.ActiveNavigator.TemporaryTargetLabel}</b></color></size>", panel);
                if (GUI.Button(new Rect(bx + 266f, 65f, 88f, 20f), "RESUME JOB", btnOff))
                    EnaDashScreensRenderer.ActiveNavigator.ClearTemporaryGpsTarget();
            }

            if (IsGarageOpen) DrawGarageModal(panel, btnOff, btnOn, btnAmber, btnWarn, busKes);
            else if (IsReceiptOpen && latestReceipt != null) DrawReceiptModal(panel, btnOff, btnOn, btnAmber, btnWarn, busKes);
            else if (IsManagerOpen) DrawStationManagerModal(panel, btnOff, btnOn, btnAmber, btnWarn, busKes);
        }

        private void DrawGarageModal(GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnAmber, GUIStyle btnWarn, int busKes)
        {
            float mw = Mathf.Min(Screen.width - 48f, 820f);
            float mh = Mathf.Min(Screen.height - 64f, 560f);
            Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            GUI.Box(r, "", panel);
            string gTitle = activeGarage != null ? activeGarage.garageName : "ENA COACH GARAGE & SETTINGS [F12]";
            GUI.Label(new Rect(r.x + 16f, r.y + 10f, mw - 240f, 40f),
                $"<size=16><color=#42D8FF><b>{gTitle}</b></color></size>\n<size=11><color=#C8DCF0>BUS A/C: <b>KES {busKes:N0}</b>  •  EPH PARCEL A/C: <b>KES {ParcelAccountKes:N0}</b>  •  COND: <b>{bus.ConditionPercent:0}%</b>  •  FUEL: <b>{bus.FuelPercent:0}%</b>  •  CLEAN: <b>{bus.CleanlinessPercent:0}%</b></color></size>",
                panel);
            if (activeGarage == null && GUI.Button(new Rect(r.x + mw - 236f, r.y + 14f, 122f, 28f), "GPS -> GARAGE", btnAmber))
            {
                RouteToNearestGarage();
                CloseAllModals();
            }
            if (GUI.Button(new Rect(r.x + mw - 108f, r.y + 14f, 92f, 28f), "CLOSE [ESC]", btnWarn)) CloseAllModals();

            // 2-Tab ETS2 Workshop Header (Service & Upgrades | Controls & Settings)
            float tabY = r.y + 54f;
            float tabW = (mw - 40f) * 0.5f;
            if (GUI.Button(new Rect(r.x + 16f, tabY, tabW, 28f), "SERVICE & UPGRADES", garageTab == 0 ? btnOn : btnOff)) garageTab = 0;
            if (GUI.Button(new Rect(r.x + 24f + tabW, tabY, tabW, 28f), "CONTROLS & SETTINGS", garageTab == 1 ? btnOn : btnOff)) garageTab = 1;

            if (garageTab == 1)
            {
                Rect setR = new(r.x + 16f, tabY + 38f, mw - 32f, mh - 108f);
                EnaCoachCabinTvAndSettings.Instance?.DrawSettingsTab(setR, panel, btnOff, btnOn, btnAmber);
                return;
            }

            // Quick Service Row
            float sy = tabY + 36f, sx = r.x + 16f;
            float dmg = Mathf.Max(0f, 100f - bus.ConditionPercent);
            int repairCost = Mathf.CeilToInt(dmg * 35f);
            float needFuel = Mathf.Max(0f, 100f - bus.FuelPercent);
            int fuelCost = Mathf.CeilToInt(needFuel * 18f);
            int washCost = bus.DirtPercent > 5f ? 300 : 0;
            var loop = StreetGameLoop.Instance;

            if (GUI.Button(new Rect(sx, sy, 185f, 36f), repairCost > 0 ? $"REPAIR {bus.ConditionPercent:0}%->100%\nKES {repairCost:N0}" : "CONDITION 100% OK", repairCost > 0 ? btnAmber : btnOn) && repairCost > 0)
            {
                if (loop == null || loop.TrySpendKes(repairCost))
                {
                    bus.RepairCondition(100f);
                    EnaCoachPassengerManifest.RecordBankTransaction("REPAIR", gTitle, -repairCost);
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    rig?.ShowHudToast($"BUS REPAIRED TO 100% (-KES {repairCost:N0})", 2.4f);
                }
                else rig?.ShowHudToast("NOT ENOUGH KES IN BUS A/C!", 2.0f);
            }
            if (GUI.Button(new Rect(sx + 193f, sy, 185f, 36f), fuelCost > 0 ? $"FILL DIESEL {bus.FuelPercent:0}%->100%\nKES {fuelCost:N0}" : "DIESEL 100% FULL", fuelCost > 0 ? btnAmber : btnOn) && fuelCost > 0)
            {
                if (loop == null || loop.TrySpendKes(fuelCost))
                {
                    bus.RefuelPercent(100f);
                    EnaCoachPassengerManifest.RecordBankTransaction("DIESEL", gTitle, -fuelCost);
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    rig?.ShowHudToast($"DIESEL FULL (-KES {fuelCost:N0})", 2.4f);
                }
                else rig?.ShowHudToast("NOT ENOUGH KES IN BUS A/C!", 2.0f);
            }
            if (GUI.Button(new Rect(sx + 386f, sy, 185f, 36f), washCost > 0 ? $"WASH & WAX ({bus.CleanlinessPercent:0}%)\nKES {washCost:N0}" : "SPARKLING CLEAN", washCost > 0 ? btnAmber : btnOn) && washCost > 0)
            {
                if (loop == null || loop.TrySpendKes(washCost))
                {
                    bus.WashBus(100f);
                    EnaCoachPassengerManifest.RecordBankTransaction("WASH", gTitle, -washCost);
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    rig?.ShowHudToast($"WASHED & WAXED (-KES {washCost:N0})", 2.4f);
                }
            }
            if (GUI.Button(new Rect(sx + 579f, sy, mw - 611f, 36f), ParcelAccountKes > 0 ? $"TRANSFER EPH A/C\n+KES {ParcelAccountKes:N0}" : "EPH PARCEL A/C: KES 0", ParcelAccountKes > 0 ? btnOn : btnOff))
            {
                TransferAllParcelsToBusAccount();
            }

            GUI.Label(new Rect(r.x + 16f, sy + 44f, mw - 32f, 22f), "<size=12><color=#FFD24A><b>BUSSID-STYLE COACH UPGRADES & VISUAL UPDATES (SAVED PERMANENTLY)</b></color></size>", panel);
            Rect viewR = new(r.x + 16f, sy + 70f, mw - 32f, mh - 176f);
            float rowH = 50f;
            Rect contR = new(0f, 0f, viewR.width - 18f, Upgrades.Length * (rowH + 6f));
            garageScroll = GUI.BeginScrollView(viewR, garageScroll, contR);
            for (int i = 0; i < Upgrades.Length; i++)
            {
                var u = Upgrades[i];
                bool owned = HasUpgrade(u.id);
                float cy = i * (rowH + 6f);
                GUI.Box(new Rect(0f, cy, contR.width, rowH),
                    $"<size=13><b>{u.title}</b></size>\n<size=11><color=#B8D4EE>{u.desc}</color></size>", panel);
                if (owned && u.id == UpgradeId.VipUnderglow)
                {
                    if (GUI.Button(new Rect(contR.width - 170f, cy + 9f, 160f, 32f), UnderglowEnabled ? "INSTALLED • GLOW ON" : "INSTALLED • GLOW OFF", UnderglowEnabled ? btnOn : btnOff))
                        UnderglowEnabled = !UnderglowEnabled;
                }
                else
                {
                    if (GUI.Button(new Rect(contR.width - 170f, cy + 9f, 160f, 32f), owned ? "INSTALLED ✓" : $"BUY • KES {u.costKes:N0}", owned ? btnOn : btnAmber) && !owned)
                        TryBuyUpgrade(u);
                }
            }
            GUI.EndScrollView();
        }

        private void DrawReceiptModal(GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnAmber, GUIStyle btnWarn, int busKes)
        {
            float mw = 600f, mh = 436f;
            Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            var rec = latestReceipt;
            string rankLine = rec.rankedUp
                ? $"<color=#42FF7A><b>RANK UP! -> {rec.rankTitle}</b></color> (+{rec.xpEarned} XP)"
                : $"Rank: <b>{rec.rankTitle}</b>  •  <color=#42D8FF>+{rec.xpEarned} XP</color>";
            string nightRow = rec.nightBonusKes > 0 ? $"<color=#FFD24A>Night-Runner (+30%):  <b>+KES {rec.nightBonusKes:N0}</b></color>\n" : "";
            string body =
                $"<size=17><color=#42FF7A><b>JOURNEY COMPLETE — PAID TO ACCOUNT!</b></color></size>\n" +
                $"<size=12><color=#FFD24A><b>[{rec.jobCode}] {rec.routeTitle}</b></color></size>\n" +
                $"<size=11><color=#B8D4EE>Arrived: {rec.arrivalTown}</color></size>\n" +
                $"<size=13><color=#FFE066><b>★ {rec.starsEarned:0.0} / 5.0</b></color>   •   {rankLine}</size>\n\n" +
                $"<size=12>" +
                $"Passengers Alighted: <b>{rec.passengersDropped} PAX</b>   →   <b>+KES {rec.passengerFareKes:N0}</b>\n" +
                $"Dispatch Job Bonus:   <b>+KES {rec.jobBonusKes:N0}</b>\n" +
                $"VIP Pax Tip ({rec.moodPercent}% mood): <b>+KES {rec.tipBonusKes:N0}</b>\n" +
                $"On-Time Express:      <b>+KES {rec.onTimeBonusKes:N0}</b>\n" +
                nightRow +
                $"Safety Rating Bonus:  <b>+KES {rec.safetyBonusKes:N0}</b>\n" +
                $"Clean Coach Bonus:    <b>+KES {rec.cleanBonusKes:N0}</b>\n" +
                $"<color=#42FF7A><b>TOTAL CREDITED TO BUS A/C:  +KES {rec.totalBusCreditedKes:N0}</b></color>\n\n" +
                $"<color=#42D8FF>EPH Parcels Unloaded ({rec.parcelCount} items): <b>KES {rec.parcelPaidKes:N0}</b> → <b>EPH PARCEL A/C</b></color>\n" +
                $"<size=10><color=#B8D4EE>{rec.parcelSummary}</color></size>\n\n" +
                $"New Bus Account: <b>KES {busKes:N0}</b>   |   EPH Parcel Account: <b>KES {ParcelAccountKes:N0}</b>\n" +
                $"<color=#FFD24A>Would you like to rest 8 hours or take another dispatch job?</color></size>";
            GUI.Box(r, body, panel);
            float by = r.y + mh - 46f;
            if (GUI.Button(new Rect(r.x + 14f, by, 148f, 34f), "REST (+8 HRS)", btnOn))
            {
                if (KenyaTimeOfDay.Instance != null)
                    KenyaTimeOfDay.Instance.SetClockHour(Mathf.Repeat(KenyaTimeOfDay.Instance.CurrentHour + 8f, 24f), silent: false);
                KenyaEts2RouteAdvisor.Instance?.RestoreFullRestAndComfort();
                EnaCoachJourneyDirector.Instance?.RestoreMoodAfterRest();
                IsReceiptOpen = false;
                rig?.ShowHudToast("RESTED 8 HOURS — REFRESHED & READY FOR NEXT JOB [F9]!", 3.8f);
            }
            if (GUI.Button(new Rect(r.x + 168f, by, 166f, 34f), "NEXT JOB [F9]", btnAmber))
            {
                IsReceiptOpen = false;
                rig?.OpenJobBoard();
            }
            if (GUI.Button(new Rect(r.x + 340f, by, 140f, 34f), "TRANSFER EPH", ParcelAccountKes > 0 ? btnOn : btnOff))
                TransferAllParcelsToBusAccount();
            if (GUI.Button(new Rect(r.x + 486f, by, 100f, 34f), "CONTINUE", btnOff))
                IsReceiptOpen = false;
        }

        private void DrawStationManagerModal(GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnAmber, GUIStyle btnWarn, int busKes)
        {
            float mw = 540f, mh = 340f;
            Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            string stName = managerStage != null ? managerStage.stageName : "ENA COACH TERMINAL";
            int hIdx = managerStage != null ? managerStage.stageIndex : 0;
            var man = CurrentManifest ?? KenyaRegionalParcelCatalog.GenerateManifest(hIdx, TotalJobsCompleted);
            string lineTxt = "";
            for (int i = 0; i < man.lines.Count; i++)
                lineTxt += $"  • {man.lines[i].count}x {man.lines[i].item.displayName} ({man.lines[i].item.weightKg * man.lines[i].count} kg) — <b>KES {man.lines[i].count * man.lines[i].item.feeKes:N0}</b>\n";

            string destLbl = !string.IsNullOrEmpty(man.destinationName) ? man.destinationName : KenyaEts2JobBoard.CurrentDestinationName;
            string statusTag = man.paidToParcelAccount
                ? "<color=#42FF7A><b>[DELIVERED & PAID TO EPH PARCEL A/C]</b></color>"
                : (man.loadedOnBus
                    ? $"<color=#42D8FF><b>[LOADED — PAYS ON DELIVERY AT {destLbl}]</b></color>"
                    : "<color=#FFD24A><b>[READY TO LOAD — PAYS ON DELIVERY]</b></color>");
            string body =
                $"<size=16><color=#FFD24A><b>STATION MANAGER — EPH PARCEL OFFICE</b></color></size>\n" +
                $"<size=11><color=#B8D4EE>{stName}</color></size>\n\n" +
                $"<size=12>\"Karibu Captain! Here is today's regional EPH parcel manifest\n({KenyaRegionalParcelCatalog.GetHubSpecialtyTag(hIdx)}):\"</size>\n\n" +
                $"<size=11>{lineTxt}</size>\n" +
                $"<size=12>Total Manifest: <b>{man.totalItems} parcels — KES {man.totalFeeKes:N0}</b> {statusTag}" +
                $"\nBUS A/C: <b>KES {busKes:N0}</b>   |   EPH PARCEL A/C: <b>KES {ParcelAccountKes:N0}</b></size>";
            GUI.Box(r, body, panel);
            float by = r.y + mh - 46f;
            if (!man.loadedOnBus && !man.paidToParcelAccount)
            {
                if (GUI.Button(new Rect(r.x + 16f, by, 175f, 34f), $"LOAD PARCELS (KES {man.totalFeeKes:N0})", btnOn))
                {
                    man.loadedOnBus = true;
                    man.delivered = false;
                    KenyaEts2JobBoard.AssignManifestDestination(man, KenyaEts2JobBoard.CurrentDestinationHub);
                    CurrentManifest = man;
                    if (managerStage != null) managerStage.MarkManifestCollectedFromManager(man);
                    if (EnaCoachPassengerCrew.Instance != null)
                        foreach (var l in man.lines) EnaCoachPassengerCrew.Instance.AddRegionalCargoVisual(l.item.kind);
                    bus.SetLuggageOpen(true);
                    rig?.ShowHudToast($"EPH PARCELS LOADED — DELIVER TO {KenyaEts2JobBoard.CurrentDestinationName} FOR +KES {man.totalFeeKes:N0}!", 4.0f);
                }
            }
            else if (GUI.Button(new Rect(r.x + 16f, by, 175f, 34f), ParcelAccountKes > 0 ? "TRANSFER -> BUS A/C" : "UNLOAD AT DEST [Y]", ParcelAccountKes > 0 ? btnOn : btnOff))
            {
                if (ParcelAccountKes > 0) TransferAllParcelsToBusAccount();
                else rig?.ShowHudToast($"Drive to {destLbl} & open Bay [Y] to unload & get paid!", 3.2f);
            }
            if (GUI.Button(new Rect(r.x + 199f, by, 165f, 34f), "DISPATCH JOBS [F9]", btnAmber))
            {
                IsManagerOpen = false;
                rig?.OpenJobBoard();
            }
            if (GUI.Button(new Rect(r.x + 372f, by, 152f, 34f), "CLOSE [ESC]", btnWarn))
                IsManagerOpen = false;
        }
    }
}
