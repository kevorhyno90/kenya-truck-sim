using KenyaStreetSim.RealWorld;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Phase 3 Nairobi Metro Career Economy, District Terminal Boarding & Corridor Compliance Manager:
    /// - Persistent KSh Wallet, 0–44 Passenger Boarding/Alighting across all 6 District Terminals & Hubs,
    ///   dynamic multi-sector route contracts with GPS distance readout & radar target ring.
    /// - Automatic Nairobi Expressway MTC / M-Pesa toll deduction & 110 km/h speed camera enforcement.
    /// - CBD PSV Priority Corridor (+15% fare bonus) & Karura Forest Heavy-Coach Eco-Trail Speed Advisory.
    /// </summary>
    public sealed class NairobiHubEconomyManager : MonoBehaviour
    {
        public static NairobiHubEconomyManager Instance { get; private set; }

        private const string PrefWalletKey = "NairobiHub_WalletKsh_v1";
        private const string PrefTripsKey = "NairobiHub_TripsDone_v1";

        public const int MaxPassengers = 44;

        public int WalletKsh { get; private set; } = 5000;
        public int PassengersOnboard { get; private set; } = 24;
        public int CompletedTrips { get; private set; }
        public int TargetTerminalIndex { get; private set; } = 3; // Starts targeting Westlands Hub (or cycles cleanly!)
        public NairobiTerminalDef TargetTerminal =>
            (layout != null && layout.terminals.Count > 0)
                ? layout.terminals[Mathf.Clamp(TargetTerminalIndex, 0, layout.terminals.Count - 1)]
                : null;

        public NairobiTerminalDef CurrentDockedTerminal { get; private set; }
        public NairobiCorridorType ActiveCorridor { get; private set; } = NairobiCorridorType.SharedArterial;
        public string TerminalPrompt { get; private set; } = "";
        public float DistanceToTargetMeters { get; private set; }
        public bool UsedCbdPsvLaneOnTrip { get; private set; }
        public bool IsBoardingActive { get; private set; }

        private NairobiHubLayoutData layout;
        private float boardStepTimer;
        private float lastSpeedFineTime = -30f;
        private float lastKaruraFineTime = -30f;
        private float lastCorridorToastTime = -30f;
        private NairobiCorridorType prevCorridor = NairobiCorridorType.SharedArterial;
        private bool contractPaidAtCurrentDock;
        private int targetBoardCount = 32;
        private float lastMealBonusTime = -60f;
        private float lastRefuelTime = -10f;

        private void Awake()
        {
            Instance = this;
            WalletKsh = PlayerPrefs.GetInt(PrefWalletKey, 5000);
            CompletedTrips = PlayerPrefs.GetInt(PrefTripsKey, 0);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            layout = NairobiHubLayoutData.GetOrBuild();
            if (layout.terminals.Count > 0)
            {
                // Start with iconic CBD -> Westlands Hub (via Nairobi Expressway or Uhuru Hwy!)
                TargetTerminalIndex = Mathf.Min(3, layout.terminals.Count - 1);
            }
        }

        private void Update()
        {
            if (layout == null || layout.terminals.Count == 0) return;

            if (WasNextRouteKeyPressed())
            {
                CycleNextTargetTerminal();
            }

            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (veh == null) return;

            Vector3 pos = veh.transform.position;
            float dt = Time.deltaTime;

            // 1) Update GPS Distance to Target Terminal
            var tgt = TargetTerminal;
            if (tgt != null)
            {
                DistanceToTargetMeters = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(tgt.position.x, tgt.position.z));
            }

            // 2) Live Shared vs. Restricted Corridor Classification & Compliance Checks!
            var ctx = layout.QueryLocationContext(pos);
            ActiveCorridor = layout.GetCorridorTypeAt(pos, ctx.roadName, ctx.onElevatedTier);
            if (ActiveCorridor == NairobiCorridorType.CbdPsvPriority)
            {
                UsedCbdPsvLaneOnTrip = true;
            }
            if (ActiveCorridor != prevCorridor && Time.time - lastCorridorToastTime > 6f)
            {
                prevCorridor = ActiveCorridor;
                lastCorridorToastTime = Time.time;
                if (ActiveCorridor == NairobiCorridorType.CbdPsvPriority)
                    KenyaRealWorldDriveController.ShowGlobalToast("CBD PSV PRIORITY LANE • +15% ROUTE BONUS ACTIVE!");
                else if (ActiveCorridor == NairobiCorridorType.RestrictedKaruraTrail)
                    KenyaRealWorldDriveController.ShowGlobalToast("RESTRICTED FOREST CORRIDOR: KARURA MURRAM TRAIL — KEEP UNDER 45 KM/H!");
            }

            // Expressway Speed Camera Enforcement (110 km/h limit -> fine above 118 km/h)
            if (ActiveCorridor == NairobiCorridorType.RestrictedExpresswayToll &&
                veh.SpeedKmh > 118f && Time.time - lastSpeedFineTime > 22f)
            {
                lastSpeedFineTime = Time.time;
                ApplyFine(500, $"EXPRESSWAY SPEED CAMERA ({veh.SpeedKmh:0} KM/H IN 110 ZONE) — -KSh 500 FINE!");
            }

            // Karura Forest Eco-Trail Heavy Coach Speed Enforcement (> 56 km/h on delicate forest murram)
            if (ActiveCorridor == NairobiCorridorType.RestrictedKaruraTrail &&
                veh.SpeedKmh > 56f && Time.time - lastKaruraFineTime > 18f)
            {
                lastKaruraFineTime = Time.time;
                ApplyFine(300, $"KFS KARURA ECO-TRAIL SPEED VIOLATION ({veh.SpeedKmh:0} KM/H) — -KSh 300 FINE!");
            }

            // 3) Check Proximity to All 6 Nairobi District Terminals & Hubs!
            NairobiTerminalDef nearTerm = null;
            float bestDist = 25f;
            for (int i = 0; i < layout.terminals.Count; i++)
            {
                var tm = layout.terminals[i];
                float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(tm.position.x, tm.position.z));
                if (d < bestDist && Mathf.Abs(pos.y - tm.position.y) < 3.5f)
                {
                    bestDist = d;
                    nearTerm = tm;
                }
            }

            if (nearTerm != CurrentDockedTerminal)
            {
                CurrentDockedTerminal = nearTerm;
                contractPaidAtCurrentDock = false;
                IsBoardingActive = false;
                boardStepTimer = 0f;
            }

            if (CurrentDockedTerminal != null)
            {
                HandleDockedTerminalLogic(veh, CurrentDockedTerminal, dt);
            }
            else
            {
                IsBoardingActive = false;
                // Check proximity to the 5 Kenyan Petrol Stations & 4 Kenyan Hotels / Eateries!
                HandleServicePoiProximity(veh, pos);
            }
        }

        private void HandleServicePoiProximity(KenyaStreetVehicle veh, Vector3 pos)
        {
            NairobiServicePoiDef nearPoi = null;
            float bestD = 27f;
            for (int i = 0; i < layout.servicePois.Count; i++)
            {
                var p = layout.servicePois[i];
                float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(p.position.x, p.position.z));
                if (d < bestD && Mathf.Abs(pos.y - p.position.y) < 3.5f)
                {
                    bestD = d;
                    nearPoi = p;
                }
            }

            if (nearPoi == null)
            {
                TerminalPrompt = "";
                return;
            }

            bool stopped = veh.SpeedKmh < 8.5f;
            if (nearPoi.kind == NairobiServicePoiKind.PetrolStation)
            {
                if (!stopped)
                {
                    TerminalPrompt = $"ENTERING {nearPoi.displayName} — STOP AT FUEL BAY & PRESS [F] TO REFUEL DIESEL (KSh 450)";
                    return;
                }
                if (veh.fuelNormalized >= 0.98f)
                {
                    TerminalPrompt = $"AT {nearPoi.displayName} — DIESEL TANK IS FULL (100%) • SAFE JOURNEY!";
                    return;
                }
                TerminalPrompt = $"AT {nearPoi.displayName} ({veh.FuelPercent:0}% FUEL) — PRESS [F] TO TOP UP DIESEL TO 100% (KSh 450)";
                if (WasRefuelKeyPressed() && Time.time - lastRefuelTime > 2f)
                {
                    lastRefuelTime = Time.time;
                    veh.fuelNormalized = 1.0f;
                    WalletKsh = Mathf.Max(0, WalletKsh - 450);
                    SaveEconomy();
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    KenyaRealWorldDriveController.ShowGlobalToast(
                        $"DIESEL TANK FULL (100%) AT {nearPoi.displayName} — -KSh 450 • WALLET: KSh {WalletKsh:N0}");
                }
            }
            else
            {
                var dw = veh.GetComponent<KenyaVehicleDoorAndWipers>();
                bool doorOpen = dw != null && dw.DoorOpen;
                if (!stopped)
                {
                    TerminalPrompt = $"ENTERING {nearPoi.displayName} — STOP & OPEN DOOR [O] FOR NYAMA CHOMA / CHAI REST STOP (+KSh 450)";
                }
                else if (!doorOpen)
                {
                    TerminalPrompt = $"AT {nearPoi.displayName} — PRESS DOOR [O] FOR PASSENGER REFRESHMENT BONUS (+KSh 450)!";
                }
                else if (Time.time - lastMealBonusTime > 45f)
                {
                    lastMealBonusTime = Time.time;
                    WalletKsh += 450;
                    SaveEconomy();
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    KenyaRealWorldDriveController.ShowGlobalToast(
                        $"CHAI & NYAMA CHOMA STOP AT {nearPoi.displayName}! +KSh 450 PASSENGER BONUS • WALLET: KSh {WalletKsh:N0}");
                    TerminalPrompt = $"PASSENGERS REFRESHED AT {nearPoi.displayName}! CLOSE DOOR [O] TO CONTINUE!";
                }
                else
                {
                    TerminalPrompt = $"PASSENGERS REFRESHED AT {nearPoi.displayName}! CLOSE DOOR [O] TO DEPART!";
                }
            }
        }

        private void HandleDockedTerminalLogic(KenyaStreetVehicle veh, NairobiTerminalDef term, float dt)
        {
            var dw = veh.GetComponent<KenyaVehicleDoorAndWipers>();
            bool doorOpen = dw != null && dw.DoorOpen;
            bool stopped = veh.SpeedKmh < 8.5f;
            bool isTarget = (TargetTerminal != null && term.id == TargetTerminal.id);

            if (!stopped)
            {
                TerminalPrompt = $"ENTERING {term.displayName} — PULL INTO BAY 1 & STOP TO OPEN DOOR [O]";
                IsBoardingActive = false;
                return;
            }

            if (!doorOpen)
            {
                TerminalPrompt = isTarget
                    ? $"ARRIVED AT {term.displayName}! PRESS DOOR [O] TO ALIGHT {PassengersOnboard} PAX & COLLECT KSh {EstimateContractPayout(term):N0}!"
                    : $"AT {term.displayName} — PRESS DOOR [O] TO BOARD COMMUTERS (NEXT CONTRACT: {TargetTerminal?.shortLabel})";
                IsBoardingActive = false;
                return;
            }

            // DOOR IS OPEN & BUS IS STOPPED INSIDE BAY 1 -> LIVE PASSENGER BOARDING / ALIGHTING!
            IsBoardingActive = true;
            boardStepTimer += dt;
            if (boardStepTimer < 0.16f) return;
            boardStepTimer = 0f;

            if (isTarget && !contractPaidAtCurrentDock)
            {
                // Phase A: Alight arriving passengers down to 0, then settle full KSh route fare & dispatch next contract!
                if (PassengersOnboard > 0)
                {
                    PassengersOnboard = Mathf.Max(0, PassengersOnboard - 2);
                    TerminalPrompt = $"ALIGHTING PASSENGERS AT {term.shortLabel}... ({PassengersOnboard}/{MaxPassengers} ONBOARD)";
                    return;
                }

                // Settle KSh Route Fare!
                int payout = EstimateContractPayout(term);
                WalletKsh += payout;
                CompletedTrips++;
                SaveEconomy();
                NairobiSaccoCareerManager.Instance?.RecordCompletedRoute(payout);
                contractPaidAtCurrentDock = true;
                targetBoardCount = Mathf.Clamp(22 + (CompletedTrips * 5 + term.shortLabel.Length * 3) % 20, 20, MaxPassengers);

                string bonusTxt = UsedCbdPsvLaneOnTrip ? " (+15% CBD PSV BONUS!)" : "";
                UsedCbdPsvLaneOnTrip = false;

                // Advance to next multi-sector destination hub!
                TargetTerminalIndex = (TargetTerminalIndex + 1) % layout.terminals.Count;
                if (layout.terminals[TargetTerminalIndex].id == term.id)
                    TargetTerminalIndex = (TargetTerminalIndex + 1) % layout.terminals.Count;

                KenyaStreetAudio.Instance?.PlayUiClick();
                KenyaRealWorldDriveController.ShowGlobalToast(
                    $"ROUTE COMPLETE AT {term.shortLabel}! +KSh {payout:N0}{bonusTxt} • WALLET: KSh {WalletKsh:N0} • BOARDING FOR {TargetTerminal.shortLabel}!");
                TerminalPrompt = $"BOARDING NEW PASSENGERS FOR {TargetTerminal.shortLabel}... ({PassengersOnboard}/{targetBoardCount})";
                return;
            }

            // Phase B: Board outbound commuters at this hub!
            int cap = contractPaidAtCurrentDock ? targetBoardCount : Mathf.Min(MaxPassengers, PassengersOnboard + 6);
            if (PassengersOnboard < cap)
            {
                PassengersOnboard = Mathf.Min(cap, PassengersOnboard + 2);
                if (!contractPaidAtCurrentDock)
                {
                    WalletKsh += 160; // Quick local commuter fare!
                    SaveEconomy();
                }
                TerminalPrompt = $"BOARDING COMMUTERS AT {term.shortLabel}... ({PassengersOnboard}/{MaxPassengers} PAX)";
            }
            else
            {
                TerminalPrompt = $"ALL {PassengersOnboard} PASSENGERS BOARDED! CLOSE DOOR [O] & DEPART FOR {TargetTerminal?.shortLabel}!";
            }
        }

        public int EstimateContractPayout(NairobiTerminalDef term)
        {
            if (term == null) return 1500;
            int paxBonus = Mathf.Max(10, PassengersOnboard) * 28;
            int total = term.baseFareKsh + paxBonus;
            if (UsedCbdPsvLaneOnTrip) total = Mathf.RoundToInt(total * 1.15f);
            if (NairobiSaccoCareerManager.Instance != null)
                total = Mathf.RoundToInt(total * NairobiSaccoCareerManager.Instance.ContractPayoutMultiplier);
            return total;
        }

        public void AwardBonus(int ksh, string msg)
        {
            if (ksh <= 0) return;
            WalletKsh += ksh;
            SaveEconomy();
            KenyaStreetAudio.Instance?.PlayUiClick();
            KenyaRealWorldDriveController.ShowGlobalToast($"{msg} • WALLET: KSh {WalletKsh:N0}");
        }

        public void SpendFunds(int ksh, string msg)
        {
            WalletKsh = Mathf.Max(0, WalletKsh - ksh);
            SaveEconomy();
            KenyaStreetAudio.Instance?.PlayUiClick();
            KenyaRealWorldDriveController.ShowGlobalToast($"{msg} • WALLET: KSh {WalletKsh:N0}");
        }

        public void ChargeExpresswayToll(string plazaName, int tollKsh)
        {
            WalletKsh = Mathf.Max(0, WalletKsh - tollKsh);
            SaveEconomy();
            KenyaRealWorldDriveController.ShowGlobalToast(
                $"MTC / M-PESA TOLL: -KSh {tollKsh} ({plazaName}) • BARRIER OPEN • WALLET: KSh {WalletKsh:N0}");
        }

        public void ApplyFine(int fineKsh, string reasonMsg)
        {
            WalletKsh = Mathf.Max(0, WalletKsh - fineKsh);
            SaveEconomy();
            KenyaRealWorldDriveController.ShowGlobalToast($"{reasonMsg} • WALLET: KSh {WalletKsh:N0}");
        }

        public void SetTargetTerminal(int index)
        {
            if (layout == null || index < 0 || index >= layout.terminals.Count) return;
            TargetTerminalIndex = index;
            KenyaStreetAudio.Instance?.PlayUiClick();
            KenyaRealWorldDriveController.ShowGlobalToast(
                $"GPS ROUTE SET: {TargetTerminal.displayName} • EST. FARE KSh {EstimateContractPayout(TargetTerminal):N0}");
        }

        public void JumpToServicePoi(int index)
        {
            if (layout == null || index < 0 || index >= layout.servicePois.Count) return;
            var poi = layout.servicePois[index];
            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (veh == null) return;
            // Park cleanly on the open paved forecourt in front of the Petrol Station / Eatery canopy!
            float yawRad = poi.yawDeg * Mathf.Deg2Rad;
            Vector3 bayOff = new Vector3(-Mathf.Sin(yawRad) * 9.5f, 0.50f, -Mathf.Cos(yawRad) * 9.5f);
            veh.ResetToPose(poi.position + bayOff, Quaternion.Euler(0f, poi.yawDeg + 90f, 0f));
            KenyaRealWorldDriveController.ActiveCameraStatic?.SnapToTarget();
            KenyaRealWorldDriveController.ShowGlobalToast($"AT {poi.displayName} — {(poi.kind == NairobiServicePoiKind.PetrolStation ? "PRESS [F] TO REFUEL" : "PRESS [O] FOR MEAL STOP")}");
        }

        public void CycleNextTargetTerminal()
        {
            if (layout == null || layout.terminals.Count == 0) return;
            TargetTerminalIndex = (TargetTerminalIndex + 1) % layout.terminals.Count;
            KenyaStreetAudio.Instance?.PlayUiClick();
            KenyaRealWorldDriveController.ShowGlobalToast(
                $"NEW ROUTE TARGET [N]: {TargetTerminal.displayName} • EST. FARE KSh {EstimateContractPayout(TargetTerminal):N0}");
        }

        public void JumpToTerminal(int index)
        {
            if (layout == null || index < 0 || index >= layout.terminals.Count) return;
            var tm = layout.terminals[index];
            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            if (veh == null) return;

            // Place coach cleanly centered inside Bay 1 of the chosen terminal!
            float yawRad = tm.yawDeg * Mathf.Deg2Rad;
            Vector3 bayOffset = new Vector3(-Mathf.Sin(yawRad) * 1.8f, 0.50f, -Mathf.Cos(yawRad) * 1.8f);
            veh.ResetToPose(tm.position + bayOffset, Quaternion.Euler(0f, tm.yawDeg + 90f, 0f));
            KenyaRealWorldDriveController.ActiveCameraStatic?.SnapToTarget();
            KenyaRealWorldDriveController.ShowGlobalToast($"DOCKED AT {tm.displayName} — PRESS DOOR [O] TO BOARD/ALIGHT!");
        }

        public static (string badge, string hexColor) GetCorridorBadge(NairobiCorridorType c) => c switch
        {
            NairobiCorridorType.RestrictedExpresswayToll => ("RESTRICTED TOLL • 110 KM/H", "#FFD447"),
            NairobiCorridorType.CbdPsvPriority           => ("CBD PSV PRIORITY • +15% BONUS", "#3CFF8F"),
            NairobiCorridorType.ParkWildlifeZone         => ("PARK WILDLIFE ZONE • 50 KM/H", "#FFA84C"),
            NairobiCorridorType.RestrictedKaruraTrail    => ("RESTRICTED FOREST TRAIL • 35 KM/H", "#FF7F3F"),
            _                                            => ("SHARED ARTERIAL • 80 KM/H", "#4CE8FF")
        };

        private void SaveEconomy()
        {
            PlayerPrefs.SetInt(PrefWalletKey, WalletKsh);
            PlayerPrefs.SetInt(PrefTripsKey, CompletedTrips);
        }

        private static bool WasNextRouteKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.nKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.N);
#endif
        }

        private static bool WasRefuelKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.fKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F);
#endif
        }
    }
}
