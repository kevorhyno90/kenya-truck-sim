using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan School Zone & Crossing Guard AI:
    /// - Uniformed hi-vis Kenyan Crossing Guard holds a bright red "STOP • KIDS" lollipop sign!
    /// - When the player's coach approaches, the Crossing Guard steps onto the yellow school crossing,
    ///   raises the STOP sign, and safely escorts 3 real 3D uniformed schoolchildren across to the school gate!
    /// - Stopping cleanly earns a "+KES 300 SAFE SCHOOL STOP" reward; speeding past deducts safety rating!
    /// </summary>
    public class KenyaSchoolCrossingZone : MonoBehaviour
    {
        public string schoolName = "KENYA HIGHLAND PRIMARY SCHOOL";
        public Transform crossingGuard;
        public Transform guardRightArm;
        public Transform[] schoolKids;
        public float roadHalfWidth = 7.5f;

        private enum CrossState { IdleAtCurb, GuardSteppingOut, KidsCrossing, Cooldown }
        private CrossState state = CrossState.IdleAtCurb;

        private Vector3 guardHomeLocal;
        private Quaternion guardHomeRot;
        private Quaternion guardArmRest;
        private Vector3[] kidStartLocals;
        private float stateTimer;
        private bool rewardedThisPass;
        private bool penalizedThisPass;

        private void Start()
        {
            if (crossingGuard != null)
            {
                guardHomeLocal = crossingGuard.localPosition;
                guardHomeRot = crossingGuard.localRotation;
            }
            if (guardRightArm != null) guardArmRest = guardRightArm.localRotation;
            if (schoolKids != null)
            {
                kidStartLocals = new Vector3[schoolKids.Length];
                for (int i = 0; i < schoolKids.Length; i++)
                {
                    if (schoolKids[i] != null) kidStartLocals[i] = schoolKids[i].localPosition;
                }
            }
        }

        private void Update()
        {
            var loop = StreetGameLoop.Instance;
            if (loop == null || loop.State != StreetGameLoop.RunState.Running || loop.ActiveVehicle == null) return;

            var veh = loop.ActiveVehicle;
            float dist = Vector3.Distance(transform.position, veh.transform.position);

            switch (state)
            {
                case CrossState.IdleAtCurb:
                    if (dist < 82f && dist > 14f)
                    {
                        state = CrossState.GuardSteppingOut;
                        stateTimer = 0f;
                        rewardedThisPass = false;
                        penalizedThisPass = false;
                        ResetKidsToStart();
                        loop.hud?.ShowToast($"{schoolName} — SCHOOL CROSSING GUARD ESCORTING UNIFORMED KIDS ACROSS!");
                    }
                    break;

                case CrossState.GuardSteppingOut:
                    stateTimer += Time.deltaTime;
                    if (crossingGuard != null)
                    {
                        Vector3 target = new Vector3(0f, guardHomeLocal.y, guardHomeLocal.z);
                        crossingGuard.localPosition = Vector3.MoveTowards(crossingGuard.localPosition, target, Time.deltaTime * 2.8f);
                        RaiseStopLollipop(true);
                    }
                    if (stateTimer > 1.2f)
                    {
                        state = CrossState.KidsCrossing;
                        stateTimer = 0f;
                    }
                    break;

                case CrossState.KidsCrossing:
                    stateTimer += Time.deltaTime;
                    RaiseStopLollipop(true);

                    // Escort all 3 uniformed schoolchildren safely across the road toward the school gate (+X local!)
                    bool allAcross = true;
                    if (schoolKids != null)
                    {
                        for (int i = 0; i < schoolKids.Length; i++)
                        {
                            var kid = schoolKids[i];
                            if (kid == null) continue;
                            float targetX = roadHalfWidth + 3.2f + i * 0.9f;
                            Vector3 lp = kid.localPosition;
                            if (lp.x < targetX)
                            {
                                allAcross = false;
                                lp.x = Mathf.MoveTowards(lp.x, targetX, Time.deltaTime * 2.4f);
                                // Natural bouncy kid stride bob!
                                lp.y = kidStartLocals[i].y + Mathf.Abs(Mathf.Sin(Time.time * 8.5f + i)) * 0.08f;
                                kid.localPosition = lp;
                                kid.localRotation = Quaternion.Euler(0f, 90f, 0f);
                            }
                        }
                    }

                    // Check player courtesy / safety at the school crossing
                    if (dist < 26f && veh.SpeedKmh < 10f && !rewardedThisPass)
                    {
                        rewardedThisPass = true;
                        loop.AwardBonusKes(300, "SAFE SCHOOL CROSSING");
                        loop.hud?.ShowToast("THANK YOU CAPTAIN! +KES 300 SAFE SCHOOL CROSSING");
                    }
                    else if (dist < 8.5f && veh.SpeedKmh > 28f && !penalizedThisPass)
                    {
                        penalizedThisPass = true;
                        loop.RegisterSafetyViolation(15, "SCHOOL ZONE SPEEDING");
                    }

                    if (allAcross || stateTimer > 8.5f || dist > 85f)
                    {
                        state = CrossState.Cooldown;
                        stateTimer = 18f;
                        if (dist < 40f)
                        {
                            loop.hud?.ShowToast("CHILDREN SAFELY ACROSS — GUARD WAVING YOU THROUGH!");
                        }
                    }
                    break;

                case CrossState.Cooldown:
                    stateTimer -= Time.deltaTime;
                    if (crossingGuard != null)
                    {
                        crossingGuard.localPosition = Vector3.MoveTowards(crossingGuard.localPosition, guardHomeLocal, Time.deltaTime * 2.4f);
                        crossingGuard.localRotation = Quaternion.Slerp(crossingGuard.localRotation, guardHomeRot, Time.deltaTime * 5f);
                        RaiseStopLollipop(false);
                    }
                    if (stateTimer <= 0f && dist > 75f)
                    {
                        state = CrossState.IdleAtCurb;
                        ResetKidsToStart();
                    }
                    break;
            }
        }

        private void ResetKidsToStart()
        {
            if (schoolKids == null || kidStartLocals == null) return;
            for (int i = 0; i < schoolKids.Length; i++)
            {
                if (schoolKids[i] != null) schoolKids[i].localPosition = kidStartLocals[i];
            }
        }

        private void RaiseStopLollipop(bool raised)
        {
            if (guardRightArm == null || crossingGuard == null) return;
            float roll = raised ? 15f : -78f;
            float pitch = raised ? -32f : -4f;
            Quaternion charDelta = Quaternion.Euler(pitch, 0f, roll);
            Quaternion worldDelta = crossingGuard.rotation * charDelta * Quaternion.Inverse(crossingGuard.rotation);
            Quaternion parentW = guardRightArm.parent != null ? guardRightArm.parent.rotation : Quaternion.identity;
            guardRightArm.localRotation = Quaternion.Inverse(parentW) * worldDelta * parentW * guardArmRest;
        }
    }
}
