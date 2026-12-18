using System.Collections.Generic;
using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// ETS2 / BUSSID-style Career Progression, Passenger Comfort/Mood, Schedule ETA,
    /// Night-Runner Dispatch Mode (+30%), Kenyan Conductor Call-Outs, and Fleet Horn-Salute Bonus!
    /// Auto-attached alongside EnaCoachUpgradeAndEconomy on the player's Marcopolo G7.
    /// </summary>
    public sealed class EnaCoachJourneyDirector : MonoBehaviour
    {
        public static EnaCoachJourneyDirector Instance { get; private set; }

        /// <summary>0 = Day (10:30), 1 = Sunset (17:45), 2 = Night-Runner (21:15, +30% bonus!).</summary>
        public static int SelectedDepartureTimeMode { get; set; } = 0;

        /// <summary>When false (Job mode), off-route roads are closed by barriers. When true (Free Roam), ALL Kenya roads open!</summary>
        public static bool IsFreeRoamMode { get; private set; } = false;

        public static void SetFreeRoamMode(bool on, bool silent = false)
        {
            if (on && KenyaEts2JobBoard.IsTripLockedInProgress)
            {
                KenyaEts2JobBoard.TryGuardJobChange(out _, showFeedback: !silent);
                return;
            }
            IsFreeRoamMode = on;
            KenyaRouteRoadClosures.Instance?.ApplyForCurrentRoute(force: true);
            if (!silent)
            {
                string msg = on ? "FREE ROAM: ALL KENYA ROADS OPEN" : "JOB MODE: OFF-ROUTE ROADS CLOSED";
                EnaCoachKenyaMapBridge.Instance?.rig?.ShowHudToast(msg, 2.8f);
            }
        }

        private const string PrefXp = "ENA_DriverXp";
        private const string PrefAvgStarX10 = "ENA_AvgStarX10";
        private const string PrefRatedTrips = "ENA_RatedTrips";

        public int DriverXp { get; private set; }
        public float AverageStars { get; private set; } = 4.8f;
        public int RatedTrips { get; private set; }
        public float PassengerMood { get; private set; } = 92f; // 0..100%
        public bool TripActive { get; private set; }
        public bool ActiveTripIsNightRunner { get; private set; }
        public float TargetEtaSeconds { get; private set; }
        public float ElapsedTripSeconds { get; private set; }
        public bool IsOnTime => !TripActive || ElapsedTripSeconds <= TargetEtaSeconds;
        public int FleetSalutesEarned { get; private set; }

        public string RankTitle => GetRankTitleForXp(DriverXp);

        private MarcopoloBusController bus;
        private EnaCoachG7RigController rig;
        private Vector3 prevVel;
        private float prevCond = 100f;
        private float lastCalloutTime = -20f;
        private float lastSpeedWarnTime = -20f;
        private float lastRainWiperWarnTime = -20f;
        private float lastDoorWarnTime = -20f;
        private float lastSaluteBonusTime = -25f;
        private bool approachAnnounced;
        private string activeDestName = "";
        private readonly HashSet<KenyaSplineTraffic> salutedCoaches = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            SelectedDepartureTimeMode = 0;
            IsFreeRoamMode = false;
        }

        public static string GetRankTitleForXp(int xp)
        {
            if (xp >= 7000) return "ENA FLEET LEGEND";
            if (xp >= 3500) return "NIGHT-RUNNER VIP";
            if (xp >= 1500) return "EXPRESS CAPTAIN";
            if (xp >= 500)  return "STAGE CAPTAIN";
            return "TRAINEE DRIVER";
        }

        private void Awake()
        {
            Instance = this;
            bus = GetComponent<MarcopoloBusController>();
            rig = GetComponent<EnaCoachG7RigController>();
            DriverXp = PlayerPrefs.GetInt(PrefXp, 0);
            RatedTrips = PlayerPrefs.GetInt(PrefRatedTrips, 0);
            AverageStars = Mathf.Clamp(PlayerPrefs.GetInt(PrefAvgStarX10, 48) * 0.1f, 1.0f, 5.0f);
            if (bus != null) prevCond = bus.ConditionPercent;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void ApplyDepartureTimeMode(EnaCoachG7RigController rig, MarcopoloBusController bus)
        {
            int mode = Mathf.Clamp(SelectedDepartureTimeMode, 0, 2);
            if (rig != null)
            {
                // EnaCoachG7RigController presets: 0 = Golden, 1 = Noon, 2 = Sunset, 3 = Night
                int preset = mode == 0 ? 0 : (mode == 1 ? 2 : 3);
                rig.SetLightingPreset(preset);
                if (mode >= 1)
                    rig.ShowHudToast("It's evening/night Captain — switch on Headlights [L], Deco [G] & Cabin [I]!", 4.2f);
            }
            else if (KenyaTimeOfDay.Instance != null)
            {
                float h = mode == 0 ? 10.5f : (mode == 1 ? 17.75f : 21.25f);
                KenyaTimeOfDay.Instance.SetClockHour(h, silent: true);
            }
            // All bus lights are strictly player-controlled — NEVER auto-turn them on!
            if (Instance != null) Instance.ActiveTripIsNightRunner = (mode == 2);
        }

        public void OnBoardingStarted(string stageName, bool isFinalTerminal)
        {
            if (isFinalTerminal)
            {
                SayConductor($"CONDUCTOR: Tumefika {stageName.ToUpperInvariant()}! Open Bay [Y] for luggage!", force: true);
            }
            else
            {
                SayConductor("CONDUCTOR: Karibu! Seats filling up — close Door [O] & Bay [Y] when all clear!", force: true);
            }
        }

        public void OnDepartOrigin(string destName, float remainingMeters)
        {
            TripActive = true;
            ElapsedTripSeconds = 0f;
            float distM = remainingMeters > 80f ? remainingMeters : 3200f;
            // Generous, exciting schedule (~15.5 m/s avg highway pace + 75s terminal buffer)
            TargetEtaSeconds = Mathf.Clamp(distM / 15.5f + 75f, 110f, 1800f);
            ActiveTripIsNightRunner = SelectedDepartureTimeMode == 2
                || (KenyaTimeOfDay.Instance != null && KenyaTimeOfDay.Instance.CurrentPreset == KenyaTimeOfDay.TimePreset.Night);
            PassengerMood = Mathf.Clamp(PassengerMood + 6f, 82f, 96f);
            approachAnnounced = false;
            activeDestName = string.IsNullOrEmpty(destName) ? "DESTINATION" : destName.ToUpperInvariant();
            string nightTag = ActiveTripIsNightRunner ? " (NIGHT-RUNNER +30%!)" : "";
            SayConductor($"CONDUCTOR: Safari Njema Captain! Heading to {activeDestName}{nightTag}!", force: true);
        }

        public void OnMealStopCompleted(string hotelName, int bonusKes = 750)
        {
            PassengerMood = 100f;
            EnaCoachPassengerManifest.RecordBankTransaction("MEAL STOP", hotelName, bonusKes);
            SayConductor($"CONDUCTOR: Passengers refreshed at {hotelName} — mood 100%!", force: true);
        }

        public void RestoreMoodAfterRest() => PassengerMood = 100f;

        public void ApplyAnimalCollisionFine(string animalName, int fineKes)
        {
            string nm = string.IsNullOrEmpty(animalName) ? "Livestock" : animalName;
            int fine = Mathf.Max(500, fineKes);
            EnaCoachCabinTvAndSettings.Instance?.PlayFineAlert();
            StreetGameLoop.Instance?.DeductFineKes(fine, $"HIT {nm.ToUpperInvariant()}");
            EnaCoachPassengerManifest.RecordBankTransaction("FINE", $"Hit {nm}", -fine);
            PassengerMood = Mathf.Clamp(PassengerMood - 12f, 5f, 100f);
            EnaCoachKenyaMapBridge.Instance?.ShowDiscoveryBanner(
                $"ANIMAL HIT! -KES {fine:N0} FINE",
                $"Struck {nm} • Deducted instantly from BUS BANK A/C • Mood -12%", 5.4f);
            SayConductor($"CONDUCTOR: Pole sana! Hit {nm} — KES {fine:N0} fine deducted!", force: true);
        }

        public string FormatEtaLabel()
        {
            if (!TripActive) return "";
            float diff = TargetEtaSeconds - ElapsedTripSeconds;
            bool onTime = diff >= 0f;
            int absSec = Mathf.CeilToInt(Mathf.Abs(diff));
            int m = absSec / 60;
            int s = absSec % 60;
            return onTime
                ? $"<color=#42FF7A>ETA {m}:{s:00} ON TIME</color>"
                : $"<color=#FF7744>LATE +{m}:{s:00}</color>";
        }

        public void EvaluateArrivalBonuses(
            int baseFareAndJobKes,
            out int moodPct,
            out int tipBonusKes,
            out int onTimeBonusKes,
            out int nightBonusKes,
            out float starsEarned,
            out int xpEarned,
            out string rankTitle,
            out bool rankedUp)
        {
            moodPct = Mathf.RoundToInt(Mathf.Clamp(PassengerMood, 0f, 100f));
            bool isNight = ActiveTripIsNightRunner
                || SelectedDepartureTimeMode == 2
                || (KenyaTimeOfDay.Instance != null && KenyaTimeOfDay.Instance.CurrentPreset == KenyaTimeOfDay.TimePreset.Night);

            tipBonusKes = moodPct >= 55 ? Mathf.RoundToInt(Mathf.InverseLerp(55f, 100f, moodPct) * 1800f) : 0;
            onTimeBonusKes = IsOnTime ? 1000 : 0;
            nightBonusKes = isNight ? Mathf.RoundToInt(baseFareAndJobKes * 0.30f) : 0;

            float rawStars = 2.0f + Mathf.InverseLerp(35f, 96f, moodPct) * 2.5f + (IsOnTime ? 0.5f : 0f);
            starsEarned = Mathf.Round(Mathf.Clamp(rawStars, 1.5f, 5.0f) * 10f) * 0.1f;

            string prevRank = RankTitle;
            xpEarned = 220 + Mathf.RoundToInt(moodPct * 1.4f) + (IsOnTime ? 80 : 0) + (isNight ? 120 : 0);
            DriverXp += xpEarned;
            RatedTrips++;
            AverageStars = Mathf.Clamp(((AverageStars * Mathf.Max(1, RatedTrips - 1)) + starsEarned) / RatedTrips, 1.0f, 5.0f);
            PlayerPrefs.SetInt(PrefXp, DriverXp);
            PlayerPrefs.SetInt(PrefRatedTrips, RatedTrips);
            PlayerPrefs.SetInt(PrefAvgStarX10, Mathf.RoundToInt(AverageStars * 10f));
            PlayerPrefs.Save();

            rankTitle = RankTitle;
            rankedUp = rankTitle != prevRank;
            TripActive = false;
            ActiveTripIsNightRunner = false;
            PassengerMood = 92f;
        }

        private void Update()
        {
            if (bus == null || !EnaCoachKenyaMapBridge.IsActiveMapBridge) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f || EnaCoachUpgradeAndEconomy.AnyModalOpenStatic) return;

            float spdKmh = bus.CurrentSpeedKmh;
            Vector3 vel = bus.busRigidbody != null ? bus.busRigidbody.linearVelocity : Vector3.zero;
            Vector3 acc = (vel - prevVel) / dt;
            prevVel = vel;
            float fwdAcc = Vector3.Dot(acc, transform.forward);
            float latAcc = Mathf.Abs(Vector3.Dot(acc, transform.right));

            // 1. Collision check via condition drop
            float condDrop = prevCond - bus.ConditionPercent;
            prevCond = bus.ConditionPercent;
            if (condDrop > 0.35f)
            {
                PassengerMood = Mathf.Clamp(PassengerMood - condDrop * 3.5f, 5f, 100f);
                SayConductor("CONDUCTOR: Polepole Captain! Watch the bump — abiria wameshtuka!");
            }

            // 2. Active trip comfort & schedule tracking
            if (TripActive)
            {
                ElapsedTripSeconds += dt;

                // Gentle positive comfort for smooth, pleasant VIP driving
                if (spdKmh >= 20f && spdKmh <= 94f && !bus.DoorOpen)
                {
                    float gain = 0.28f;
                    if (rig != null && rig.IsRadioOn) gain += 0.14f;
                    if (bus.CleanlinessPercent >= 80f) gain += 0.10f;
                    bool isDark = KenyaTimeOfDay.Instance != null && KenyaTimeOfDay.Instance.CurrentPreset != KenyaTimeOfDay.TimePreset.Day;
                    if (isDark && bus.CabinLightsOn) gain += 0.12f;
                    PassengerMood = Mathf.Clamp(PassengerMood + gain * dt, 0f, 100f);
                }

                // Harsh braking / wild cornering
                if (spdKmh > 18f && fwdAcc < -6.4f)
                {
                    PassengerMood = Mathf.Clamp(PassengerMood - 3.6f * dt, 0f, 100f);
                    SayConductor("CONDUCTOR: Easy on the brakes Captain — abiria wanalalamika!");
                }
                if (spdKmh > 24f && latAcc > 4.9f)
                {
                    PassengerMood = Mathf.Clamp(PassengerMood - 3.2f * dt, 0f, 100f);
                    SayConductor("CONDUCTOR: Smooth corners please — luxury VIP coach!");
                }

                // Speeding > 100 km/h
                if (spdKmh > 100f)
                {
                    PassengerMood = Mathf.Clamp(PassengerMood - 2.2f * dt, 0f, 100f);
                    if (Time.unscaledTime - lastSpeedWarnTime > 16f)
                    {
                        lastSpeedWarnTime = Time.unscaledTime;
                        SayConductor("CONDUCTOR: Speed governor warning (>100 km/h) — ease off!", force: true);
                    }
                }

                // Door left open while moving
                if (bus.DoorOpen && spdKmh > 12f)
                {
                    PassengerMood = Mathf.Clamp(PassengerMood - 4.5f * dt, 0f, 100f);
                    if (Time.unscaledTime - lastDoorWarnTime > 10f)
                    {
                        lastDoorWarnTime = Time.unscaledTime;
                        SayConductor("CONDUCTOR: Mlango uko wazi! Close Passenger Door [O]!", force: true);
                    }
                }

                // Raining with wipers OFF
                bool raining = KenyaWeatherSystem.Instance != null && KenyaWeatherSystem.Instance.IsRaining;
                if (raining && !bus.WipersOn && spdKmh > 10f)
                {
                    PassengerMood = Mathf.Clamp(PassengerMood - 1.8f * dt, 0f, 100f);
                    if (Time.unscaledTime - lastRainWiperWarnTime > 14f)
                    {
                        lastRainWiperWarnTime = Time.unscaledTime;
                        SayConductor("CONDUCTOR: Mvua inanyesha! Turn on Wipers [K]!", force: true);
                    }
                }

                // Approach destination call-out (< 280 m)
                var nav = EnaDashScreensRenderer.ActiveNavigator;
                if (!approachAnnounced && nav != null && nav.Current.remainingMeters > 15f && nav.Current.remainingMeters < 280f && !nav.HasTemporaryGpsTarget)
                {
                    approachAnnounced = true;
                    SayConductor($"CONDUCTOR: Tunaingia {activeDestName}! Prepare to pull into BAY 1!", force: true);
                }
            }

            // 3. Fleet Horn-Salute Bonus (+KES 150) when player blasts [H] near a passing Sister ENA coach!
            if (bus.IsHornHeldNow && Time.unscaledTime - lastSaluteBonusTime > 18f)
            {
                var sister = KenyaSplineTraffic.FindNearestSisterCoach(transform.position, 78f);
                if (sister != null && salutedCoaches.Add(sister))
                {
                    lastSaluteBonusTime = Time.unscaledTime;
                    FleetSalutesEarned++;
                    PassengerMood = Mathf.Clamp(PassengerMood + 2.5f, 0f, 100f);
                    StreetGameLoop.Instance?.AwardBonusKes(150, "FLEET HORN SALUTE");
                    string plate = string.IsNullOrEmpty(sister.sisterPlateNumber) ? "SISTER ENA" : sister.sisterPlateNumber;
                    EnaCoachPassengerManifest.RecordBankTransaction("SALUTE", $"Greeted {plate}", 150);
                    rig?.ShowHudToast($"+KES 150 FLEET SALUTE! ({plate})  •  PAX MOOD +2%", 2.8f);
                    if (salutedCoaches.Count > 24) salutedCoaches.Clear();
                }
            }
        }

        private void SayConductor(string msg, bool force = false)
        {
            if (!force && Time.unscaledTime - lastCalloutTime < 14f) return;
            lastCalloutTime = Time.unscaledTime;
            rig?.ShowHudToast(msg, 3.4f);
        }
    }
}
