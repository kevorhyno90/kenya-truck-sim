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
        public ParticleSystem confettiParticles;
        public KenyaPedestrianAI[] waitingCommuters;
        [Tooltip("Exact off-road Bus Station Departure Bay spawn point & forward direction so coaches start INSIDE the station!")]
        public Transform departureSpawnAnchor;
        [Tooltip("Station Luggage Helper who carries suitcases into the open bus luggage bay during boarding!")]
        public Transform luggageHelper;
        public Transform luggageProp;

        public bool IsCompleted { get; private set; }
        public bool IsCurrentActive { get; private set; }
        public float BoardingProgress { get; private set; }
        public bool PlayerInside { get; private set; }
        public bool WaitingForDoorOpen { get; private set; }
        public bool ReadyForDoorClose { get; private set; }

        private Vector3 beaconBaseLocalPos;
        private Vector3 beaconBaseScale;
        private Vector3 helperHomeLocal;
        private Quaternion helperHomeRot;
        private Vector3 luggageHomeLocal;
        private bool savedHelperPose;
        private bool boardingStarted;
        private bool alightingTriggered;
        private bool luggageLoaded;
        private float doorPromptCooldown;
        private float helperAnimT;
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
            }
            if (luggageProp != null)
            {
                luggageHomeLocal = luggageProp.localPosition;
            }
            savedHelperPose = true;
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
            helperAnimT = 0f;
            alreadyAlighted = 0;

            if (beaconVisual != null) beaconVisual.localScale = beaconBaseScale;
            if (luggageHelper != null)
            {
                luggageHelper.localPosition = helperHomeLocal;
                luggageHelper.localRotation = helperHomeRot;
            }
            if (luggageProp != null)
            {
                luggageProp.gameObject.SetActive(true);
                luggageProp.localPosition = luggageHomeLocal;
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
            if (!IsCurrentActive || IsCompleted) return;
            if (StreetGameLoop.Instance == null || StreetGameLoop.Instance.State != StreetGameLoop.RunState.Running) return;

            var vehicle = StreetGameLoop.Instance.ActiveVehicle;
            if (vehicle == null) return;

            Vector3 localDelta = transform.InverseTransformPoint(vehicle.transform.position);
            PlayerInside = Mathf.Abs(localDelta.x) <= 8.5f && Mathf.Abs(localDelta.z) <= 15.0f;

            if (!PlayerInside)
            {
                WaitingForDoorOpen = false;
                if (!ReadyForDoorClose)
                {
                    BoardingProgress = Mathf.MoveTowards(BoardingProgress, 0f, Time.deltaTime * 0.6f);
                }
                return;
            }

            var doorSys = vehicle.GetComponent<KenyaVehicleDoorAndWipers>();
            var cabin = vehicle.GetComponent<KenyaBusPassengerCabin>();
            bool doorOpen = doorSys != null && doorSys.DoorOpen;

            // PHASE 3: Boarding finished -> Wait for player to CLOSE DOOR [O] before departing!
            if (ReadyForDoorClose)
            {
                if (!doorOpen)
                {
                    ReadyForDoorClose = false;
                    CompleteBoarding();
                }
                else if (doorPromptCooldown <= 0f)
                {
                    doorPromptCooldown = 4.0f;
                    int cur = cabin != null ? cabin.CurrentOnboardCount : 44;
                    int cap = cabin != null ? cabin.MaxSeatCapacity : 44;
                    StreetGameLoop.Instance.hud?.ShowToast($"BOARDING COMPLETE ({cur}/{cap} PAX & LUGGAGE LOADED) — CLOSE DOOR [O] TO DEPART!");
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

            // Initialize realistic Alight + Board counts strictly capped at 44!
            if (!boardingStarted)
            {
                boardingStarted = true;
                int curOnboard = cabin != null ? cabin.CurrentOnboardCount : 16;
                int maxCap = cabin != null ? cabin.MaxSeatCapacity : 44;
                bool isFirstStop = StreetGameLoop.Instance.CompletedStageCount == 0;

                // At intermediate/destination towns (or if coach is near full), 5–14 passengers get DOWN first!
                plannedAlightCount = (!isFirstStop && curOnboard > 6)
                    ? Mathf.Clamp(Mathf.RoundToInt(curOnboard * 0.30f), 4, Mathf.Min(14, curOnboard - 4))
                    : (curOnboard >= maxCap - 4 ? 10 : 0);

                int seatsAfterAlight = curOnboard - plannedAlightCount;
                int openSeats = Mathf.Max(0, maxCap - seatsAfterAlight);
                plannedBoardCount = Mathf.Min(openSeats, Mathf.Max(passengerCount, 8));
                alreadyAlighted = 0;
                alightSpawnTimer = 0.25f;
                helperAnimT = 0f;
                luggageLoaded = false;

                string statusMsg = plannedAlightCount > 0
                    ? $"{stageName.ToUpperInvariant()}: {plannedAlightCount} PAX ALIGHTING, THEN {plannedBoardCount} BOARDING + LUGGAGE LOADING!"
                    : $"{stageName.ToUpperInvariant()}: BOARDING {plannedBoardCount} PASSENGERS & LOADING LUGGAGE!";
                StreetGameLoop.Instance.hud?.ShowToast(statusMsg);
            }

            // PHASE 1 (0% -> 38%): Passengers visibly get DOWN from the open bus door onto the platform!
            float totalDur = Mathf.Max(4.8f, requiredHoldSeconds);
            BoardingProgress = Mathf.Clamp01(BoardingProgress + Time.deltaTime / totalDur);

            if (plannedAlightCount > 0 && alreadyAlighted < plannedAlightCount && BoardingProgress < 0.48f)
            {
                alightSpawnTimer -= Time.deltaTime;
                if (alightSpawnTimer <= 0f)
                {
                    alightSpawnTimer = 0.28f;
                    alreadyAlighted++;
                    if (cabin != null && doorSys != null)
                    {
                        cabin.DecrementOnboardOne();
                        vehicle.PulseBoardingSpring(0.55f);
                        // Spawn a real 3D walking commuter stepping out of the open door onto the Bus Station platform!
                        Vector3 doorPt = doorSys.GetDoorWorldPoint();
                        Vector3 platformDest = transform.TransformPoint(new Vector3(-2.6f, 0.42f, Random.Range(-7.5f, 7.5f)));
                        cabin.SpawnTemporaryWalkingCommuter(doorPt, platformDest, destroyAtDest: true);
                    }
                }
            }

            // PHASE 2 (32% -> 100%): Waiting station commuters walk IN up to strict 44/44 seat cap!
            if (BoardingProgress >= 0.30f && !alightingTriggered)
            {
                alightingTriggered = true;
                if (waitingCommuters != null && doorSys != null)
                {
                    Vector3 doorWorld = doorSys.GetDoorWorldPoint();
                    for (int i = 0; i < waitingCommuters.Length; i++)
                    {
                        if (waitingCommuters[i] != null && waitingCommuters[i].gameObject.activeSelf)
                        {
                            waitingCommuters[i].BeginBoardingToDoor(doorWorld);
                        }
                    }
                }
            }

            // Animate Station Luggage Helper carrying 3D suitcases from station trolley straight into open Bus Luggage Bay!
            AnimateStationLuggageHelper(doorSys);

            if (BoardingProgress >= 1f)
            {
                // Reconcile final exact passenger count strictly <= 44!
                if (cabin != null)
                {
                    int remainingAlight = Mathf.Max(0, plannedAlightCount - alreadyAlighted);
                    int targetOnboard = Mathf.Clamp(cabin.CurrentOnboardCount - remainingAlight + Mathf.Max(0, plannedBoardCount - 3), 0, cabin.MaxSeatCapacity);
                    // Ensure at least planned fill up to 44
                    int expected = Mathf.Clamp(cabin.CurrentOnboardCount + Mathf.Max(1, plannedBoardCount / 2), 0, cabin.MaxSeatCapacity);
                    cabin.SetOnboardCount(Mathf.Min(cabin.MaxSeatCapacity, Mathf.Max(targetOnboard, expected)));
                }
                ReadyForDoorClose = true;
                doorPromptCooldown = 0f;
                KenyaStreetAudio.Instance?.PlayPickupBlip();
            }
        }

        private void AnimateStationLuggageHelper(KenyaVehicleDoorAndWipers doorSys)
        {
            if (luggageHelper == null || doorSys == null) return;
            helperAnimT = Mathf.Clamp01(helperAnimT + Time.deltaTime * 0.32f);
            Vector3 bayWorld = doorSys.GetLuggageBayWorldPoint();
            Vector3 bayLocal = transform.InverseTransformPoint(bayWorld);
            bayLocal.y = helperHomeLocal.y;

            if (helperAnimT < 0.55f)
            {
                // Walk from luggage trolley TO open bus luggage bay carrying suitcases!
                float f = helperAnimT / 0.55f;
                Vector3 pos = Vector3.Lerp(helperHomeLocal, bayLocal - new Vector3(0.85f, 0f, 0f), f);
                luggageHelper.localPosition = pos;
                Vector3 lookDir = (bayLocal - helperHomeLocal);
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f) luggageHelper.localRotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

                if (luggageProp != null)
                {
                    luggageProp.localPosition = pos + luggageHelper.localRotation * new Vector3(0f, 0.72f, 0.52f);
                }
            }
            else
            {
                // Stash suitcases neatly inside open bus luggage compartment & return to trolley!
                if (!luggageLoaded)
                {
                    luggageLoaded = true;
                    if (luggageProp != null) luggageProp.gameObject.SetActive(false);
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    StreetGameLoop.Instance?.hud?.ShowToast("STATION HELPER LOADED PASSENGER LUGGAGE INTO BUS BAY!");
                }
                float f = (helperAnimT - 0.55f) / 0.45f;
                Vector3 pos = Vector3.Lerp(bayLocal - new Vector3(0.85f, 0f, 0f), helperHomeLocal, f);
                luggageHelper.localPosition = pos;
                Vector3 backDir = (helperHomeLocal - bayLocal);
                backDir.y = 0f;
                if (backDir.sqrMagnitude > 0.01f) luggageHelper.localRotation = Quaternion.LookRotation(backDir.normalized, Vector3.up);
            }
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

        private void UpdateVisualTint()
        {
            if (floorPadRenderer == null || padMpb == null) return;
            Color padColor = IsCompleted
                ? Palette.UiAccentGreen
                : (IsCurrentActive ? Palette.StageZoneAccent : new Color(0.32f, 0.36f, 0.42f, 1f));
            Color emission = IsCurrentActive && !IsCompleted ? padColor * 1.15f : Color.black;

            floorPadRenderer.GetPropertyBlock(padMpb);
            padMpb.SetColor(BaseColorId, padColor);
            padMpb.SetColor(EmissionColorId, emission);
            floorPadRenderer.SetPropertyBlock(padMpb);
        }
    }
}
