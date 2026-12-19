using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Living Kenyan pedestrian AI supporting BOTH real rigged 3D SkinnedMesh characters
    /// (Quaternius / Mixamo GLB/FBX armatures) and fallback articulated characters.
    /// Automatically brings T-posed rigged humans into natural relaxed stance, smooth walking stride,
    /// terminal waiting idle + head look, vehicle yielding, and boarding celebration!
    /// </summary>
    public class KenyaPedestrianAI : MonoBehaviour
    {
        public enum BehaviorMode { SidewalkPatrol, ZebraCrossing, BusStageWaiter, StationTalking, StationStroller }

        [Header("Behavior")]
        public BehaviorMode mode = BehaviorMode.SidewalkPatrol;
        public Vector3 pointA;
        public Vector3 pointB;
        public float walkSpeed = 1.45f;
        public StreetTrafficLight crossingLight;
        public int stageIndex = -1;

        [Header("Articulated / Rigged Bones")]
        public bool useSkeletalRig;
        public Transform bodyPivot;
        public Transform torsoBone;
        public Transform headBone;
        public Transform leftArm;
        public Transform leftForeArm;
        public Transform rightArm;
        public Transform rightForeArm;
        public Transform leftLeg;
        public Transform leftLowerLeg;
        public Transform rightLeg;
        public Transform rightLowerLeg;

        private bool goingToB = true;
        private float walkCyclePhase;
        private float idlePhase;
        private float baseBodyY;
        private bool boarded;
        private bool walkingToDoor;
        private Vector3 doorTargetPos;
        private float walkStartY;
        private float walkStartDistXZ = 1f;
        private Vector3 initialHomePos;
        private Quaternion initialHomeRot;
        private float celebrateTimer;
        private float teloletWaveTimer;

        // Station Luggage & Parcel Loader override states (controlled cleanly by BusStageZone!)
        private bool loaderOverrideActive;
        private bool loaderWalking;
        private bool loaderCarrying;
        private bool loaderHandRaised;

        // Bus Washer override states & living station stroll/alight states
        private bool washerOverride;
        private bool washerWalking;
        private bool washerScrubbing;
        private float washerScrubPhase;
        private float strollPauseTimer;
        private bool walkingCountsAsBoarding = true;
        private bool climbingBusStairs;
        private float stairClimbT;
        private Vector3 stairStartWorld;
        private float personCadenceMult = 1.0f;
        private float personArmAsym = 1.0f;

        // Cached bone rest local rotations so Blender/glTF rigs animate cleanly regardless of bone roll
        private Quaternion restTorso, restHead;
        private Quaternion restArmL, restForeL, restArmR, restForeR;
        private Quaternion restLegL, restShinL, restLegR, restShinR;
        private bool cachedRest;
        private SkinnedMeshRenderer cachedSmr;

        private void Start()
        {
            initialHomePos = transform.position;
            initialHomeRot = transform.rotation;
            walkCyclePhase = Random.Range(0f, Mathf.PI * 2f);
            idlePhase = Random.Range(0f, Mathf.PI * 2f);
            personCadenceMult = Random.Range(0.84f, 1.18f);
            personArmAsym = Random.Range(0.76f, 1.24f);
            cachedSmr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            // Upgrade regular station & street humans with authentic Kenyan Kitenge / Dera / Denim / Khaki styles!
            bool isUniformed = name.Contains("Manager") || name.Contains("Washer") || name.Contains("Police") || name.Contains("Driver") || name.Contains("Security");
            if (!isUniformed && !name.Contains("Uniform"))
            {
                EnaKenyaHumanRealism.ApplyKenyanStyle(gameObject, Mathf.Abs(name.GetHashCode()), isDriver: false, keepUniform: false);
            }
            if (bodyPivot != null)
            {
                baseBodyY = bodyPivot.localPosition.y;
            }
            CacheRestPose();
            // Apply initial idle pose on frame 0 so no character ever renders in T-pose!
            AnimateIdle(instant: true);
        }

        private void CacheRestPose()
        {
            if (cachedRest) return;
            cachedRest = true;
            if (torsoBone != null) restTorso = torsoBone.localRotation;
            if (headBone != null) restHead = headBone.localRotation;
            if (leftArm != null) restArmL = leftArm.localRotation;
            if (leftForeArm != null) restForeL = leftForeArm.localRotation;
            if (rightArm != null) restArmR = rightArm.localRotation;
            if (rightForeArm != null) restForeR = rightForeArm.localRotation;
            if (leftLeg != null) restLegL = leftLeg.localRotation;
            if (leftLowerLeg != null) restShinL = leftLowerLeg.localRotation;
            if (rightLeg != null) restLegR = rightLeg.localRotation;
            if (rightLowerLeg != null) restShinR = rightLowerLeg.localRotation;
        }

        public void BeginBoardingToDoor(Vector3 doorWorldPos) => BeginWalkingToPoint(doorWorldPos, countAsBoarding: true);

        public void BeginWalkingToPoint(Vector3 worldPos, bool countAsBoarding)
        {
            if (boarded && countAsBoarding) return;
            if (!gameObject.activeSelf) return;
            boarded = false;
            walkingCountsAsBoarding = countAsBoarding;
            doorTargetPos = worldPos;
            walkStartY = transform.position.y;
            float dx = worldPos.x - transform.position.x;
            float dz = worldPos.z - transform.position.z;
            walkStartDistXZ = Mathf.Max(0.25f, Mathf.Sqrt(dx * dx + dz * dz));
            walkingToDoor = true;
        }

        public void SetWasherState(bool active, bool walking, bool scrubbing, float scrubPhase)
        {
            washerOverride = active;
            washerWalking = walking;
            washerScrubbing = scrubbing;
            washerScrubPhase = scrubPhase;
        }

        public static void BindSkeletalBones(GameObject root, KenyaPedestrianAI ai)
        {
            if (root == null || ai == null) return;
            ai.useSkeletalRig = true;
            var vis = root.transform.Find("DriverVisual") ?? (root.transform.childCount > 0 ? root.transform.GetChild(0) : root.transform);
            ai.bodyPivot = vis;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                switch (t.name)
                {
                    case "Torso": ai.torsoBone = t; continue;
                    case "Head": ai.headBone = t; continue;
                    case "UpperArm.L": ai.leftArm = t; continue;
                    case "LowerArm.L": ai.leftForeArm = t; continue;
                    case "UpperArm.R": ai.rightArm = t; continue;
                    case "LowerArm.R": ai.rightForeArm = t; continue;
                    case "UpperLeg.L": ai.leftLeg = t; continue;
                    case "LowerLeg.L": ai.leftLowerLeg = t; continue;
                    case "UpperLeg.R": ai.rightLeg = t; continue;
                    case "LowerLeg.R": ai.rightLowerLeg = t; continue;
                }
                string n = t.name.ToLowerInvariant();
                bool isL = n.Contains(".l") || n.Contains("_l") || n.Contains("left");
                bool isR = n.Contains(".r") || n.Contains("_r") || n.Contains("right");
                if (ai.torsoBone == null && (n.Contains("spine") || n.Contains("chest") || n.Contains("torso"))) ai.torsoBone = t;
                else if (ai.headBone == null && n.Contains("head")) ai.headBone = t;
                else if (isL && ai.leftArm == null && (n.Contains("upperarm") || (n.Contains("arm") && !n.Contains("fore") && !n.Contains("lower")))) ai.leftArm = t;
                else if (isL && ai.leftForeArm == null && (n.Contains("forearm") || n.Contains("lowerarm"))) ai.leftForeArm = t;
                else if (isR && ai.rightArm == null && (n.Contains("upperarm") || (n.Contains("arm") && !n.Contains("fore") && !n.Contains("lower")))) ai.rightArm = t;
                else if (isR && ai.rightForeArm == null && (n.Contains("forearm") || n.Contains("lowerarm"))) ai.rightForeArm = t;
                else if (isL && ai.leftLeg == null && (n.Contains("upleg") || n.Contains("thigh") || n.Contains("upperleg"))) ai.leftLeg = t;
                else if (isL && ai.leftLowerLeg == null && (n.Contains("shin") || n.Contains("calf") || n.Contains("lowerleg"))) ai.leftLowerLeg = t;
                else if (isR && ai.rightLeg == null && (n.Contains("upleg") || n.Contains("thigh") || n.Contains("upperleg"))) ai.rightLeg = t;
                else if (isR && ai.rightLowerLeg == null && (n.Contains("shin") || n.Contains("calf") || n.Contains("lowerleg"))) ai.rightLowerLeg = t;
            }
            ai.cachedRest = false;
            ai.CacheRestPose();
        }

        public void TriggerTeloletWave()
        {
            if (boarded || walkingToDoor) return;
            teloletWaveTimer = 2.6f;
        }

        public void TriggerBoardCelebration()
        {
            if (boarded) return;
            boarded = true;
            walkingToDoor = false;
            celebrateTimer = 0.75f;
        }

        public void SetLoaderState(bool active, bool walking, bool carrying, bool raiseHandAllClear)
        {
            loaderOverrideActive = active;
            loaderWalking = walking;
            loaderCarrying = carrying;
            loaderHandRaised = raiseHandAllClear;
        }

        public void ResetCommuter()
        {
            boarded = false;
            walkingToDoor = false;
            loaderOverrideActive = false;
            loaderWalking = false;
            loaderCarrying = false;
            loaderHandRaised = false;
            celebrateTimer = 0f;
            gameObject.SetActive(true);
            transform.localScale = Vector3.one;
            if (cachedRest)
            {
                transform.SetPositionAndRotation(initialHomePos, initialHomeRot);
                AnimateIdle(instant: true);
            }
        }

        private void Update()
        {
            // Zero-CPU sleep when distant pedestrian renderer is culled (> 80m away from player coach!)
            if (cachedSmr != null && !cachedSmr.enabled && !loaderOverrideActive && !washerOverride && !walkingToDoor) return;

            // Dedicated Station Bus Washer animation (walking to bus or vigorously scrubbing flank with brush!)
            if (washerOverride)
            {
                if (washerWalking) AnimateWalk();
                else if (washerScrubbing) AnimateWasherScrub();
                else AnimateIdle(instant: false);
                return;
            }

            // Dedicated Station Luggage & Parcel Loader animation (walking with bags/parcels OR raising hand high when done!)
            if (loaderOverrideActive)
            {
                AnimateLoaderPose();
                return;
            }
            if (boarded)
            {
                celebrateTimer -= Time.deltaTime;
                float jump = Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.16f;
                if (bodyPivot != null)
                {
                    var lp = bodyPivot.localPosition;
                    lp.y = baseBodyY + jump;
                    bodyPivot.localPosition = lp;
                }
                if (useSkeletalRig)
                {
                    ApplyWorldBoneDelta(leftArm, restArmL, -52f, 0f, 0f);
                    ApplyWorldBoneDelta(rightArm, restArmR, 52f, 0f, 0f);
                }
                else
                {
                    if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-140f, 0f, 12f);
                    if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-140f, 0f, -12f);
                }
                if (celebrateTimer <= 0f)
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            // Waiting 3D Kenyan passenger actively walking to the open bus door AND climbing visibly UP the red-carpeted stairs into the cabin!
            if (walkingToDoor)
            {
                if (climbingBusStairs)
                {
                    stairClimbT += Time.deltaTime * 0.85f;
                    var busTr = EnaCoachKenyaMapBridge.Instance?.bus != null ? EnaCoachKenyaMapBridge.Instance.bus.transform : null;
                    if (busTr != null)
                    {
                        // Climb smoothly inside open left entry stairwell from tarmac step -> upper red carpet aisle!
                        Vector3 insideStepTop = busTr.TransformPoint(new Vector3(-0.72f, 1.56f, 4.92f));
                        float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stairClimbT));
                        Vector3 p = Vector3.Lerp(stairStartWorld, insideStepTop, s);
                        // Discrete 4-step natural foot lift curve
                        p.y += Mathf.Abs(Mathf.Sin(s * Mathf.PI * 4f)) * 0.045f;
                        transform.position = p;
                        Vector3 inDir = insideStepTop - stairStartWorld; inDir.y = 0f;
                        if (inDir.sqrMagnitude > 0.01f)
                            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(inDir.normalized, Vector3.up), Time.deltaTime * 10f);
                    }
                    AnimateWalk();
                    if (stairClimbT >= 1.0f)
                    {
                        climbingBusStairs = false;
                        walkingToDoor = false;
                        boarded = true;
                        gameObject.SetActive(false);
                        KenyaStreetAudio.Instance?.PlayPickupBlip();
                        EnaCoachPassengerCrew.Instance?.BoardOnePassenger();
                        var activeBus = StreetGameLoop.Instance?.ActiveVehicle;
                        var cabin = activeBus != null ? activeBus.GetComponent<KenyaBusPassengerCabin>() : null;
                        cabin?.IncrementOnboardOne();
                    }
                    return;
                }

                Vector3 toDoor = doorTargetPos - transform.position;
                toDoor.y = 0f;
                float dDoor = toDoor.magnitude;
                if (dDoor < 0.72f)
                {
                    if (!walkingCountsAsBoarding)
                    {
                        walkingToDoor = false;
                        Vector3 landed = transform.position;
                        landed.y = doorTargetPos.y;
                        transform.position = landed;
                        walkingCountsAsBoarding = true;
                        AnimateIdle(instant: false);
                        return;
                    }
                    // Enter stairwell climb phase instead of disappearing outside the door!
                    climbingBusStairs = true;
                    stairClimbT = 0f;
                    stairStartWorld = transform.position;
                    return;
                }
                Vector3 stepDir = toDoor.normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(stepDir, Vector3.up), Time.deltaTime * 9f);
                Vector3 nextPos = transform.position + stepDir * (Mathf.Max(1.45f, walkSpeed * personCadenceMult * 1.12f) * Time.deltaTime);
                float remXZ = Vector2.Distance(new Vector2(nextPos.x, nextPos.z), new Vector2(doorTargetPos.x, doorTargetPos.z));
                float tY = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(remXZ / Mathf.Max(0.25f, walkStartDistXZ)));
                nextPos.y = Mathf.Lerp(walkStartY, doorTargetPos.y, tY);
                transform.position = nextPos;
                AnimateWalk();
                return;
            }

            // Excited BUSSID Telolet wave when player blasts musical air horn nearby!
            if (teloletWaveTimer > 0f)
            {
                teloletWaveTimer -= Time.deltaTime;
                var veh = StreetGameLoop.Instance != null
                    ? StreetGameLoop.Instance.ActiveVehicle
                    : RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
                if (veh != null)
                {
                    Vector3 lookBus = veh.transform.position - transform.position;
                    lookBus.y = 0f;
                    if (lookBus.sqrMagnitude > 0.25f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookBus.normalized, Vector3.up), Time.deltaTime * 7f);
                }
                float w = Mathf.Sin(Time.time * 10f) * 26f;
                if (useSkeletalRig)
                {
                    ApplyWorldBoneDelta(leftArm, restArmL, 76f, -4f, 0f);
                    ApplyWorldBoneDelta(rightArm, restArmR, 42f + w, -18f, 0f);
                    ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -32f, 0f);
                }
                else if (rightArm != null)
                {
                    rightArm.localRotation = Quaternion.Euler(-145f + w, 0f, -12f);
                }
                return;
            }

            if (mode == BehaviorMode.BusStageWaiter)
            {
                AnimateIdle(instant: false);
                return;
            }
            if (mode == BehaviorMode.StationTalking)
            {
                AnimateTalking();
                return;
            }
            if (mode == BehaviorMode.StationStroller && strollPauseTimer > 0f)
            {
                strollPauseTimer -= Time.deltaTime;
                AnimateIdle(instant: false);
                return;
            }

            Vector3 target = goingToB ? pointB : pointA;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 0.35f)
            {
                goingToB = !goingToB;
                if (mode == BehaviorMode.StationStroller)
                {
                    strollPauseTimer = Random.Range(3.0f, 5.5f);
                    AnimateIdle(instant: false);
                    return;
                }
                target = goingToB ? pointB : pointA;
                toTarget = target - transform.position;
                toTarget.y = 0f;
            }

            Vector3 dir = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : transform.forward;
            bool shouldWait = false;

            if (mode == BehaviorMode.ZebraCrossing)
            {
                bool onRoad = Mathf.Abs(transform.position.x) < 6.4f;
                if (!onRoad && crossingLight != null && crossingLight.IsMainBoulevardGreen)
                {
                    shouldWait = true;
                }
                if (!shouldWait && IsVehicleNearAhead(dir))
                {
                    shouldWait = true;
                }
            }
            else if (mode == BehaviorMode.StationStroller || mode == BehaviorMode.SidewalkPatrol)
            {
                if (IsVehicleNearAhead(dir)) shouldWait = true;
            }

            if (shouldWait)
            {
                AnimateIdle(instant: false);
                return;
            }

            Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Time.deltaTime * 8f);
            transform.position += dir * (walkSpeed * Time.deltaTime);

            AnimateWalk();
        }

        private bool IsVehicleNearAhead(Vector3 dir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            if (Physics.SphereCast(origin, 0.45f, dir, out RaycastHit hit, 3.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<KenyaStreetVehicle>() != null ||
                    hit.collider.GetComponentInParent<MarcopoloBusController>() != null ||
                    hit.collider.GetComponentInParent<KenyaTrafficVehicle>() != null ||
                    hit.collider.GetComponentInParent<KenyaSplineTraffic>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private void AnimateWalk()
        {
            walkCyclePhase += Time.deltaTime * walkSpeed * 4.8f * personCadenceMult;
            float s = Mathf.Sin(walkCyclePhase);
            float c = Mathf.Cos(walkCyclePhase * 0.5f);
            float swing = s * 28f;
            float bob = Mathf.Abs(s) * 0.036f;

            if (useSkeletalRig)
            {
                float kneeL = Mathf.Max(0f, -s) * 34f;
                float kneeR = Mathf.Max(0f,  s) * 34f;
                float torsoYaw = s * 5.2f;

                ApplyWorldBoneDelta(torsoBone, restTorso, s * 1.4f, 3.5f, torsoYaw);
                ApplyWorldBoneDelta(headBone, restHead, c * 1.6f, 0f, -torsoYaw * 0.55f + c * 4.2f);

                // Drop T-pose arms naturally along sides with organic per-person asymmetric swing
                ApplyWorldBoneDelta(leftArm, restArmL,  79f, -swing * 0.58f * personArmAsym, 0f);
                ApplyWorldBoneDelta(rightArm, restArmR, -79f,  swing * 0.62f * (2f - personArmAsym), 0f);
                ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -20f - Mathf.Max(0f, -s) * 16f, 0f);
                ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -20f - Mathf.Max(0f,  s) * 16f, 0f);

                ApplyWorldBoneDelta(leftLeg, restLegL,  0f,  swing, 0f);
                ApplyWorldBoneDelta(rightLeg, restLegR, 0f, -swing, 0f);
                ApplyWorldBoneDelta(leftLowerLeg, restShinL,  0f, kneeL, 0f);
                ApplyWorldBoneDelta(rightLowerLeg, restShinR, 0f, kneeR, 0f);
            }
            else
            {
                if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-swing * 0.75f, 0f, 0f);
                if (rightArm != null) rightArm.localRotation = Quaternion.Euler(swing * 0.75f, 0f, 0f);
            }

            if (bodyPivot != null)
            {
                var lp = bodyPivot.localPosition;
                lp.y = baseBodyY + bob;
                bodyPivot.localPosition = lp;
            }
        }

        private void AnimateIdle(bool instant)
        {
            idlePhase += Time.deltaTime * 2.3f;
            float breath = Mathf.Sin(idlePhase) * 0.014f;
            float gentleSway = Mathf.Sin(idlePhase * 0.7f) * 2.5f;
            float headLook = Mathf.Sin(idlePhase * 0.45f) * 12f;

            if (useSkeletalRig)
            {
                ApplyWorldBoneDelta(torsoBone, restTorso, 0f, gentleSway * 0.4f, 0f);
                ApplyWorldBoneDelta(headBone, restHead, 0f, 0f, headLook);

                ApplyWorldBoneDelta(leftArm, restArmL,  81f,  gentleSway, 0f);
                ApplyWorldBoneDelta(rightArm, restArmR, -81f, -gentleSway, 0f);
                ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -14f, 0f);
                ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -14f, 0f);

                ApplyWorldBoneDelta(leftLeg, restLegL,  0f, 0f, 0f);
                ApplyWorldBoneDelta(rightLeg, restLegR, 0f, 0f, 0f);
                ApplyWorldBoneDelta(leftLowerLeg, restShinL,  0f, 0f, 0f);
                ApplyWorldBoneDelta(rightLowerLeg, restShinR, 0f, 0f, 0f);
            }
            else
            {
                float t = instant ? 1f : Time.deltaTime * 6f;
                if (leftLeg != null) leftLeg.localRotation = Quaternion.Slerp(leftLeg.localRotation, Quaternion.identity, t);
                if (rightLeg != null) rightLeg.localRotation = Quaternion.Slerp(rightLeg.localRotation, Quaternion.identity, t);
                if (leftArm != null) leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, Quaternion.Euler(gentleSway, 0f, 4f), t);
                if (rightArm != null) rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, Quaternion.Euler(-gentleSway, 0f, -4f), t);
            }

            if (bodyPivot != null)
            {
                var lp = bodyPivot.localPosition;
                lp.y = baseBodyY + breath;
                bodyPivot.localPosition = lp;
            }
        }

        private void AnimateLoaderPose()
        {
            if (loaderWalking)
            {
                walkCyclePhase += Time.deltaTime * 2.0f * 5.0f;
                float s = Mathf.Sin(walkCyclePhase);
                float swing = s * 28f;
                float bob = Mathf.Abs(s) * 0.04f;
                if (useSkeletalRig)
                {
                    float kneeL = Mathf.Max(0f, -s) * 30f;
                    float kneeR = Mathf.Max(0f,  s) * 30f;
                    ApplyWorldBoneDelta(torsoBone, restTorso, 0f, loaderCarrying ? 8f : 3f, s * 3.5f);
                    ApplyWorldBoneDelta(headBone, restHead, 0f, 0f, 0f);
                    if (loaderCarrying)
                    {
                        // Both arms reaching forward securely cradling suitcase or parcel box!
                        ApplyWorldBoneDelta(leftArm, restArmL,   54f, -54f,  18f);
                        ApplyWorldBoneDelta(rightArm, restArmR, -54f, -54f, -18f);
                        ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -34f, 0f);
                        ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -34f, 0f);
                    }
                    else
                    {
                        ApplyWorldBoneDelta(leftArm, restArmL,  74f, -swing * 0.72f, 0f);
                        ApplyWorldBoneDelta(rightArm, restArmR, -74f,  swing * 0.72f, 0f);
                        ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -18f, 0f);
                        ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -18f, 0f);
                    }
                    ApplyWorldBoneDelta(leftLeg, restLegL,  0f,  swing, 0f);
                    ApplyWorldBoneDelta(rightLeg, restLegR, 0f, -swing, 0f);
                    ApplyWorldBoneDelta(leftLowerLeg, restShinL,  0f, kneeL, 0f);
                    ApplyWorldBoneDelta(rightLowerLeg, restShinR, 0f, kneeR, 0f);
                }
                else
                {
                    if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                    if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                    if (loaderCarrying)
                    {
                        if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-65f, 0f, 12f);
                        if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-65f, 0f, -12f);
                    }
                }
                if (bodyPivot != null)
                {
                    var lp = bodyPivot.localPosition;
                    lp.y = baseBodyY + bob;
                    bodyPivot.localPosition = lp;
                }
                return;
            }

            if (loaderHandRaised)
            {
                // LOADER ALL-CLEAR SIGNAL: Stands clear & RAISES RIGHT HAND HIGH OVERHEAD waving "DONE LOADING!"
                float wave = Mathf.Sin(Time.time * 7.2f) * 15f;
                if (useSkeletalRig)
                {
                    ApplyWorldBoneDelta(torsoBone, restTorso, 0f, -3f, 0f);
                    ApplyWorldBoneDelta(headBone, restHead, 0f, -6f, 0f);
                    // Left arm relaxed down at side; RIGHT ARM RAISED HIGH SKYWARD (+78 deg)!
                    ApplyWorldBoneDelta(leftArm, restArmL,  74f, 0f, 0f);
                    ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -14f, 0f);
                    ApplyWorldBoneDelta(rightArm, restArmR, 76f + wave, -12f, 0f);
                    ApplyWorldBoneDelta(rightForeArm, restForeR, wave * 0.4f, -8f, 0f);
                    ApplyWorldBoneDelta(leftLeg, restLegL,  0f, 0f, 0f);
                    ApplyWorldBoneDelta(rightLeg, restLegR, 0f, 0f, 0f);
                    ApplyWorldBoneDelta(leftLowerLeg, restShinL,  0f, 0f, 0f);
                    ApplyWorldBoneDelta(rightLowerLeg, restShinR, 0f, 0f, 0f);
                }
                else
                {
                    if (leftArm != null) leftArm.localRotation = Quaternion.Euler(0f, 0f, 4f);
                    if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-168f + wave, 0f, -10f);
                    if (leftLeg != null) leftLeg.localRotation = Quaternion.identity;
                    if (rightLeg != null) rightLeg.localRotation = Quaternion.identity;
                }
                return;
            }

            AnimateIdle(instant: false);
        }

        private void AnimateTalking()
        {
            idlePhase += Time.deltaTime * 3.1f;
            float nod = Mathf.Sin(idlePhase * 1.4f) * 9f;
            float yaw = Mathf.Sin(idlePhase * 0.65f) * 8f;
            float gR = Mathf.Sin(idlePhase * 1.15f) * 20f;
            float gL = Mathf.Sin(idlePhase * 0.95f + 1.6f) * 16f;
            if (useSkeletalRig)
            {
                ApplyWorldBoneDelta(torsoBone, restTorso, 0f, 2f, yaw * 0.3f);
                ApplyWorldBoneDelta(headBone, restHead, 0f, nod, yaw);
                ApplyWorldBoneDelta(leftArm, restArmL, 70f, -24f + gL * 0.5f, 10f);
                ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -42f - gL, 0f);
                ApplyWorldBoneDelta(rightArm, restArmR, -68f, -28f + gR * 0.5f, -12f);
                ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -46f - gR, 0f);
                ApplyWorldBoneDelta(leftLeg, restLegL, 0f, 0f, 0f);
                ApplyWorldBoneDelta(rightLeg, restLegR, 0f, 0f, 0f);
            }
            else
            {
                if (rightArm != null) rightArm.localRotation = Quaternion.Euler(-40f + gR, 0f, -12f);
                if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-30f + gL, 0f, 10f);
            }
        }

        private void AnimateWasherScrub()
        {
            float upDown = Mathf.Sin(washerScrubPhase);
            float side = Mathf.Cos(washerScrubPhase * 0.65f);
            if (useSkeletalRig)
            {
                ApplyWorldBoneDelta(torsoBone, restTorso, side * 5f, 8f + upDown * 4f, side * 7f);
                ApplyWorldBoneDelta(headBone, restHead, 0f, -10f + upDown * 5f, side * 4f);
                ApplyWorldBoneDelta(leftArm, restArmL, 58f, -38f - upDown * 12f, 14f);
                ApplyWorldBoneDelta(leftForeArm, restForeL, 0f, -36f, 0f);
                ApplyWorldBoneDelta(rightArm, restArmR, -42f + side * 18f, -72f + upDown * 28f, -14f);
                ApplyWorldBoneDelta(rightForeArm, restForeR, 0f, -28f + upDown * 14f, 0f);
                ApplyWorldBoneDelta(leftLeg, restLegL, 0f, 6f, 0f);
                ApplyWorldBoneDelta(rightLeg, restLegR, 0f, -6f, 0f);
            }
            else if (rightArm != null)
            {
                rightArm.localRotation = Quaternion.Euler(-95f + upDown * 32f, 0f, side * 18f);
            }
        }

        private void ApplyWorldBoneDelta(Transform bone, Quaternion restLocal, float forwardRollDeg, float rightPitchDeg, float upYawDeg)
        {
            if (bone == null || bone.parent == null) return;
            Quaternion restWorld = bone.parent.rotation * restLocal;
            Quaternion deltaWorld = Quaternion.AngleAxis(upYawDeg, transform.up)
                                  * Quaternion.AngleAxis(rightPitchDeg, transform.right)
                                  * Quaternion.AngleAxis(forwardRollDeg, transform.forward);
            bone.localRotation = Quaternion.Inverse(bone.parent.rotation) * (deltaWorld * restWorld);
        }
    }
}
