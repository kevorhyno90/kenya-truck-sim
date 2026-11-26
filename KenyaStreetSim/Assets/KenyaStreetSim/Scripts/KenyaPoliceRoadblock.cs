using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan Police Highway Roadblock Inspection System:
    /// - Movable Red/White boom barrier + STOP POLICE CHECK sign + traffic cones + sculpted KCP patrol pickup
    /// - 2 Real 49-bone Rigged Uniformed Kenyan Police Officers (Royal Navy uniform + neon-lime traffic vest + peaked cap!)
    /// - Automatically relaxes rigged T-pose into natural guard stance, walks ALL THE WAY AROUND the player's bus
    ///   with smooth skeletal leg/arm stride, waves driver through, and raises the boom barrier!
    /// </summary>
    public class KenyaPoliceRoadblock : MonoBehaviour
    {
        public string checkpointName = "KENYA POLICE HIGHWAY CHECK";
        public Transform boomBarrierPivot;
        public Transform inspectorOfficer;
        public bool officerUsesSkeletalRig;
        public Transform officerLeftArm;
        public Transform officerRightArm;
        public Transform officerRightForeArm;
        public Transform officerLeftLeg;
        public Transform officerLeftShin;
        public Transform officerRightLeg;
        public Transform officerRightShin;
        public Renderer beaconLightRenderer;

        // Guard officer #2 static arm relaxation
        public Transform guardLeftArm;
        public Transform guardRightArm;
        public Transform guardRoot;

        private enum CheckState { IdleWaiting, PromptSlowDown, InspectingWalkAround, ClearedWaveThrough }
        private CheckState state = CheckState.IdleWaiting;

        private Vector3 officerHomePos;
        private Quaternion officerHomeRot;
        private Vector3[] walkWaypoints;
        private int currentWp;
        private float waveTimer;
        private float barrierAngle;
        private float walkCycle;
        private float cooldownTimer;
        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Quaternion restArmL, restArmR, restForeR, restLegL, restShinL, restLegR, restShinR;
        private Quaternion restGuardArmL, restGuardArmR;
        private bool cachedRest;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            if (inspectorOfficer != null)
            {
                officerHomePos = inspectorOfficer.position;
                officerHomeRot = inspectorOfficer.rotation;
            }
            CacheRestPose();
        }

        private void Start()
        {
            CacheRestPose();
            RelaxOfficerIdlePose();
            RelaxGuardPose();
        }

        private void CacheRestPose()
        {
            if (cachedRest) return;
            cachedRest = true;
            if (officerLeftArm != null) restArmL = officerLeftArm.localRotation;
            if (officerRightArm != null) restArmR = officerRightArm.localRotation;
            if (officerRightForeArm != null) restForeR = officerRightForeArm.localRotation;
            if (officerLeftLeg != null) restLegL = officerLeftLeg.localRotation;
            if (officerLeftShin != null) restShinL = officerLeftShin.localRotation;
            if (officerRightLeg != null) restLegR = officerRightLeg.localRotation;
            if (officerRightShin != null) restShinR = officerRightShin.localRotation;
            if (guardLeftArm != null) restGuardArmL = guardLeftArm.localRotation;
            if (guardRightArm != null) restGuardArmR = guardRightArm.localRotation;
        }

        private void RelaxGuardPose()
        {
            if (!officerUsesSkeletalRig || guardRoot == null) return;
            ApplyWorldDelta(guardRoot, guardLeftArm, restGuardArmL, 83f, -4f, 0f);
            ApplyWorldDelta(guardRoot, guardRightArm, restGuardArmR, -83f, -4f, 0f);
        }

        private void RelaxOfficerIdlePose()
        {
            if (!officerUsesSkeletalRig || inspectorOfficer == null) return;
            ApplyWorldDelta(inspectorOfficer, officerLeftArm, restArmL, 83f, -4f, 0f);
            ApplyWorldDelta(inspectorOfficer, officerRightArm, restArmR, -83f, -4f, 0f);
            ApplyWorldDelta(inspectorOfficer, officerRightForeArm, restForeR, 0f, -12f, 0f);
            ApplyWorldDelta(inspectorOfficer, officerLeftLeg, restLegL, 0f, 0f, 0f);
            ApplyWorldDelta(inspectorOfficer, officerLeftShin, restShinL, 0f, 0f, 0f);
            ApplyWorldDelta(inspectorOfficer, officerRightLeg, restLegR, 0f, 0f, 0f);
            ApplyWorldDelta(inspectorOfficer, officerRightShin, restShinR, 0f, 0f, 0f);
        }

        private void Update()
        {
            if (beaconLightRenderer != null && mpb != null)
            {
                bool pulse = Mathf.Sin(Time.time * 7f) > 0f;
                beaconLightRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColorId, pulse ? new Color(0.15f, 0.55f, 1f) * 3.8f : new Color(0.95f, 0.15f, 0.15f) * 3.8f);
                beaconLightRenderer.SetPropertyBlock(mpb);
            }

            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
                if (cooldownTimer <= 0f) state = CheckState.IdleWaiting;
            }

            var loop = StreetGameLoop.Instance;
            var veh = (loop != null && loop.State == StreetGameLoop.RunState.Running) ? loop.ActiveVehicle : null;
            float dist = veh != null ? Vector3.Distance(transform.position, veh.transform.position) : 999f;

            float targetBarrier = (state == CheckState.ClearedWaveThrough) ? -76f : 0f;
            barrierAngle = Mathf.MoveTowards(barrierAngle, targetBarrier, Time.deltaTime * 68f);
            if (boomBarrierPivot != null)
            {
                boomBarrierPivot.localRotation = Quaternion.Euler(0f, 0f, barrierAngle);
            }

            if (veh == null) return;

            switch (state)
            {
                case CheckState.IdleWaiting:
                    RelaxOfficerIdlePose();
                    if (dist < 28f)
                    {
                        if (veh.jobRole == KenyaStreetVehicle.VehicleJobRole.PolicePatrol)
                        {
                            state = CheckState.ClearedWaveThrough;
                            waveTimer = 0f;
                            KenyaStreetAudio.Instance?.PlayPickupBlip();
                            loop.hud?.ShowToast($"{checkpointName} — POLICE UNIT ON DUTY, SALUTE! BARRIER OPEN");
                        }
                        else
                        {
                            state = CheckState.PromptSlowDown;
                            loop.hud?.ShowToast($"{checkpointName} — SLOW DOWN FOR ROUTINE WALK-AROUND CHECK");
                        }
                    }
                    break;

                case CheckState.PromptSlowDown:
                    AnimateOfficerWave(1.0f);
                    if (dist > 45f) state = CheckState.IdleWaiting;
                    else if (dist < 17f && veh.SpeedKmh < 14f) BeginWalkAroundInspection(veh);
                    break;

                case CheckState.InspectingWalkAround:
                    UpdateWalkAround(veh);
                    break;

                case CheckState.ClearedWaveThrough:
                    waveTimer += Time.deltaTime;
                    AnimateOfficerWave(2.0f);
                    if (dist > 34f || waveTimer > 12f)
                    {
                        cooldownTimer = 18f;
                        if (dist > 34f) state = CheckState.IdleWaiting;
                    }
                    break;
            }
        }

        private void BeginWalkAroundInspection(KenyaStreetVehicle veh)
        {
            state = CheckState.InspectingWalkAround;
            currentWp = 0;

            Transform vt = veh.transform;
            float halfW = veh.isCoach ? 2.15f : 1.75f;
            float halfL = veh.isCoach ? 6.6f : (veh.plateNumber == "KCP 380D" ? 3.2f : 4.8f);
            float y = officerHomePos.y;

            Vector3 pFrontLeft  = vt.position + vt.forward * (halfL + 0.8f) - vt.right * halfW; pFrontLeft.y = y;
            Vector3 pFrontRight = vt.position + vt.forward * (halfL + 0.8f) + vt.right * halfW; pFrontRight.y = y;
            Vector3 pRearRight  = vt.position - vt.forward * (halfL + 0.8f) + vt.right * halfW; pRearRight.y = y;
            Vector3 pRearLeft   = vt.position - vt.forward * (halfL + 0.8f) - vt.right * halfW; pRearLeft.y = y;
            Vector3 pDriverDoor = vt.position + vt.forward * (halfL * 0.4f) + vt.right * (halfW + 0.2f); pDriverDoor.y = y;

            walkWaypoints = new[] { pFrontLeft, pFrontRight, pRearRight, pRearLeft, pDriverDoor, officerHomePos };
            StreetGameLoop.Instance?.hud?.ShowToast("KENYA POLICE INSPECTING VEHICLE — PLEASE HOLD A MOMENT...");
        }

        private void UpdateWalkAround(KenyaStreetVehicle veh)
        {
            if (inspectorOfficer == null || walkWaypoints == null || currentWp >= walkWaypoints.Length)
            {
                FinishInspection();
                return;
            }

            if (Vector3.Distance(transform.position, veh.transform.position) > 32f)
            {
                inspectorOfficer.SetPositionAndRotation(officerHomePos, officerHomeRot);
                FinishInspection();
                return;
            }

            Vector3 target = walkWaypoints[currentWp];
            Vector3 to = target - inspectorOfficer.position;
            to.y = 0f;
            if (to.magnitude < 0.45f)
            {
                currentWp++;
                if (currentWp >= walkWaypoints.Length)
                {
                    inspectorOfficer.rotation = officerHomeRot;
                    FinishInspection();
                }
                return;
            }

            float speed = 3.1f;
            inspectorOfficer.position += to.normalized * (speed * Time.deltaTime);
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            inspectorOfficer.rotation = Quaternion.Slerp(inspectorOfficer.rotation, look, Time.deltaTime * 8f);

            walkCycle += Time.deltaTime * 9.0f;
            float s = Mathf.Sin(walkCycle);
            float legSwing = s * 28f;

            if (officerUsesSkeletalRig)
            {
                ApplyWorldDelta(inspectorOfficer, officerLeftArm, restArmL, 74f, -legSwing * 0.65f, 0f);
                ApplyWorldDelta(inspectorOfficer, officerRightArm, restArmR, -74f, legSwing * 0.65f, 0f);
                ApplyWorldDelta(inspectorOfficer, officerRightForeArm, restForeR, 0f, -16f, 0f);
                ApplyWorldDelta(inspectorOfficer, officerLeftLeg, restLegL, 0f, legSwing, 0f);
                ApplyWorldDelta(inspectorOfficer, officerRightLeg, restLegR, 0f, -legSwing, 0f);
                ApplyWorldDelta(inspectorOfficer, officerLeftShin, restShinL, 0f, Mathf.Max(0f, -s) * 30f, 0f);
                ApplyWorldDelta(inspectorOfficer, officerRightShin, restShinR, 0f, Mathf.Max(0f, s) * 30f, 0f);
            }
            else
            {
                if (officerLeftLeg != null) officerLeftLeg.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                if (officerRightLeg != null) officerRightLeg.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                if (officerRightArm != null) officerRightArm.localRotation = Quaternion.Euler(-legSwing * 0.6f, 0f, 0f);
            }
        }

        private void FinishInspection()
        {
            state = CheckState.ClearedWaveThrough;
            waveTimer = 0f;
            RelaxOfficerIdlePose();
            KenyaStreetAudio.Instance?.PlayPickupBlip();
            StreetGameLoop.Instance?.hud?.ShowToast("ALL CLEAR — SAFARI NJEMA! BARRIER RAISED, PROCEED");
        }

        private void AnimateOfficerWave(float speed)
        {
            if (officerRightArm == null) return;
            float wave = Mathf.Sin(Time.time * 6.5f * speed) * 22f;
            if (officerUsesSkeletalRig && inspectorOfficer != null)
            {
                ApplyWorldDelta(inspectorOfficer, officerLeftArm, restArmL, 76f, -4f, 0f);
                ApplyWorldDelta(inspectorOfficer, officerRightArm, restArmR, 40f + wave, -16f, 0f);
                ApplyWorldDelta(inspectorOfficer, officerRightForeArm, restForeR, 0f, -34f, 0f);
            }
            else
            {
                officerRightArm.localRotation = Quaternion.Euler(-135f + wave, 0f, 18f);
            }
        }

        private static void ApplyWorldDelta(Transform root, Transform bone, Quaternion restLocal, float rollZ, float pitchX, float yawY)
        {
            if (root == null || bone == null || bone.parent == null) return;
            Quaternion charDelta = Quaternion.Euler(pitchX, yawY, rollZ);
            Quaternion worldDelta = root.rotation * charDelta * Quaternion.Inverse(root.rotation);
            Quaternion parentWorld = bone.parent.rotation;
            bone.localRotation = Quaternion.Inverse(parentWorld) * worldDelta * parentWorld * restLocal;
        }
    }
}
