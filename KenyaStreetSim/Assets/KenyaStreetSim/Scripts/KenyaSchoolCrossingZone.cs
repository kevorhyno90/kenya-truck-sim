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
        public static readonly System.Collections.Generic.List<KenyaSchoolCrossingZone> All = new(16);

        public string schoolName = "KENYA HIGHLAND PRIMARY SCHOOL";
        public Transform crossingGuard;
        public Transform guardRightArm;
        public Transform[] schoolKids;
        public float roadHalfWidth = 7.5f;

        private enum CrossState { IdleAtCurb, GuardSteppingOut, KidsCrossing, Cooldown }
        private CrossState state = CrossState.IdleAtCurb;

        public bool IsCrossingActive => state == CrossState.GuardSteppingOut || state == CrossState.KidsCrossing;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        /// <summary>True when a crossing guard / schoolchildren are currently crossing the zebra ahead of a vehicle.</summary>
        public static bool IsAnyCrossingActiveNear(Vector3 pos, Vector3 fwd, float maxAheadDist)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var z = All[i];
                if (z == null || !z.IsCrossingActive) continue;
                Vector3 to = z.transform.position - pos;
                to.y = 0f;
                float dSq = to.sqrMagnitude;
                if (dSq > maxAheadDist * maxAheadDist) continue;
                float along = Vector3.Dot(to, fwd);
                if (along > -2f && along <= maxAheadDist) return true;
            }
            return false;
        }

        private static void Notify(string title, string sub = "")
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null) bridge.ShowDiscoveryBanner(title, sub, 3.4f);
            else StreetGameLoop.Instance?.hud?.ShowToast(string.IsNullOrEmpty(sub) ? title : $"{title} — {sub}");
        }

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
            var bridge = EnaCoachKenyaMapBridge.Instance;
            Transform playerTr = (bridge != null && bridge.bus != null) ? bridge.bus.transform : (loop != null && loop.ActiveVehicle != null ? loop.ActiveVehicle.transform : null);
            if (playerTr == null) return;
            float playerSpeedKmh = (bridge != null && bridge.bus != null) ? bridge.bus.CurrentSpeedKmh : (loop != null && loop.ActiveVehicle != null ? loop.ActiveVehicle.SpeedKmh : 0f);

            float dist = Vector3.Distance(transform.position, playerTr.position);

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
                        Notify(schoolName, "SCHOOL ZEBRA CROSSING — SLOW DOWN FOR CHILDREN");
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
                                // Follow exact painted zebra stripe elevation & keep Z strictly inside the zebra band!
                                Vector3 wPos = transform.TransformPoint(lp);
                                float roadY = KenyaNetworkData.GetElevationAt(wPos.x, wPos.z) + 0.08f;
                                lp.y = transform.InverseTransformPoint(new Vector3(wPos.x, roadY, wPos.z)).y + Mathf.Abs(Mathf.Sin(Time.time * 8.5f + i)) * 0.06f;
                                lp.z = kidStartLocals[i].z;
                                kid.localPosition = lp;
                                kid.localRotation = Quaternion.Euler(0f, 90f, 0f);
                            }
                        }
                    }

                    // Check player courtesy / safety at the school crossing
                    if (dist < 28f && playerSpeedKmh < 10f && !rewardedThisPass)
                    {
                        rewardedThisPass = true;
                        loop?.AwardBonusKes(300, "SAFE SCHOOL CROSSING");
                        Notify("SAFE SCHOOL ZEBRA STOP!", "+KES 300 — THANK YOU CAPTAIN!");
                    }
                    else if (dist < 8.5f && playerSpeedKmh > 28f && !penalizedThisPass)
                    {
                        penalizedThisPass = true;
                        loop?.RegisterSafetyViolation(15, "SCHOOL ZONE SPEEDING");
                        Notify("SCHOOL ZONE WARNING", "Slow down for children on the zebra crossing!");
                    }

                    if (allAcross || stateTimer > 8.5f || dist > 85f)
                    {
                        state = CrossState.Cooldown;
                        stateTimer = 18f;
                        if (dist < 42f)
                        {
                            Notify("CHILDREN SAFELY ACROSS", "Crossing guard waving you through");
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
