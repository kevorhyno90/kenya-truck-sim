using System.Collections;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Modern BUSSID-Style Kenyan Bus Station Pickup & Drop-Off Zone:
    /// - Passengers strictly WAIT until the player stops AND opens the Door ([O] / side button)!
    /// - Phase 1 (Alighting): Onboard passengers step DOWN out of the open bus door onto the platform first!
    /// - Phase 2 (Boarding & Luggage Loading): Waiting commuters walk IN filling seats strictly up to 44/44
    ///   while the Station Luggage Helper visibly carries 3D suitcases from the trolley into the open luggage bay!
    /// - Phase 3 (Ready to Depart): Prompts player to CLOSE DOOR ([O]) — once closed, camera returns to driving
    ///   and the next route stop activates!
    /// </summary>
    public class BusStageZone : MonoBehaviour
    {
        [Header("Stage Config")]
        public int stageIndex;
        public string stageName = "CBD Stage";
        public int rewardKes = 1200;
        public int passengerCount = 8;
        public float requiredHoldSeconds = 4.6f;

        [Header("Visuals & Station Crew")]
        public Transform beaconVisual;
        public Renderer floorPadRenderer;
        [Tooltip("BUSSID-style Assigned Bay Corner Brackets & Guide Posts that glow AMBER when approaching and EMERALD GREEN when parked straight inside your slot!")]
        public Renderer[] bayGuideRenderers;
        public Vector3 assignedBayLocalCenter = new Vector3(4.5f, 0f, 0f);
        public bool IsAlignedInAssignedBay { get; private set; }
        public ParticleSystem confettiParticles;
        public KenyaPedestrianAI[] waitingCommuters;
        [Tooltip("Exact off-road Bus Station Departure Bay spawn point & forward direction so coaches start INSIDE the station!")]
        public Transform departureSpawnAnchor;
        [Tooltip("Station Luggage Helper who carries suitcases & parcels into the open bus luggage bay & raises hand when done!")]
        public Transform luggageHelper;
        public Transform luggageProp;
        public Transform parcelProp;

        public bool IsCompleted { get; private set; }
        public bool IsCurrentActive { get; private set; }
        public float BoardingProgress { get; private set; }
        public bool PlayerInside { get; private set; }
        public bool WaitingForDoorOpen { get; private set; }
        public bool ReadyForDoorClose { get; private set; }
        public bool LoaderRaisedHand { get; private set; }

        private Vector3 beaconBaseLocalPos;
        private Vector3 beaconBaseScale;
        private Vector3 helperHomeLocal;
        private Quaternion helperHomeRot;
        private Vector3 luggageHomeLocal;
        private Vector3 parcelHomeLocal;
        private bool savedHelperPose;
        private bool boardingStarted;
        private bool alightingTriggered;
        private bool luggageLoaded;
        private bool parcelLoaded;
        private bool handRaiseAnnounced;
        private float doorPromptCooldown;
        private float helperAnimT;
        private KenyaPedestrianAI helperPedAi;
        private int plannedAlightCount;
        private int plannedBoardCount;
        private int alreadyAlighted;
        private float alightSpawnTimer;

        private MaterialPropertyBlock padMpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            padMpb = new MaterialPropertyBlock();
            if (beaconVisual != null)
            {
                beaconBaseLocalPos = beaconVisual.localPosition;
                beaconBaseScale = beaconVisual.localScale;
            }
            SaveHelperPose();
        }

        private void SaveHelperPose()
        {
            if (savedHelperPose) return;
            if (luggageHelper != null)
            {
                helperHomeLocal = luggageHelper.localPosition;
                helperHomeRot = luggageHelper.localRotation;
                helperPedAi = luggageHelper.GetComponent<KenyaPedestrianAI>();
            }
            if (luggageProp != null)
            {
                luggageHomeLocal = luggageProp.localPosition;
            }
            if (parcelProp == null && luggageHelper != null)
            {
                // Auto-create a visible taped brown Kenyan Courier Parcel beside the loader if not pre-wired!
                parcelProp = CreateRuntimeKenyaParcel(transform, helperHomeLocal + new Vector3(-0.35f, 0.22f, -0.85f));
            }
            if (parcelProp != null)
            {
                parcelHomeLocal = parcelProp.localPosition;
            }
            savedHelperPose = true;
        }

        private static Transform CreateRuntimeKenyaParcel(Transform parent, Vector3 localPos)
        {
            var root = new GameObject("StationKenyaParcel").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var mBox = new Material(lit);
            mBox.SetColor("_BaseColor", new Color(0.74f, 0.54f, 0.30f));
            mBox.SetFloat("_Smoothness", 0.14f);
            var mTape = new Material(lit);
            mTape.SetColor("_BaseColor", new Color(0.95f, 0.85f, 0.45f));
            mTape.SetFloat("_Smoothness", 0.35f);
            var mLabel = new Material(lit);
            mLabel.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.96f));

            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.transform.SetParent(root, false);
            c.transform.localScale = new Vector3(0.54f, 0.40f, 0.46f);
            Destroy(c.GetComponent<Collider>());
            c.GetComponent<Renderer>().sharedMaterial = mBox;

            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.transform.SetParent(root, false);
            t.transform.localPosition = new Vector3(0f, 0.205f, 0f);
            t.transform.localScale = new Vector3(0.55f, 0.018f, 0.11f);
            Destroy(t.GetComponent<Collider>());
            t.GetComponent<Renderer>().sharedMaterial = mTape;

            var lbl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lbl.transform.SetParent(root, false);
            lbl.transform.localPosition = new Vector3(0.275f, 0.04f, 0f);
            lbl.transform.localScale = new Vector3(0.012f, 0.14f, 0.20f);
            Destroy(lbl.GetComponent<Collider>());
            lbl.GetComponent<Renderer>().sharedMaterial = mLabel;
            return root;
        }

        public void SetStageState(bool active, bool completed)
        {
            IsCurrentActive = active;
            IsCompleted = completed;
            if (!active)
            {
                BoardingProgress = 0f;
                PlayerInside = false;
                WaitingForDoorOpen = false;
                ReadyForDoorClose = false;
                boardingStarted = false;
                alightingTriggered = false;
            }
            UpdateVisualTint();
        }

        public void ResetStage(bool active)
        {
            SaveHelperPose();
            IsCompleted = false;
            IsCurrentActive = active;
            BoardingProgress = 0f;
            PlayerInside = false;
            WaitingForDoorOpen = false;
            ReadyForDoorClose = false;
            boardingStarted = false;
            alightingTriggered = false;
            luggageLoaded = false;
            parcelLoaded = false;
            handRaiseAnnounced = false;
            LoaderRaisedHand = false;
            helperAnimT = 0f;
            alreadyAlighted = 0;

            if (beaconVisual != null) beaconVisual.localScale = beaconBaseScale;
            if (luggageHelper != null)
            {
                luggageHelper.localPosition = helperHomeLocal;
                luggageHelper.localRotation = helperHomeRot;
                helperPedAi?.SetLoaderState(false, false, false, false);
            }
            if (luggageProp != null)
            {
                luggageProp.gameObject.SetActive(true);
                luggageProp.localPosition = luggageHomeLocal;
            }
            if (parcelProp != null)
            {
                parcelProp.gameObject.SetActive(true);
                parcelProp.localPosition = parcelHomeLocal;
            }
            if (waitingCommuters != null)
            {
                for (int i = 0; i < waitingCommuters.Length; i++)
                {
                    if (waitingCommuters[i] != null) waitingCommuters[i].ResetCommuter();
                }
            }
            UpdateVisualTint();
        }

        private void Update()
        {
            if (beaconVisual != null)
            {
                beaconVisual.gameObject.SetActive(IsCurrentActive && !IsCompleted);
                if (IsCurrentActive && !IsCompleted)
                {
                    float bob = Mathf.Sin(Time.time * 3.2f) * 0.35f;
                    beaconVisual.localPosition = beaconBaseLocalPos + Vector3.up * bob;
                    beaconVisual.Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                }
            }

            if (doorPromptCooldown > 0f) doorPromptCooldown -= Time.deltaTime;
            if (IsCompleted) return;
            if (StreetGameLoop.Instance == null || StreetGameLoop.Instance.State != StreetGameLoop.RunState.Running) return;

            var vehicle = StreetGameLoop.Instance.ActiveVehicle;
            if (vehicle == null) return;

            Vector3 localDelta = transform.InverseTransformPoint(vehicle.transform.position);
            Vector3 bayDelta = localDelta - assignedBayLocalCenter;
            // Broad station apron detection (for hints) + exact BUSSID Assigned Bay 1 alignment check!
            bool inStationApron = Mathf.Abs(bayDelta.x) <= 9.5f && Mathf.Abs(bayDelta.z) <= 16.5f;
            float angleErr = Mathf.Min(
                Vector3.Angle(transform.forward, vehicle.transform.forward),
                Vector3.Angle(-transform.forward, vehicle.transform.forward));
            IsAlignedInAssignedBay = Mathf.Abs(bayDelta.x) <= 2.65f && Mathf.Abs(bayDelta.z) <= 5.4f && angleErr <= 28f;
            PlayerInside = inStationApron;
            UpdateBayGuideColors();

            // Even at a non-current station: if player stops beside it & opens Door [O], let waiting commuters visibly walk in & loader load bags!
            if (!IsCurrentActive)
            {
                if (PlayerInside && vehicle.SpeedKmh <= 6f)
                {
                    var dOpen = vehicle.GetComponent<KenyaVehicleDoorAndWipers>();
                    if (dOpen != null && dOpen.DoorOpen)
                    {
                        if (!alightingTriggered)
                        {
                            alightingTriggered = true;
                            TriggerWaitingCommutersToBoard(dOpen);
                        }
                        AnimateStationLuggageHelper(dOpen, vehicle);
                    }
                }
                return;
            }

            if (!PlayerInside)
            {
                WaitingForDoorOpen = false;
                if (!ReadyForDoorClose)
                {
                    BoardingProgress = Mathf.MoveTowards(BoardingProgress, 0f, Time.deltaTime * 0.6f);
                }
                return;
            }

            // BUSSID Assigned Bay Enforcement: if inside the busy terminal yard but NOT yet parked in your specific assigned Bay 1 slot, guide driver straight into the glowing bay!
            if (!IsAlignedInAssignedBay && !boardingStarted && !ReadyForDoorClose)
            {
                WaitingForDoorOpen = false;
                if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 3.2f;
                    StreetGameLoop.Instance.hud?.ShowToast($"AT {stageName.ToUpperInvariant()} — PULL STRAIGHT INTO YOUR ASSIGNED BAY 1 PARKING SLOT!");
                }
                return;
            }

            var doorSys = vehicle.GetComponent<KenyaVehicleDoorAndWipers>();
            var cabin = vehicle.GetComponent<KenyaBusPassengerCabin>();
            bool doorOpen = doorSys != null && doorSys.DoorOpen;

            // PHASE 3: Boarding & Luggage/Parcel loading finished -> Loader holds hand raised high until player CLOSES DOOR [O]!
            if (ReadyForDoorClose)
            {
                AnimateStationLuggageHelper(doorSys, vehicle);
                if (!doorOpen)
                {
                    ReadyForDoorClose = false;
                    helperPedAi?.SetLoaderState(false, false, false, false);
                    CompleteBoarding();
                }
                else if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 4.0f;
                    int cur = cabin != null ? cabin.CurrentOnboardCount : 44;
                    int cap = cabin != null ? cabin.MaxSeatCapacity : 44;
                    StreetGameLoop.Instance.hud?.ShowToast($"LOADER RAISED HAND — BAGS & PARCELS LOADED ({cur}/{cap} PAX)! CLOSE DOOR [O] TO DEPART!");
                }
                return;
            }

            // Stopped inside Bus Station bay -> STRICTLY WAIT until player opens the Door [O]!
            if (vehicle.SpeedKmh > 6f) return;

            if (!doorOpen)
            {
                WaitingForDoorOpen = true;
                if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 4.2f;
                    StreetGameLoop.Instance.hud?.ShowToast($"AT {stageName.ToUpperInvariant()} — PRESS DOOR [O] TO OPEN DOOR & LUGGAGE BAY!");
                }
                return;
            }

            WaitingForDoorOpen = false;

            // Initialize realistic Alight + Board counts from per-passenger destination manifest, strictly filling ONLY empty seats <= MaxSeatCapacity!
            if (!boardingStarted)
            {
                boardingStarted = true;
                var loopRef = StreetGameLoop.Instance;
                int curStep = loopRef != null ? loopRef.CurrentRouteStopStep : 0;
                int totalSteps = loopRef != null ? loopRef.RouteTotalStops : 5;
                bool isFirstStop = loopRef != null && loopRef.CompletedStageCount == 0;
                bool isFinalTerminal = curStep >= totalSteps - 1;

                int curOnboard = cabin != null ? cabin.CurrentOnboardCount : 20;
                int maxCap = cabin != null ? cabin.MaxSeatCapacity : 44;

                if (isFinalTerminal)
                {
                    // Final destination terminal of the chosen journey: ALL passengers alight upright to conclude the trip!
                    plannedAlightCount = curOnboard;
                    plannedBoardCount = 0;
                }
                else if (isFirstStop)
                {
                    // Starting station: fill empty seats cleanly up to full bus!
                    plannedAlightCount = 0;
                    plannedBoardCount = Mathf.Max(0, maxCap - curOnboard);
                }
                else
                {
                    // Intermediate town: exact passengers whose destination is this town get off upright; ONLY empty seats get filled!
                    int manifestAlight = cabin != null ? cabin.CountPassengersAlightingAtStep(curStep, totalSteps) : 6;
                    plannedAlightCount = Mathf.Clamp(manifestAlight, 0, curOnboard);
                    if (plannedAlightCount == 0 && curOnboard > 8)
                        plannedAlightCount = Mathf.Min(6, curOnboard - 4);
                    int seatsAfterAlight = curOnboard - plannedAlightCount;
                    int openSeats = Mathf.Max(0, maxCap - seatsAfterAlight);
                    // Fill empty seats (either all at this station or up to full capacity by the next station!)
                    int stationDemand = Mathf.Max(passengerCount, openSeats);
                    plannedBoardCount = Mathf.Clamp(stationDemand, 0, openSeats);
                }

                alreadyAlighted = 0;
                alightSpawnTimer = 0.25f;
                helperAnimT = 0f;
                luggageLoaded = false;
                parcelLoaded = false;
                handRaiseAnnounced = false;
                LoaderRaisedHand = false;

                string statusMsg = isFinalTerminal
                    ? $"FINAL TERMINAL {stageName.ToUpperInvariant()}: ALL {plannedAlightCount} PASSENGERS ALIGHTING TO COMPLETE JOURNEY!"
                    : (plannedAlightCount > 0
                        ? $"{stageName.ToUpperInvariant()}: {plannedAlightCount} PAX ALIGHTING • FILLING {plannedBoardCount} EMPTY SEATS!"
                        : $"{stageName.ToUpperInvariant()}: FILLING {plannedBoardCount} EMPTY SEATS + LOADING BAGS & PARCELS!");
                loopRef?.hud?.ShowToast(statusMsg);
            }

            // PHASE 1 (0% -> 38%): Passengers visibly step DOWN upright from the open bus stairs onto the platform!
            float totalDur = Mathf.Max(6.4f, requiredHoldSeconds + 1.8f);
            BoardingProgress = Mathf.Clamp01(BoardingProgress + Time.deltaTime / totalDur);

            if (plannedAlightCount > 0 && alreadyAlighted < plannedAlightCount && BoardingProgress < 0.50f)
            {
                alightSpawnTimer -= Time.deltaTime;
                if (alightSpawnTimer <= 0f)
                {
                    alightSpawnTimer = Mathf.Clamp(1.8f / Mathf.Max(4, plannedAlightCount), 0.14f, 0.30f);
                    alreadyAlighted++;
                    if (cabin != null && doorSys != null)
                    {
                        cabin.DecrementOnboardOne();
                        vehicle.PulseBoardingSpring(0.55f);
                        // Spawn a real 3D UPRIGHT walking commuter stepping out of the open door onto the Bus Station platform!
                        Vector3 doorPt = doorSys.GetDoorWorldPoint();
                        Vector3 platformDest = transform.TransformPoint(new Vector3(-2.6f, 0.42f, Random.Range(-7.5f, 7.5f)));
                        cabin.SpawnTemporaryWalkingCommuter(doorPt, platformDest, destroyAtDest: true);
                    }
                }
            }

            // PHASE 2 (12% -> 100%): Waiting station commuters visibly walk straight into the open bus door (ONLY if there are empty seats to fill!)
            if (plannedBoardCount > 0 && BoardingProgress >= (plannedAlightCount > 0 ? 0.26f : 0.08f) && !alightingTriggered)
            {
                alightingTriggered = true;
                TriggerWaitingCommutersToBoard(doorSys);
            }

            // Animate Station Luggage Helper carrying BOTH 3D Suitcases AND Brown Kenyan Parcels into the open bay, then RAISING HIS HAND when done!
            AnimateStationLuggageHelper(doorSys, vehicle);

            if (BoardingProgress >= 1f)
            {
                // Reconcile final exact passenger count & update per-passenger drop-off manifest strictly <= MaxSeatCapacity!
                if (cabin != null)
                {
                    var loopRef = StreetGameLoop.Instance;
                    int curStep = loopRef != null ? loopRef.CurrentRouteStopStep : 0;
                    int totalSteps = loopRef != null ? loopRef.RouteTotalStops : 5;
                    bool isFinalTerminal = curStep >= totalSteps - 1;

                    if (isFinalTerminal)
                    {
                        cabin.SetOnboardCount(0);
                        cabin.ConsumeAlightingTicketsForStep(curStep, totalSteps);
                    }
                    else
                    {
                        int remainingAlight = Mathf.Max(0, plannedAlightCount - alreadyAlighted);
                        int postAlight = Mathf.Max(0, cabin.CurrentOnboardCount - remainingAlight);
                        cabin.ConsumeAlightingTicketsForStep(curStep, totalSteps);
                        int finalCount = Mathf.Clamp(postAlight + plannedBoardCount, 0, cabin.MaxSeatCapacity);
                        int actuallyAdded = Mathf.Max(0, finalCount - postAlight);
                        cabin.SetOnboardCount(finalCount);
                        cabin.AddBoardedPassengerTickets(actuallyAdded, curStep, totalSteps);
                    }
                }
                ReadyForDoorClose = true;
                doorPromptCooldown = 0f;
                KenyaStreetAudio.Instance?.PlayPickupBlip();
            }
        }

        private void TriggerWaitingCommutersToBoard(KenyaVehicleDoorAndWipers doorSys)
        {
            if (waitingCommuters == null || doorSys == null) return;
            Vector3 doorWorld = doorSys.GetDoorWorldPoint();
            for (int i = 0; i < waitingCommuters.Length; i++)
            {
                if (waitingCommuters[i] != null && waitingCommuters[i].gameObject.activeSelf)
                {
                    waitingCommuters[i].BeginBoardingToDoor(doorWorld);
                }
            }
        }

        private void AnimateStationLuggageHelper(KenyaVehicleDoorAndWipers doorSys, KenyaStreetVehicle vehicle)
        {
            if (luggageHelper == null || doorSys == null) return;
            if (helperPedAi == null) helperPedAi = luggageHelper.GetComponent<KenyaPedestrianAI>();

            // 4 clear visual stages across ~5.8s:
            //   0.00 -> 0.28: Walk from platform TO open luggage bay carrying SUITCASE
            //   0.28 -> 0.44: Load suitcase inside bay -> walk back to parcel stack
            //   0.44 -> 0.72: Walk from platform TO open luggage bay carrying BROWN KENYAN PARCEL
            //   0.72 -> 0.86: Load parcel inside bay -> step back clear of bay door
            //   0.86 -> 1.00+: Turn toward bus captain/mirror & RAISE RIGHT HAND HIGH ("ALL CLEAR / DONE LOADING!")
            helperAnimT = Mathf.Clamp01(helperAnimT + Time.deltaTime * 0.19f);

            Vector3 bayWorld = doorSys.GetLuggageBayWorldPoint();
            Vector3 bayLocal = transform.InverseTransformPoint(bayWorld);
            bayLocal.y = helperHomeLocal.y;
            Vector3 bayStopLocal = bayLocal + (helperHomeLocal - bayLocal).normalized * 0.92f;
            bayStopLocal.y = helperHomeLocal.y;
            Vector3 parcelPickLocal = parcelProp != null
                ? new Vector3(parcelHomeLocal.x + 0.35f, helperHomeLocal.y, parcelHomeLocal.z)
                : helperHomeLocal;

            if (helperAnimT < 0.28f)
            {
                float f = helperAnimT / 0.28f;
                MoveHelper(helperHomeLocal, bayStopLocal, f, carrying: true);
                if (luggageProp != null)
                    luggageProp.localPosition = luggageHelper.localPosition + luggageHelper.localRotation * new Vector3(0f, 0.82f, 0.52f);
            }
            else if (helperAnimT < 0.44f)
            {
                if (!luggageLoaded)
                {
                    luggageLoaded = true;
                    if (luggageProp != null) luggageProp.gameObject.SetActive(false);
                    doorSys.AddLoadedCargoItem(isParcel: false);
                    doorSys.AddLoadedCargoItem(isParcel: false);
                    vehicle?.PulseBoardingSpring(0.45f);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    StreetGameLoop.Instance?.hud?.ShowToast("LOADER STOWED PASSENGER SUITCASES — FETCHING PARCELS...");
                }
                float f = (helperAnimT - 0.28f) / 0.16f;
                MoveHelper(bayStopLocal, parcelPickLocal, f, carrying: false);
            }
            else if (helperAnimT < 0.72f)
            {
                float f = (helperAnimT - 0.44f) / 0.28f;
                MoveHelper(parcelPickLocal, bayStopLocal, f, carrying: true);
                if (parcelProp != null)
                {
                    parcelProp.gameObject.SetActive(true);
                    parcelProp.localPosition = luggageHelper.localPosition + luggageHelper.localRotation * new Vector3(0f, 0.88f, 0.50f);
                }
            }
            else if (helperAnimT < 0.86f)
            {
                if (!parcelLoaded)
                {
                    parcelLoaded = true;
                    if (parcelProp != null) parcelProp.gameObject.SetActive(false);
                    doorSys.AddLoadedCargoItem(isParcel: true);
                    doorSys.AddLoadedCargoItem(isParcel: true);
                    vehicle?.PulseBoardingSpring(0.50f);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    StreetGameLoop.Instance?.hud?.ShowToast("LOADER STOWED COURIER PARCELS INTO LUGGAGE BAY!");
                }
                float f = (helperAnimT - 0.72f) / 0.14f;
                Vector3 signalSpot = Vector3.Lerp(bayStopLocal, helperHomeLocal, 0.65f);
                MoveHelper(bayStopLocal, signalSpot, f, carrying: false);
            }
            else
            {
                // LOADER DONE: Steps clear beside the bay, faces bus driver/front mirror, and RAISES RIGHT HAND HIGH!
                Vector3 signalSpot = Vector3.Lerp(bayStopLocal, helperHomeLocal, 0.65f);
                luggageHelper.localPosition = signalSpot;
                if (vehicle != null)
                {
                    Vector3 driverFrontWorld = vehicle.transform.position + vehicle.transform.forward * 5.2f;
                    Vector3 driverLocal = transform.InverseTransformPoint(driverFrontWorld);
                    Vector3 lookDir = driverLocal - signalSpot;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.01f)
                        luggageHelper.localRotation = Quaternion.Slerp(luggageHelper.localRotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), Time.deltaTime * 8f);
                }
                helperPedAi?.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: true);
                LoaderRaisedHand = true;
                if (!handRaiseAnnounced)
                {
                    handRaiseAnnounced = true;
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    StreetGameLoop.Instance?.hud?.ShowToast("LOADER RAISED HAND — ALL BAGS & PARCELS LOADED! CLOSE DOOR [O]!");
                }
            }
        }

        private void MoveHelper(Vector3 fromLocal, Vector3 toLocal, float frac, bool carrying)
        {
            Vector3 pos = Vector3.Lerp(fromLocal, toLocal, Mathf.Clamp01(frac));
            luggageHelper.localPosition = pos;
            Vector3 dir = toLocal - fromLocal;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.005f)
                luggageHelper.localRotation = Quaternion.Slerp(luggageHelper.localRotation, Quaternion.LookRotation(dir.normalized, Vector3.up), Time.deltaTime * 10f);
            helperPedAi?.SetLoaderState(active: true, walking: true, carrying: carrying, raiseHandAllClear: false);
        }

        public void CompleteBoarding()
        {
            if (IsCompleted) return;
            IsCompleted = true;
            IsCurrentActive = false;
            BoardingProgress = 1f;
            UpdateVisualTint();

            if (waitingCommuters != null)
            {
                for (int i = 0; i < waitingCommuters.Length; i++)
                    if (waitingCommuters[i] != null) waitingCommuters[i].TriggerBoardCelebration();
            }

            if (confettiParticles != null) confettiParticles.Play();
            if (beaconVisual != null) StartCoroutine(PopScaleRoutine(beaconVisual, beaconBaseScale));

            if (StreetGameLoop.Instance != null) StreetGameLoop.Instance.OnStageCompleted(this);
        }

        private IEnumerator PopScaleRoutine(Transform target, Vector3 baseline)
        {
            yield return Ease.Tween(0.16f, t =>
            {
                if (target != null) target.localScale = baseline * Mathf.Lerp(1f, 1.32f, t);
            });
            yield return Ease.Tween(0.18f, t =>
            {
                if (target != null) target.localScale = baseline * Mathf.Lerp(1.32f, 1f, t);
            });
        }

        private void UpdateBayGuideColors()
        {
            if (bayGuideRenderers == null || bayGuideRenderers.Length == 0 || padMpb == null) return;
            bool showActive = IsCurrentActive && !IsCompleted;
            Color col;
            Color emit;
            if (!showActive)
            {
                col = new Color(0.75f, 0.76f, 0.78f, 1f);
                emit = Color.black;
            }
            else if (IsAlignedInAssignedBay)
            {
                // BUSSID Perfect Alignment Green Glow!
                col = new Color(0.14f, 0.96f, 0.44f, 1f);
                emit = col * 2.4f;
            }
            else
            {
                // BUSSID Approach Target Amber Pulse!
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4.5f);
                col = new Color(1.00f, 0.72f, 0.12f, 1f);
                emit = col * (1.8f * pulse);
            }

            for (int i = 0; i < bayGuideRenderers.Length; i++)
            {
                var r = bayGuideRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(padMpb);
                padMpb.SetColor(BaseColorId, col);
                padMpb.SetColor(EmissionColorId, emit);
                r.SetPropertyBlock(padMpb);
            }
        }

        private void UpdateVisualTint()
        {
            UpdateBayGuideColors();
            if (floorPadRenderer == null || padMpb == null) return;
            // Realistic dark concrete / weathered tarmac bay surface (ZERO cartoonish bright yellow slab!)
            Color padColor = IsCompleted
                ? new Color(0.24f, 0.34f, 0.26f, 1f)
                : (IsCurrentActive ? new Color(0.30f, 0.31f, 0.33f, 1f) : new Color(0.26f, 0.28f, 0.30f, 1f));
            Color emission = IsCurrentActive && !IsCompleted ? new Color(0.06f, 0.05f, 0.01f) : Color.black;

            floorPadRenderer.GetPropertyBlock(padMpb);
            padMpb.SetColor(BaseColorId, padColor);
            padMpb.SetColor(EmissionColorId, emission);
            floorPadRenderer.SetPropertyBlock(padMpb);
        }
    }
}
