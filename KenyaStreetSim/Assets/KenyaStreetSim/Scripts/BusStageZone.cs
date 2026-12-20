using System.Collections;
using System.Collections.Generic;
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
        public EnaStationWasherAI busWasher;
        public EnaStationManagerTag stationManager;
        public Transform regionalParcelPile;

        public KenyaRegionalParcelCatalog.ParcelManifest ActiveManifest { get; private set; }
        public int LastAlightedCount => Mathf.Max(1, plannedAlightCount);

        public void MarkManifestCollectedFromManager(KenyaRegionalParcelCatalog.ParcelManifest man)
        {
            ActiveManifest = man;
            if (man != null)
            {
                man.loadedOnBus = true;
                man.delivered = false;
                KenyaEts2JobBoard.AssignManifestDestination(man, KenyaEts2JobBoard.CurrentDestinationHub);
            }
            parcelLoaded = true;
            if (parcelProp != null) parcelProp.gameObject.SetActive(false);
            if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(false);
        }

        public bool IsParcelLoaded => parcelLoaded;
        public bool IsParcelUnloaded => parcelUnloaded;

        /// <summary>True when the player is at their current uncompleted route stop in Job mode and must finish boarding/loading/unloading before departing.</summary>
        public bool HasPendingMandatoryWork =>
            EnaCoachKenyaMapBridge.IsActiveMapBridge && IsCurrentActive && !IsCompleted && !EnaCoachJourneyDirector.IsFreeRoamMode;

        public string GetPendingExitBlockReason()
        {
            if (ReadyForDoorClose)
                return "GATE LOCKED — CLOSE DOOR [O] & LUGGAGE BAY [Y] TO DEPART!";
            var lr = StreetGameLoop.Instance;
            bool isOrig = lr == null || lr.CurrentRouteStopStep == 0;
            bool isFinal = lr != null && lr.CurrentRouteStopStep >= lr.RouteTotalStops - 1;
            if (isFinal)
                return "GATE LOCKED — UNLOAD PASSENGERS [O] & EPH PARCELS [Y] AT BAY 1 FIRST!";
            if (isOrig)
                return "GATE LOCKED — BOARD PASSENGERS [O] & LOAD EPH PARCELS [Y] AT BAY 1! (OR [F9] JOBS / [ROAM])";
            return "GATE LOCKED — COMPLETE PASSENGER EXCHANGE [O] AT BAY 1 FIRST!";
        }

        public bool IsCompleted { get; private set; }
        public bool IsCurrentActive { get; private set; }
        public float BoardingProgress { get; private set; }
        public bool PlayerInside { get; private set; }
        public bool WaitingForDoorOpen { get; private set; }
        public bool ReadyForDoorClose { get; private set; }
        public bool LoaderRaisedHand { get; private set; }

        /// <summary>True whenever the player's coach is inside ANY station apron (triggers automatic BUSSID side-door boarding cam on [O]!).</summary>
        public static bool AnyPlayerInsideStage => ActiveInsideStage != null;
        public static BusStageZone ActiveInsideStage { get; private set; }

        private static readonly List<BusStageZone> AllStages = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            AllStages.Clear();
            ActiveInsideStage = null;
        }

        /// <summary>Clears cached ActiveInsideStage across all stations (called on teleport / job switch so GPS never reads a stale terminal!).</summary>
        public static void ClearActiveInsideStage()
        {
            ActiveInsideStage = null;
            for (int i = 0; i < AllStages.Count; i++)
            {
                if (AllStages[i] != null)
                {
                    AllStages[i].PlayerInside = false;
                    AllStages[i].IsAlignedInAssignedBay = false;
                }
            }
        }

        private bool apronBoundsCached;
        private float apronHalfX = 21.0f;
        private float apronHalfZ = 45.0f;

        private void EnsureApronBoundsCached()
        {
            if (apronBoundsCached) return;
            apronBoundsCached = true;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name == "GateOUT")
                {
                    Vector3 g = transform.InverseTransformPoint(t.position);
                    apronHalfX = Mathf.Max(10.0f, Mathf.Abs(g.x));
                    apronHalfZ = Mathf.Max(18.0f, Mathf.Abs(g.z) + 12.0f);
                    return;
                }
            }
        }

        public bool IsWorldPointInsideApron(Vector2 worldXZ)
        {
            EnsureApronBoundsCached();
            Vector3 loc = transform.InverseTransformPoint(new Vector3(worldXZ.x, transform.position.y, worldXZ.y));
            // Strictly bounded by the physical GateOUT arch line (+apronHalfX) so passing highway traffic/player outside the fence is never treated as inside!
            return loc.x >= -(apronHalfX + 4.0f) && loc.x <= (apronHalfX - 0.5f) && Mathf.Abs(loc.z) <= apronHalfZ;
        }

        public static BusStageZone FindNearestStage(Vector2 worldXZ, float maxRadius, bool requireInsideApron = false)
        {
            BusStageZone best = null;
            float bestSq = maxRadius * maxRadius;
            for (int i = 0; i < AllStages.Count; i++)
            {
                var st = AllStages[i];
                if (st == null) continue;
                Vector3 p = st.transform.position;
                float dx = worldXZ.x - p.x;
                float dz = worldXZ.y - p.z;
                float d2 = dx * dx + dz * dz;
                if (d2 <= bestSq && (!requireInsideApron || st.IsWorldPointInsideApron(worldXZ)))
                {
                    bestSq = d2;
                    best = st;
                }
            }
            return best;
        }

        /// <summary>Zero-allocation XZ check used by highway Lane-Keep Assist so steering yields smoothly near every station.</summary>
        public static bool IsNearAnyStation(Vector3 worldPos, float radius)
        {
            float rSq = radius * radius;
            for (int i = 0; i < AllStages.Count; i++)
            {
                var st = AllStages[i];
                if (st == null) continue;
                Vector3 p = st.transform.position;
                float dx = worldPos.x - p.x;
                float dz = worldPos.z - p.z;
                if (dx * dx + dz * dz <= rSq) return true;
            }
            return false;
        }

        private void OnEnable()
        {
            if (!AllStages.Contains(this)) AllStages.Add(this);
        }

        private void OnDisable()
        {
            AllStages.Remove(this);
            PlayerInside = false;
            IsAlignedInAssignedBay = false;
            if (ActiveInsideStage == this) ActiveInsideStage = null;
        }

        private void OnDestroy()
        {
            AllStages.Remove(this);
            if (ActiveInsideStage == this) ActiveInsideStage = null;
        }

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
        private bool parcelUnloaded;
        private bool unloadParcelTaken;
        private bool unloadLuggageTaken;
        private bool handRaiseAnnounced;
        private bool finalPayoutTriggered;
        private float lastBayDistSq = 9999f;
        private static readonly RaycastHit[] DoorGroundHits = new RaycastHit[12];
        private float doorPromptCooldown;
        private float helperAnimT;
        private KenyaPedestrianAI helperPedAi;
        private int plannedAlightCount;
        private int plannedBoardCount;
        private int alreadyAlighted;
        private float alightSpawnTimer;
        private Transform parcelTrolleyRoot;
        private Transform[] trolleyStackItems;
        private bool approachSideAnnounced;
        private int stowedStepCount;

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
                beaconVisual.gameObject.SetActive(false);
            }
            SaveHelperPose();
            // Strip/disable ALL solid colliders on station commuters, luggage loader & props so boarding NEVER bumps or disturbs the standing bus!
            StripCollidersOn(luggageHelper);
            StripCollidersOn(luggageProp);
            StripCollidersOn(parcelProp);
            if (waitingCommuters != null)
                for (int i = 0; i < waitingCommuters.Length; i++)
                    if (waitingCommuters[i] != null) StripCollidersOn(waitingCommuters[i].transform);
        }

        private static void StripCollidersOn(Transform root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) cols[i].enabled = false;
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

        private static Material sharedParcelBoxMat;
        private static Material sharedParcelTapeMat;
        private static Material sharedParcelLabelMat;

        private static Transform CreateRuntimeKenyaParcel(Transform parent, Vector3 localPos)
        {
            var root = new GameObject("StationKenyaParcel").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            if (sharedParcelBoxMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                sharedParcelBoxMat = new Material(lit);
                sharedParcelBoxMat.SetColor("_BaseColor", new Color(0.74f, 0.54f, 0.30f));
                sharedParcelBoxMat.SetFloat("_Smoothness", 0.14f);
                sharedParcelTapeMat = new Material(lit);
                sharedParcelTapeMat.SetColor("_BaseColor", new Color(0.95f, 0.85f, 0.45f));
                sharedParcelTapeMat.SetFloat("_Smoothness", 0.35f);
                sharedParcelLabelMat = new Material(lit);
                sharedParcelLabelMat.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.96f));
            }
            var mBox = sharedParcelBoxMat;
            var mTape = sharedParcelTapeMat;
            var mLabel = sharedParcelLabelMat;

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
            IsAlignedInAssignedBay = false;
            if (ActiveInsideStage == this) ActiveInsideStage = null;
            WaitingForDoorOpen = false;
            ReadyForDoorClose = false;
            boardingStarted = false;
            alightingTriggered = false;
            luggageLoaded = false;
            parcelLoaded = false;
            parcelUnloaded = false;
            unloadParcelTaken = false;
            unloadLuggageTaken = false;
            handRaiseAnnounced = false;
            finalPayoutTriggered = false;
            ActiveManifest = null;
            LoaderRaisedHand = false;
            helperAnimT = 0f;
            alreadyAlighted = 0;
            approachSideAnnounced = false;
            stowedStepCount = 0;
            SetTrolleyVisible(false, 4);

            if (beaconVisual != null) beaconVisual.localScale = beaconBaseScale;
            if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(true);
            if (luggageHelper != null)
            {
                luggageHelper.localPosition = helperHomeLocal;
                luggageHelper.localRotation = helperHomeRot;
                helperPedAi?.SetLoaderState(false, false, false, false);
                var clip = luggageHelper.Find("ManagerClipboard");
                if (clip != null) clip.gameObject.SetActive(true);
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

        private static void ShowStagePrompt(string title, string sub = "")
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null) bridge.ShowDiscoveryBanner(title, sub, 3.8f);
            else StreetGameLoop.Instance?.hud?.ShowToast(string.IsNullOrEmpty(sub) ? title : $"{title} — {sub}");
        }

        private static bool IsPlayerDoorOpen(KenyaVehicleDoorAndWipers legacyDoor)
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.bus != null) return bridge.bus.DoorOpen;
            return legacyDoor != null && legacyDoor.DoorOpen;
        }

        private static bool IsPlayerLuggageOpen(KenyaVehicleDoorAndWipers legacyDoor)
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.bus != null) return bridge.bus.LuggageOpen;
            return legacyDoor == null || legacyDoor.LuggageBayOpen;
        }

        public static Vector3 GetCoachDoorWorldPoint(Transform playerTr, KenyaVehicleDoorAndWipers legacyDoor)
        {
            var rig = EnaCoachKenyaMapBridge.Instance?.rig;
            if (rig != null && rig.passengerDoorPivot != null)
            {
                // Door pivot sits ~1.35m above the platform; project strictly down onto ground/tarmac so passengers NEVER float!
                Vector3 xz = rig.passengerDoorPivot.position + (-playerTr.right * 0.62f);
                float groundY = playerTr.position.y - 0.12f;
                int hits = Physics.RaycastNonAlloc(new Vector3(xz.x, playerTr.position.y + 2.2f, xz.z), Vector3.down, DoorGroundHits, 6.0f, ~0, QueryTriggerInteraction.Ignore);
                float bestY = float.NegativeInfinity;
                for (int i = 0; i < hits; i++)
                {
                    var c = DoorGroundHits[i].collider;
                    if (c == null || c.transform.IsChildOf(playerTr)) continue;
                    if (DoorGroundHits[i].point.y > bestY) bestY = DoorGroundHits[i].point.y;
                }
                if (bestY > float.NegativeInfinity) groundY = bestY;
                return new Vector3(xz.x, groundY + 0.08f, xz.z);
            }
            if (legacyDoor != null) return legacyDoor.GetDoorWorldPoint();
            return playerTr.TransformPoint(new Vector3(-1.45f, 0.25f, 5.25f));
        }

        private static Vector3 GetCoachLuggageBayWorldPoint(Transform playerTr, KenyaVehicleDoorAndWipers legacyDoor)
        {
            var rig = EnaCoachKenyaMapBridge.Instance?.rig;
            if (rig != null && rig.luggageLeftPivots != null && rig.luggageLeftPivots.Length > 1 && rig.luggageLeftPivots[1] != null)
                return rig.luggageLeftPivots[1].position;
            if (legacyDoor != null) return legacyDoor.GetLuggageBayWorldPoint();
            return playerTr.TransformPoint(new Vector3(-1.35f, 0.55f, 0.85f));
        }

        private static float GetPlayerSpeedKmh(KenyaStreetVehicle vehicle)
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.bus != null) return bridge.bus.CurrentSpeedKmh;
            return vehicle != null ? vehicle.SpeedKmh : 0f;
        }

        private static Transform GetPlayerTransform(KenyaStreetVehicle vehicle)
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null && bridge.bus != null) return bridge.bus.transform;
            return vehicle != null ? vehicle.transform : null;
        }

        private void Update()
        {
            bool closeOrAligned = IsAlignedInAssignedBay || (PlayerInside && lastBayDistSq < 15f * 15f);
            bool showActive = IsCurrentActive && !IsCompleted && !closeOrAligned;
            if (beaconVisual != null)
            {
                // Sleek ETS2-style beacon strictly visible from afar; hides once parked/aligned inside BAY 1!
                if (beaconVisual.gameObject.activeSelf != showActive) beaconVisual.gameObject.SetActive(showActive);
                if (showActive)
                {
                    float bob = Mathf.Sin(Time.time * 2.6f) * 0.45f;
                    beaconVisual.localPosition = beaconBaseLocalPos + new Vector3(0f, bob, 0f);
                    beaconVisual.Rotate(0f, 48f * Time.deltaTime, 0f, Space.World);
                }
            }

            if (doorPromptCooldown > 0f) doorPromptCooldown -= Time.deltaTime;
            if (StreetGameLoop.Instance == null || StreetGameLoop.Instance.State != StreetGameLoop.RunState.Running)
            {
                if (PlayerInside) { PlayerInside = false; IsAlignedInAssignedBay = false; if (ActiveInsideStage == this) ActiveInsideStage = null; }
                return;
            }

            var vehicle = StreetGameLoop.Instance.ActiveVehicle;
            var playerTr = GetPlayerTransform(vehicle);
            if (playerTr == null) return;

            // Fast distance skip when far from this station (> 180m) so 47 stations cost < 0.01 ms/frame!
            // NOTE: Runs even when IsCompleted == true so exiting a completed station always clears PlayerInside & ActiveInsideStage!
            Vector3 wDelta = playerTr.position - transform.position;
            float distSq = wDelta.x * wDelta.x + wDelta.z * wDelta.z;
            if (distSq > 180f * 180f)
            {
                if (PlayerInside) { PlayerInside = false; IsAlignedInAssignedBay = false; if (ActiveInsideStage == this) ActiveInsideStage = null; }
                approachSideAnnounced = false;
                return;
            }
            // Opposite-side station entry warning (#13) with distance so driver indicates & merges safely instead of making sudden turns!
            if (IsCurrentActive && !IsCompleted && !PlayerInside && !approachSideAnnounced && distSq < 165f * 165f && distSq > 46f * 46f)
            {
                approachSideAnnounced = true;
                int distM = Mathf.RoundToInt(Mathf.Sqrt(distSq));
                float sideDot = Vector3.Dot(playerTr.right, transform.position - playerTr.position);
                string sideHint = sideDot >= 0f
                    ? $"► {stageName.ToUpperInvariant()} {distM}m ON RIGHT — INDICATE [E] & CROSS SAFELY!"
                    : $"◄ {stageName.ToUpperInvariant()} {distM}m ON LEFT — INDICATE [Q] INTO SERVICE LANE!";
                ShowStagePrompt(sideHint, "Merge slowly into your glowing neon-green BAY 1 slot (leave space to reverse out)");
            }

            Vector3 localDelta = transform.InverseTransformPoint(playerTr.position);
            EnsureApronBoundsCached();
            bool inStationApron = localDelta.x >= -(apronHalfX + 4.0f) && localDelta.x <= (apronHalfX - 0.5f) && Mathf.Abs(localDelta.z) <= apronHalfZ;
            PlayerInside = inStationApron;
            if (PlayerInside) ActiveInsideStage = this;
            else if (ActiveInsideStage == this) ActiveInsideStage = null;

            if (IsCompleted) return;

            Vector3 bayDelta = localDelta - assignedBayLocalCenter;
            lastBayDistSq = bayDelta.x * bayDelta.x + bayDelta.z * bayDelta.z;
            float angleErr = Mathf.Min(
                Vector3.Angle(transform.forward, playerTr.forward),
                Vector3.Angle(-transform.forward, playerTr.forward));
            IsAlignedInAssignedBay = Mathf.Abs(bayDelta.x) <= 3.85f && Mathf.Abs(bayDelta.z) <= 7.8f && angleErr <= 38f;
            UpdateBayGuideColors();

            float pSpeed = GetPlayerSpeedKmh(vehicle);

            var doorSys = vehicle != null ? vehicle.GetComponent<KenyaVehicleDoorAndWipers>() : null;
            bool doorOpen = IsPlayerDoorOpen(doorSys);
            bool luggageOpen = IsPlayerLuggageOpen(doorSys);

            // Even at a non-current station: if player stops beside it & opens Door [O], let waiting commuters visibly walk in!
            if (!IsCurrentActive)
            {
                if (PlayerInside && pSpeed <= 6f && doorOpen)
                {
                    if (!alightingTriggered)
                    {
                        alightingTriggered = true;
                        TriggerWaitingCommutersToBoard(playerTr, doorSys);
                    }
                    if (luggageOpen) AnimateStationLuggageHelper(playerTr, doorSys, vehicle);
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

            // Park loaded EPH trolley visibly right by the Manager's office as soon as the coach enters!
            if (IsCurrentActive && !IsCompleted && PlayerInside && luggageHelper != null && helperAnimT < 0.01f)
            {
                EnsureParcelTrolley();
                if (parcelTrolleyRoot != null)
                {
                    var lr = StreetGameLoop.Instance;
                    bool isFin = lr != null && lr.CurrentRouteStopStep >= lr.RouteTotalStops - 1;
                    SetTrolleyVisible(true, isFin ? 0 : 4);
                    parcelTrolleyRoot.localPosition = helperHomeLocal + helperHomeRot * new Vector3(0f, 0f, 0.92f);
                    parcelTrolleyRoot.localRotation = helperHomeRot;
                }
            }

            // ETS2 Assigned Bay Enforcement: generous spacing & reverse-ready guide into your glowing NEON-GREEN Bay 1 slot!
            if (!IsAlignedInAssignedBay && !boardingStarted && !ReadyForDoorClose)
            {
                WaitingForDoorOpen = false;
                if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 3.6f;
                    ShowStagePrompt($"AT {stageName.ToUpperInvariant()}", "PULL INTO YOUR GLOWING GREEN BAY 1 PARKING SLOT");
                }
                return;
            }

            var cabin = vehicle != null ? vehicle.GetComponent<KenyaBusPassengerCabin>() : null;

            // PHASE 3: Boarding & Luggage/Parcel loading finished -> Loader holds hand raised high until player CLOSES BOTH DOOR [O] & BAY [Y]!
            if (ReadyForDoorClose)
            {
                if (luggageOpen) AnimateStationLuggageHelper(playerTr, doorSys, vehicle);
                if (!doorOpen && !luggageOpen)
                {
                    ReadyForDoorClose = false;
                    helperPedAi?.SetLoaderState(false, false, false, false);
                    CompleteBoarding();
                }
                else if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 3.6f;
                    var pManReady = EnaCoachPassengerManifest.Instance;
                    var crew = EnaCoachPassengerCrew.Instance;
                    int paxCnt = pManReady != null && pManReady.Tickets.Count > 0 ? pManReady.OnboardCount : (crew != null ? crew.VisiblePassengerCount : (cabin != null ? cabin.CurrentOnboardCount : 44));
                    bool engOff = EnaCoachKenyaMapBridge.Instance?.bus != null && !EnaCoachKenyaMapBridge.Instance.bus.EngineRunning;
                    string closeHint = (doorOpen && luggageOpen) ? "CLOSE DOOR [O] & BAY [Y]" : (doorOpen ? "CLOSE DOOR [O]" : "CLOSE LUGGAGE BAY [Y]");
                    ShowStagePrompt("PASSENGERS & EPH PARCELS READY!",
                        $"{paxCnt} PAX ONBOARD • {closeHint} • CHECK MIRRORS & REVERSE/EXIT CLEARLY{(engOff ? " • START [U]" : "")}");
                }
                return;
            }

            // Stopped inside Bus Station bay -> STRICTLY WAIT until player opens the Door [O]!
            if (pSpeed > 6f) return;

            if (!doorOpen)
            {
                WaitingForDoorOpen = true;
                if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 4.2f;
                    var lr = StreetGameLoop.Instance;
                    bool isOrigWait = lr == null || lr.CurrentRouteStopStep == 0;
                    bool isFinalWait = lr != null && lr.CurrentRouteStopStep >= lr.RouteTotalStops - 1;
                    string hint = isFinalWait
                        ? "PRESS DOOR [O] FOR PAX & OPEN BAY [Y] TO UNLOAD EPH PARCELS"
                        : (isOrigWait ? "PRESS DOOR [O] & BAY [Y] TO BOARD PAX & EPH PARCELS" : "PRESS DOOR [O] FOR PASSENGER EXCHANGE (ALIGHT & BOARD)");
                    ShowStagePrompt($"PARKED AT {stageName.ToUpperInvariant()}", hint);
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
                bool isFinalTerminal = curStep >= totalSteps - 1;

                int curOnboard = cabin != null ? cabin.CurrentOnboardCount : (EnaCoachPassengerCrew.Instance != null ? EnaCoachPassengerCrew.Instance.VisiblePassengerCount : 0);
                int maxCap = cabin != null ? cabin.MaxSeatCapacity : 44;
                bool isOriginStop = curStep == 0;

                var pMan = EnaCoachPassengerManifest.Instance;
                if (pMan != null && pMan.Tickets.Count > 0)
                {
                    pMan.GetStopCounts(stageIndex, out int mAl, out int mBd);
                    plannedAlightCount = isFinalTerminal ? Mathf.Min(12, Mathf.Max(mAl, pMan.OnboardCount, curOnboard, 1)) : mAl;
                    plannedBoardCount = isFinalTerminal ? 0 : mBd;
                }
                else if (isFinalTerminal)
                {
                    plannedAlightCount = Mathf.Max(curOnboard, waitingCommuters != null ? waitingCommuters.Length : 8);
                    plannedBoardCount = 0;
                }
                else
                {
                    plannedAlightCount = 0;
                    plannedBoardCount = Mathf.Max(passengerCount, maxCap - curOnboard);
                }

                // Cap purely visual spawning smoothly at intermediate stops while keeping real manifest counts intact!
                if (plannedAlightCount == 0 && plannedBoardCount == 0 && !isFinalTerminal)
                    plannedBoardCount = Mathf.Min(2, maxCap - curOnboard);

                alreadyAlighted = 0;
                alightSpawnTimer = 0.25f;
                helperAnimT = 0f;
                luggageLoaded = !isOriginStop;
                handRaiseAnnounced = false;
                finalPayoutTriggered = false;
                LoaderRaisedHand = false;

                var eco = EnaCoachUpgradeAndEconomy.Instance;
                if (isOriginStop && !isFinalTerminal)
                {
                    if (eco != null && eco.CurrentManifest != null && eco.CurrentManifest.originHub == stageIndex && !eco.CurrentManifest.delivered)
                        ActiveManifest = eco.CurrentManifest;
                    else
                    {
                        int seedOff = eco != null ? eco.TotalJobsCompleted : 0;
                        ActiveManifest = KenyaRegionalParcelCatalog.GenerateManifest(stageIndex, seedOff);
                        eco?.SetCurrentManifest(ActiveManifest);
                    }
                    KenyaEts2JobBoard.AssignManifestDestination(ActiveManifest, KenyaEts2JobBoard.CurrentDestinationHub);
                    parcelLoaded = ActiveManifest != null && (ActiveManifest.loadedOnBus || ActiveManifest.paidToParcelAccount);
                }
                else if (!isFinalTerminal)
                {
                    // Intermediate station stop: smooth passenger exchange via Door [O] only (no bay-unload stall!)
                    parcelLoaded = true;
                    parcelUnloaded = true;
                }
                else
                {
                    parcelLoaded = false;
                    var curMan = eco != null ? eco.CurrentManifest : null;
                    ActiveManifest = curMan;
                    bool hasParcelsToUnload = curMan != null && curMan.loadedOnBus && !curMan.delivered;
                    parcelUnloaded = !hasParcelsToUnload;
                    unloadParcelTaken = false;
                    unloadLuggageTaken = false;
                    if (parcelProp != null) parcelProp.gameObject.SetActive(false);
                    if (luggageProp != null) luggageProp.gameObject.SetActive(false);
                }

                string parcelNote = (isOriginStop && !isFinalTerminal && ActiveManifest != null)
                    ? $" • EPH MANAGER: {ActiveManifest.shortSummary}"
                    : "";
                string statusMsg = isFinalTerminal
                    ? $"FINAL TERMINAL {stageName.ToUpperInvariant()}: {plannedAlightCount} PAX ALIGHTING — OPEN BAY [Y] TO UNLOAD!"
                    : (plannedAlightCount > 0
                        ? $"{stageName.ToUpperInvariant()}: {plannedAlightCount} PAX ALIGHTING • {plannedBoardCount} BOARDING!"
                        : $"{stageName.ToUpperInvariant()}: BOARDING {plannedBoardCount} PAX{parcelNote}");
                ShowStagePrompt(statusMsg);
                EnaCoachJourneyDirector.Instance?.OnBoardingStarted(stageName, isFinalTerminal);
            }

            // PHASE 1: Passengers visibly step DOWN upright from the open bus stairs onto the platform!
            var loopCheck = StreetGameLoop.Instance;
            int curStepNow = loopCheck != null ? loopCheck.CurrentRouteStopStep : 0;
            bool isOriginNow = curStepNow == 0;
            bool isFinalNow = loopCheck != null && curStepNow >= loopCheck.RouteTotalStops - 1;
            float totalDur = Mathf.Max(isOriginNow || isFinalNow ? 6.4f : 4.8f, requiredHoldSeconds + 1.2f);
            bool needLuggageBayOpen = (isOriginNow && !isFinalNow && !parcelLoaded && !luggageOpen)
                                   || (isFinalNow && !parcelUnloaded && !luggageOpen);
            bool waitingLoadWork = isOriginNow && !isFinalNow && !parcelLoaded && luggageOpen;
            bool waitingUnloadWork = isFinalNow && !parcelUnloaded && luggageOpen;
            if ((!needLuggageBayOpen && !waitingLoadWork && !waitingUnloadWork) || BoardingProgress < ((waitingLoadWork || waitingUnloadWork) ? 0.88f : 0.72f))
                BoardingProgress = Mathf.Clamp01(BoardingProgress + Time.deltaTime / totalDur);
            else if (needLuggageBayOpen && doorPromptCooldown <= 0f)
            {
                doorPromptCooldown = 3.2f;
                if (isFinalNow)
                {
                    var man = EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest;
                    string uSum = man != null ? man.shortSummary : "regional parcels & suitcases";
                    ShowStagePrompt("OPEN LUGGAGE BAY [Y] TO UNLOAD!", $"STATION MANAGER waiting to remove: {uSum}");
                }
                else
                {
                    string pSum = ActiveManifest != null ? ActiveManifest.shortSummary : "regional parcels & suitcases";
                    ShowStagePrompt("OPEN LUGGAGE BAY [Y]!", $"STATION MANAGER waiting to load: {pSum}");
                }
            }

            if (plannedAlightCount > 0 && alreadyAlighted < plannedAlightCount && BoardingProgress < 0.70f)
            {
                alightSpawnTimer -= Time.deltaTime;
                if (alightSpawnTimer <= 0f)
                {
                    alightSpawnTimer = Mathf.Clamp(2.6f / Mathf.Max(4, plannedAlightCount), 0.22f, 0.45f);
                    alreadyAlighted++;
                    EnaCoachPassengerCrew.Instance?.AlightOnePassenger();
                    Vector3 doorPt = GetCoachDoorWorldPoint(playerTr, doorSys);
                    Vector3 doorLoc = transform.InverseTransformPoint(doorPt);
                    doorLoc.y = 0.22f; // Bottom coach step right above apron tarmac (0.10) so feet NEVER hover!
                    doorPt = transform.TransformPoint(doorLoc);
                    Vector3 platformDest = isFinalNow
                        ? transform.TransformPoint(new Vector3(-11.8f, 0.47f, assignedBayLocalCenter.z + Random.Range(-11.0f, 11.0f))) // Walk all the way away into terminal hall!
                        : transform.TransformPoint(new Vector3(-6.2f, 0.47f, assignedBayLocalCenter.z + Random.Range(-7.5f, 7.5f)));
                    if (cabin != null)
                    {
                        cabin.DecrementOnboardOne();
                        if (!EnaCoachKenyaMapBridge.IsActiveMapBridge) vehicle?.PulseBoardingSpring(0.55f);
                        cabin.SpawnTemporaryWalkingCommuter(doorPt, platformDest, destroyAtDest: true);
                    }
                    else if (waitingCommuters != null && waitingCommuters.Length > 0)
                    {
                        // Reuse a waiting commuter to step out from the open door onto the terminal platform (or visit StationToilet!)
                        int maxAlightVis = plannedBoardCount > 0 ? Mathf.Max(1, waitingCommuters.Length / 2) : waitingCommuters.Length;
                        var walker = waitingCommuters[(alreadyAlighted - 1) % maxAlightVis];
                        if (walker != null)
                        {
                            walker.gameObject.SetActive(true);
                            walker.transform.position = doorPt;
                            var toiletTr = (alreadyAlighted == 1) ? transform.Find("StationToilet") : null;
                            Vector3 dest = toiletTr != null ? toiletTr.position + toiletTr.forward * 2.2f : platformDest;
                            walker.BeginWalkingToPoint(dest, countAsBoarding: false);
                        }
                    }
                }
            }

            // PHASE 2: Waiting station commuters visibly walk straight into the open bus door!
            float boardStartFrac = plannedAlightCount > 0 ? 0.42f : 0.04f;
            if (plannedBoardCount > 0 && BoardingProgress >= boardStartFrac && !alightingTriggered)
            {
                alightingTriggered = true;
                TriggerWaitingCommutersToBoard(playerTr, doorSys);
            }

            // Animate Station Manager loading (strictly at origin) OR unloading (at destination) once player opens Luggage Bay [Y]!
            if (luggageOpen && isOriginNow && !isFinalNow) AnimateStationLuggageHelper(playerTr, doorSys, vehicle);
            if (luggageOpen && isFinalNow && !parcelUnloaded) AnimateStationLuggageUnloader(playerTr, doorSys, vehicle);

            bool originParcelsDone = !isOriginNow || isFinalNow || parcelLoaded;
            bool finalParcelsDone = !isFinalNow || parcelUnloaded;
            if (BoardingProgress >= 1f && !needLuggageBayOpen && originParcelsDone && finalParcelsDone)
            {
                var loopRef = StreetGameLoop.Instance;
                int curStep = loopRef != null ? loopRef.CurrentRouteStopStep : 0;
                int totalSteps = loopRef != null ? loopRef.RouteTotalStops : 5;
                bool isFinalTerminal = curStep >= totalSteps - 1;
                var pManDone = EnaCoachPassengerManifest.Instance;
                if (pManDone != null && pManDone.Tickets.Count > 0)
                {
                    pManDone.CommitStopExchange(stageIndex, out int _, out int _);
                }
                if (isFinalTerminal)
                {
                    EnaCoachPassengerCrew.Instance?.SetVisiblePassengerCount(0);
                    EnaCoachPassengerCrew.Instance?.ClearStowedCargoVisuals();
                    if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(true);
                }
                else if (EnaCoachPassengerCrew.Instance != null && (pManDone == null || pManDone.Tickets.Count == 0))
                {
                    EnaCoachPassengerCrew.Instance.SetVisiblePassengerCount(EnaCoachPassengerCrew.Instance.MaxVisualPassengers);
                }

                // Reconcile final exact passenger count & update per-passenger drop-off manifest strictly <= MaxSeatCapacity!
                if (cabin != null)
                {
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
                // At final destination, credit payout & open Trip Receipt the instant passengers finish getting off!
                if (isFinalTerminal && !finalPayoutTriggered)
                {
                    finalPayoutTriggered = true;
                    ReadyForDoorClose = false;
                    helperPedAi?.SetLoaderState(false, false, false, false);
                    CompleteBoarding();
                }
            }
        }

        private void TriggerWaitingCommutersToBoard(Transform playerTr, KenyaVehicleDoorAndWipers doorSys)
        {
            if (waitingCommuters == null || playerTr == null) return;
            Vector3 doorWorld = GetCoachDoorWorldPoint(playerTr, doorSys);
            Vector3 dLoc = transform.InverseTransformPoint(doorWorld);
            dLoc.y = 0.24f;
            doorWorld = transform.TransformPoint(dLoc);
            for (int i = 0; i < waitingCommuters.Length; i++)
            {
                if (waitingCommuters[i] != null && waitingCommuters[i].gameObject.activeSelf)
                {
                    waitingCommuters[i].BeginBoardingToDoor(doorWorld);
                }
            }
        }

        private void AnimateStationLuggageHelper(Transform playerTr, KenyaVehicleDoorAndWipers doorSys, KenyaStreetVehicle vehicle)
        {
            if (playerTr == null) return;
            if (luggageHelper == null)
            {
                // Fallback for compact stops without an animated helper rig: still requires Bay [Y] open briefly so parcels load cleanly!
                helperAnimT = Mathf.Clamp01(helperAnimT + Time.deltaTime * 0.65f);
                if (helperAnimT >= 0.72f && !parcelLoaded)
                {
                    parcelLoaded = true;
                    stowedStepCount = 4;
                    SetTrolleyVisible(true, 0);
                    if (parcelProp != null) parcelProp.gameObject.SetActive(false);
                    if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(false);
                    MarkActiveManifestLoadedAndVisualized();
                    KenyaStreetAudio.Instance?.PlayUiClick();
                }
                return;
            }
            if (helperPedAi == null) helperPedAi = luggageHelper.GetComponent<KenyaPedestrianAI>();

            helperAnimT = Mathf.Clamp01(helperAnimT + Time.deltaTime * 0.22f);

            Vector3 bayWorld = GetCoachLuggageBayWorldPoint(playerTr, doorSys);
            Vector3 bayLocal = transform.InverseTransformPoint(bayWorld);
            bayLocal.y = helperHomeLocal.y;
            Vector3 bayStopLocal = bayLocal + (helperHomeLocal - bayLocal).normalized * 1.45f;
            bayStopLocal.x = Mathf.Min(bayStopLocal.x, -3.35f);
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
                    stowedStepCount = 2;
                    if (luggageProp != null) luggageProp.gameObject.SetActive(false);
                    doorSys?.AddLoadedCargoItem(isParcel: false);
                    doorSys?.AddLoadedCargoItem(isParcel: false);
                    EnaCoachPassengerCrew.Instance?.AddStowedCargoVisual(isParcel: false);
                    EnaCoachPassengerCrew.Instance?.AddStowedCargoVisual(isParcel: false);
                    if (!EnaCoachKenyaMapBridge.IsActiveMapBridge) vehicle?.PulseBoardingSpring(0.45f);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    ShowStagePrompt("SUITCASES STOWED IN LUGGAGE BAY", "STATION MANAGER fetching regional parcels...");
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
                    stowedStepCount = 4;
                    SetTrolleyVisible(true, 0);
                    if (parcelProp != null) parcelProp.gameObject.SetActive(false);
                    if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(false);
                    doorSys?.AddLoadedCargoItem(isParcel: true);
                    doorSys?.AddLoadedCargoItem(isParcel: true);
                    var crew = EnaCoachPassengerCrew.Instance;
                    if (ActiveManifest != null && ActiveManifest.lines.Count > 0)
                    {
                        MarkActiveManifestLoadedAndVisualized();
                    }
                    else
                    {
                        crew?.AddStowedCargoVisual(isParcel: true);
                        crew?.AddStowedCargoVisual(isParcel: true);
                        ShowStagePrompt("COURIER PARCELS STOWED!", "STATION MANAGER secured parcels inside under-floor bay!");
                    }
                    if (!EnaCoachKenyaMapBridge.IsActiveMapBridge) vehicle?.PulseBoardingSpring(0.50f);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                }
                float f = (helperAnimT - 0.72f) / 0.14f;
                Vector3 signalSpot = Vector3.Lerp(bayStopLocal, helperHomeLocal, 0.65f);
                MoveHelper(bayStopLocal, signalSpot, f, carrying: false);
            }
            else
            {
                Vector3 signalSpot = Vector3.Lerp(bayStopLocal, helperHomeLocal, 0.65f);
                luggageHelper.localPosition = signalSpot;
                Vector3 driverFrontWorld = playerTr.position + playerTr.forward * 5.2f;
                Vector3 driverLocal = transform.InverseTransformPoint(driverFrontWorld);
                Vector3 lookDir = driverLocal - signalSpot;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                    luggageHelper.localRotation = Quaternion.Slerp(luggageHelper.localRotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), Time.deltaTime * 8f);
                helperPedAi?.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: true);
                LoaderRaisedHand = true;
                if (!handRaiseAnnounced)
                {
                    handRaiseAnnounced = true;
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    ShowStagePrompt("ALL CLEAR — BAGS & PARCELS LOADED!", "STATION MANAGER signals go — close Door [O] & Bay [Y]!");
                }
            }
        }

        private void MarkActiveManifestLoadedAndVisualized()
        {
            if (ActiveManifest == null) return;
            var crew = EnaCoachPassengerCrew.Instance;
            if (crew != null)
            {
                for (int i = 0; i < ActiveManifest.lines.Count; i++)
                    crew.AddRegionalCargoVisual(ActiveManifest.lines[i].item.kind);
            }
            if (!ActiveManifest.loadedOnBus)
            {
                ActiveManifest.loadedOnBus = true;
                ActiveManifest.delivered = false;
                KenyaEts2JobBoard.AssignManifestDestination(ActiveManifest, KenyaEts2JobBoard.CurrentDestinationHub);
                EnaCoachUpgradeAndEconomy.Instance?.SetCurrentManifest(ActiveManifest);
                string destNm = !string.IsNullOrEmpty(ActiveManifest.destinationName) ? ActiveManifest.destinationName : KenyaEts2JobBoard.CurrentDestinationName;
                ShowStagePrompt($"EPH PARCELS LOADED ({ActiveManifest.totalItems} ITEMS)!",
                    $"Deliver to {destNm} for +KES {ActiveManifest.totalFeeKes:N0} -> EPH PARCEL A/C!");
                EnaCoachKenyaMapBridge.Instance?.ShowDiscoveryBanner(
                    $"EPH PARCELS LOADED — {ActiveManifest.totalItems} ITEMS",
                    $"{ActiveManifest.shortSummary} • KES {ActiveManifest.totalFeeKes:N0} payable on delivery at {destNm}!",
                    4.8f);
            }
        }

        private void AnimateStationLuggageUnloader(Transform playerTr, KenyaVehicleDoorAndWipers doorSys, KenyaStreetVehicle vehicle)
        {
            if (playerTr == null) return;
            if (luggageHelper == null)
            {
                helperAnimT = Mathf.Clamp01(helperAnimT + Time.deltaTime * 0.65f);
                if (helperAnimT >= 0.90f && !parcelUnloaded)
                {
                    parcelUnloaded = true;
                    EnaCoachPassengerCrew.Instance?.ClearStowedCargoVisuals();
                    if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(true);
                    EnaCoachUpgradeAndEconomy.Instance?.SettleLoadedManifestOnDelivery(stageName);
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    ShowStagePrompt("ALL PARCELS & LUGGAGE UNLOADED!", "Bay clear — settling trip payout to BUS & EPH A/C!");
                }
                return;
            }
            if (helperPedAi == null) helperPedAi = luggageHelper.GetComponent<KenyaPedestrianAI>();

            helperAnimT = Mathf.Clamp01(helperAnimT + Time.deltaTime * 0.24f);

            Vector3 bayWorld = GetCoachLuggageBayWorldPoint(playerTr, doorSys);
            Vector3 bayLocal = transform.InverseTransformPoint(bayWorld);
            bayLocal.y = helperHomeLocal.y;
            Vector3 bayStopLocal = bayLocal + (helperHomeLocal - bayLocal).normalized * 1.45f;
            bayStopLocal.x = Mathf.Min(bayStopLocal.x, -3.35f);
            bayStopLocal.y = helperHomeLocal.y;
            Vector3 parcelDropLocal = parcelProp != null
                ? new Vector3(parcelHomeLocal.x + 0.35f, helperHomeLocal.y, parcelHomeLocal.z)
                : helperHomeLocal;

            if (helperAnimT < 0.24f)
            {
                // Push empty steel EPH trolley out from office to the open bus luggage bay
                MoveHelper(helperHomeLocal, bayStopLocal, helperAnimT / 0.24f, carrying: false, trolleyItemsOverride: 0);
            }
            else if (helperAnimT < 0.50f)
            {
                if (!unloadParcelTaken)
                {
                    unloadParcelTaken = true;
                    stowedStepCount = 2;
                    EnaCoachPassengerCrew.Instance?.PopOneStowedCargoVisual();
                    if (!EnaCoachKenyaMapBridge.IsActiveMapBridge) vehicle?.PulseBoardingSpring(0.42f);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                }
                MoveHelper(bayStopLocal, parcelDropLocal, (helperAnimT - 0.24f) / 0.26f, carrying: true, trolleyItemsOverride: 2);
                if (parcelProp != null)
                {
                    parcelProp.gameObject.SetActive(true);
                    parcelProp.localPosition = luggageHelper.localPosition + luggageHelper.localRotation * new Vector3(0f, 0.88f, 0.50f);
                }
            }
            else if (helperAnimT < 0.70f)
            {
                if (parcelProp != null) parcelProp.localPosition = parcelHomeLocal;
                if (regionalParcelPile != null) regionalParcelPile.gameObject.SetActive(true);
                MoveHelper(parcelDropLocal, bayStopLocal, (helperAnimT - 0.50f) / 0.20f, carrying: false, trolleyItemsOverride: 2);
            }
            else if (helperAnimT < 0.94f)
            {
                if (!unloadLuggageTaken)
                {
                    unloadLuggageTaken = true;
                    stowedStepCount = 4;
                    EnaCoachPassengerCrew.Instance?.ClearStowedCargoVisuals();
                    if (!EnaCoachKenyaMapBridge.IsActiveMapBridge) vehicle?.PulseBoardingSpring(0.48f);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    ShowStagePrompt("PARCELS UNLOADED!", "STATION MANAGER removing passenger suitcases from bay...");
                }
                MoveHelper(bayStopLocal, helperHomeLocal, (helperAnimT - 0.70f) / 0.24f, carrying: true, trolleyItemsOverride: 4);
                if (luggageProp != null)
                {
                    luggageProp.gameObject.SetActive(true);
                    luggageProp.localPosition = luggageHelper.localPosition + luggageHelper.localRotation * new Vector3(0f, 0.82f, 0.52f);
                }
            }
            else
            {
                if (luggageProp != null) luggageProp.localPosition = luggageHomeLocal;
                luggageHelper.localPosition = helperHomeLocal;
                luggageHelper.localRotation = helperHomeRot;
                SetTrolleyVisible(true, 4);
                helperPedAi?.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: true);
                if (!parcelUnloaded)
                {
                    parcelUnloaded = true;
                    EnaCoachUpgradeAndEconomy.Instance?.SettleLoadedManifestOnDelivery(stageName);
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    ShowStagePrompt("ALL PARCELS & LUGGAGE UNLOADED!", "Coach empty — take a new Job [F9] or close Door [O] & Bay [Y]!");
                }
            }
        }

        private void MoveHelper(Vector3 fromLocal, Vector3 toLocal, float frac, bool carrying, int trolleyItemsOverride = -1)
        {
            Vector3 pos = Vector3.Lerp(fromLocal, toLocal, Mathf.Clamp01(frac));
            luggageHelper.localPosition = pos;
            Vector3 dir = toLocal - fromLocal;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.005f)
                luggageHelper.localRotation = Quaternion.Slerp(luggageHelper.localRotation, Quaternion.LookRotation(dir.normalized, Vector3.up), Time.deltaTime * 10f);
            helperPedAi?.SetLoaderState(active: true, walking: true, carrying: carrying, raiseHandAllClear: false);
            var clip = luggageHelper != null ? luggageHelper.Find("ManagerClipboard") : null;
            if (clip != null && clip.gameObject.activeSelf) clip.gameObject.SetActive(false);

            // Roll real steel EPH flatbed push-trolley right in front of the Station Manager (#6)!
            EnsureParcelTrolley();
            if (parcelTrolleyRoot != null)
            {
                int remStack = trolleyItemsOverride >= 0 ? Mathf.Clamp(trolleyItemsOverride, 0, 4) : Mathf.Clamp(4 - stowedStepCount, 0, 4);
                SetTrolleyVisible(true, remStack);
                parcelTrolleyRoot.localPosition = pos + luggageHelper.localRotation * new Vector3(0f, 0f, 0.92f);
                parcelTrolleyRoot.localRotation = luggageHelper.localRotation;
            }
        }

        private void EnsureParcelTrolley()
        {
            if (parcelTrolleyRoot != null) return;
            var root = new GameObject("EPH_Steel_ParcelTrolley").transform;
            root.SetParent(transform, false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material M(Color c, float sm, float mt)
            {
                var m = new Material(lit);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", mt);
                return m;
            }
            var mDeck = M(new(0.08f, 0.22f, 0.44f), 0.35f, 0.45f);
            var mOrange = M(new(0.95f, 0.36f, 0.05f), 0.42f, 0.15f);
            var mSteel = M(new(0.78f, 0.80f, 0.84f), 0.82f, 0.85f);
            var mTire = M(new(0.08f, 0.08f, 0.09f), 0.18f, 0.0f);
            var mBox = M(new(0.74f, 0.54f, 0.30f), 0.14f, 0.0f);
            var mSuit1 = M(new(0.14f, 0.24f, 0.42f), 0.32f, 0.08f);
            var mSuit2 = M(new(0.58f, 0.16f, 0.18f), 0.34f, 0.08f);

            GameObject Box(string nm, Vector3 lp, Vector3 sc, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = nm;
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false);
                g.transform.localPosition = lp;
                g.transform.localScale = sc;
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return g;
            }
            Box("Deck", new(0f, 0.19f, 0f), new(0.68f, 0.06f, 1.05f), mDeck);
            Box("BumperOrange", new(0f, 0.19f, 0.53f), new(0.70f, 0.07f, 0.04f), mOrange);
            Box("HandleL", new(-0.29f, 0.56f, -0.49f), new(0.035f, 0.72f, 0.035f), mSteel);
            Box("HandleR", new( 0.29f, 0.56f, -0.49f), new(0.035f, 0.72f, 0.035f), mSteel);
            Box("HandleBar", new(0f, 0.91f, -0.49f), new(0.62f, 0.035f, 0.035f), mSteel);
            foreach (float wx in new[] { -0.26f, 0.26f })
                foreach (float wz in new[] { -0.38f, 0.38f })
                    Box($"Wheel_{wx}_{wz}", new(wx, 0.09f, wz), new(0.06f, 0.18f, 0.18f), mTire);

            // 4 neat stackable suitcases & taped EPH courier boxes that empty into the bus luggage bay!
            trolleyStackItems = new[]
            {
                Box("TrolleyBag_0", new(-0.14f, 0.42f, -0.18f), new(0.32f, 0.38f, 0.42f), mSuit1).transform,
                Box("TrolleyBag_1", new( 0.18f, 0.42f, -0.18f), new(0.28f, 0.38f, 0.40f), mSuit2).transform,
                Box("TrolleyParcel_2", new(-0.08f, 0.38f, 0.26f), new(0.42f, 0.30f, 0.38f), mBox).transform,
                Box("TrolleyParcel_3", new( 0.02f, 0.66f, 0.08f), new(0.38f, 0.26f, 0.34f), mBox).transform,
            };
            root.gameObject.SetActive(false);
            parcelTrolleyRoot = root;
        }

        private void SetTrolleyVisible(bool visible, int itemCount)
        {
            if (parcelTrolleyRoot == null) return;
            if (parcelTrolleyRoot.gameObject.activeSelf != visible) parcelTrolleyRoot.gameObject.SetActive(visible);
            if (trolleyStackItems != null)
            {
                for (int i = 0; i < trolleyStackItems.Length; i++)
                    if (trolleyStackItems[i] != null) trolleyStackItems[i].gameObject.SetActive(visible && i < itemCount);
            }
        }

        public void CompleteBoarding()
        {
            if (IsCompleted) return;
            IsCompleted = true;
            IsCurrentActive = false;
            BoardingProgress = 1f;
            SetTrolleyVisible(false, 0);
            UpdateVisualTint();

            if (!finalPayoutTriggered && waitingCommuters != null)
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
                col = new Color(0.72f, 0.75f, 0.78f, 1f);
                emit = Color.black;
            }
            else if (IsAlignedInAssignedBay)
            {
                // Sleek ETS2 Locked-In Emerald Parking Glow
                col = new Color(0.12f, 0.86f, 0.42f, 1f);
                emit = col * 1.45f;
            }
            else
            {
                // ETS2 Active Route Destination: Pulsing Emerald Assigned Bay Markings
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 3.5f);
                col = new Color(0.08f, 0.82f, 0.36f, 1f);
                emit = col * (1.25f * pulse);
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
            Color padColor = IsCompleted
                ? new Color(0.20f, 0.25f, 0.22f, 1f)
                : (IsCurrentActive ? new Color(0.10f, 0.24f, 0.16f, 1f) : new Color(0.20f, 0.22f, 0.24f, 1f));
            Color emission = IsCurrentActive && !IsCompleted ? new Color(0.02f, 0.12f, 0.06f) : Color.black;

            floorPadRenderer.GetPropertyBlock(padMpb);
            padMpb.SetColor(BaseColorId, padColor);
            padMpb.SetColor(EmissionColorId, emission);
            floorPadRenderer.SetPropertyBlock(padMpb);
        }
    }
}
