using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan Highway Traveler Hotel & Stopover Eatery Zone (Narok, Mtito Andei, Kikopey, Kisii!):
    /// - Roadside Hotel Greeters wave & point toward the restaurant entrance as your coach passes!
    /// - Pull in & open the bus door ([O]): runs a realistic 30-SECOND PASSENGER MEAL & REFRESHMENT STOP!
    ///   * 0s–7s:  6 real 3D Kenyan passengers step DOWN out of the open door & walk over to the dining tables!
    ///   * 7s–23s: Passengers gather at the tables & veranda eating Nyama Choma & drinking Chai (Driver can step out [P]!)
    ///   * 23s–30s: Passengers walk BACK from the eatery and climb back into the open bus door!
    ///   * Close Door [O] -> Rest & Comfort restored to 100%, +KES 750 hospitality bonus & continue journey!
    /// </summary>
    public class KenyaMealStopZone : MonoBehaviour
    {
        public static readonly List<KenyaMealStopZone> All = new(16);

        public string hotelName = "NAROK SAVANNA HIGHWAY HOTEL";
        public float parkRadius = 18.0f;
        public float mealDurationSeconds = 20.0f;
        public int hospitalityBonusKes = 750;
        public Transform[] greeterRightArms;
        public Transform[] greeterRoots;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry() => All.Clear();

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        private enum MealPhase { Idle, Disembarking, EatingAndDrinking, Reboarding, WaitCloseDoor, Done }
        private MealPhase phase = MealPhase.Idle;

        private float phaseTimer;
        private float promptCooldown;
        private float toastTickTimer;
        private int savedOnboardBeforeMeal;
        private Quaternion[] restArmRots;

        private readonly List<(Transform tr, Vector3 tablePos, float phaseOff)> activeDiners = new List<(Transform, Vector3, float)>(8);

        private void Start()
        {
            if (greeterRightArms != null)
            {
                restArmRots = new Quaternion[greeterRightArms.Length];
                for (int i = 0; i < greeterRightArms.Length; i++)
                {
                    if (greeterRightArms[i] != null) restArmRots[i] = greeterRightArms[i].localRotation;
                }
            }
        }

        private void OnDestroy()
        {
            CleanupDiners();
        }

        private void CleanupDiners()
        {
            for (int i = 0; i < activeDiners.Count; i++)
            {
                if (activeDiners[i].tr != null) Destroy(activeDiners[i].tr.gameObject);
            }
            activeDiners.Clear();
        }

        private static void NotifyMeal(StreetGameLoop loop, string title, string sub = "")
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null) bridge.ShowDiscoveryBanner(title, sub, 4.2f);
            else loop?.hud?.ShowToast(string.IsNullOrEmpty(sub) ? title : $"{title}  •  {sub}");
        }

        private void Update()
        {
            // Animate friendly roadside Kenyan hotel greeters gesturing & pointing toward the eatery!
            if (greeterRightArms != null && restArmRots != null)
            {
                for (int i = 0; i < greeterRightArms.Length; i++)
                {
                    var arm = greeterRightArms[i];
                    if (arm == null) continue;
                    float wave = Mathf.Sin(Time.time * 4.2f + i * 1.4f) * 20f;
                    var root = (greeterRoots != null && i < greeterRoots.Length) ? greeterRoots[i] : transform;
                    Quaternion charDelta = Quaternion.Euler(-22f, 0f, 38f + wave);
                    Quaternion worldDelta = root.rotation * charDelta * Quaternion.Inverse(root.rotation);
                    Quaternion parentW = arm.parent != null ? arm.parent.rotation : Quaternion.identity;
                    arm.localRotation = Quaternion.Inverse(parentW) * worldDelta * parentW * restArmRots[i];
                }
            }

            var loop = StreetGameLoop.Instance;
            var bridge = EnaCoachKenyaMapBridge.Instance;
            var g7Bus = (bridge != null && bridge.bus != null) ? bridge.bus : null;
            if (loop == null || loop.State != StreetGameLoop.RunState.Running) return;
            var veh = loop.ActiveVehicle;
            Transform playerTr = g7Bus != null ? g7Bus.transform : (veh != null ? veh.transform : null);
            if (playerTr == null) return;

            Vector3 d = playerTr.position - transform.position;
            d.y = 0f;
            float dist = d.magnitude;

            if (dist > parkRadius + 16f)
            {
                if (phase != MealPhase.Idle)
                {
                    CleanupDiners();
                    phase = MealPhase.Idle;
                }
                return;
            }
            if (dist > parkRadius) return;

            var doorSys = veh != null ? veh.GetComponent<KenyaVehicleDoorAndWipers>() : null;
            var cabin = veh != null ? veh.GetComponent<KenyaBusPassengerCabin>() : null;
            float spdKmh = g7Bus != null ? g7Bus.CurrentSpeedKmh : (veh != null ? veh.SpeedKmh : 0f);
            bool stopped = spdKmh < 5.5f;
            bool doorOpen = g7Bus != null ? g7Bus.DoorOpen : (doorSys != null && doorSys.DoorOpen);
            string walkHint = g7Bus != null ? "CLICK WALK TO STEP OUT" : "PRESS [P] TO STEP OUT";

            if (promptCooldown > 0f) promptCooldown -= Time.deltaTime;

            switch (phase)
            {
                case MealPhase.Idle:
                    if (stopped && doorOpen)
                    {
                        Begin20SecondMealStop(playerTr, veh, doorSys, cabin, loop);
                    }
                    else if (promptCooldown <= 0f)
                    {
                        promptCooldown = 5.5f;
                        NotifyMeal(loop, hotelName, "STOP & OPEN DOOR [O] FOR 20-SEC MEAL & CHAI STOP (+KES 750 • MOOD 100%)");
                    }
                    break;

                case MealPhase.Disembarking:
                case MealPhase.EatingAndDrinking:
                case MealPhase.Reboarding:
                    if (!stopped)
                    {
                        CleanupDiners();
                        if (cabin != null) cabin.SetOnboardCount(savedOnboardBeforeMeal);
                        phase = MealPhase.Idle;
                        return;
                    }

                    phaseTimer += Time.deltaTime;
                    float remaining = Mathf.Max(0f, mealDurationSeconds - phaseTimer);
                    Vector3 doorWorld = g7Bus != null ? BusStageZone.GetCoachDoorWorldPoint(playerTr, doorSys) : (doorSys != null ? doorSys.GetDoorWorldPoint() : playerTr.position);

                    float walkOutEnd = mealDurationSeconds * 0.24f;   // ~4.8s upright walk out to dining tables
                    float eatEnd     = mealDurationSeconds * 0.78f;   // ~10.8s dining & chai at tables -> ~4.4s walk back!
                    if (phaseTimer < walkOutEnd)
                    {
                        phase = MealPhase.Disembarking;
                        MoveDinersToward(useTable: true, doorWorld);
                    }
                    else if (phaseTimer < eatEnd)
                    {
                        phase = MealPhase.EatingAndDrinking;
                        AnimateDinersEating();
                    }
                    else if (phaseTimer < mealDurationSeconds)
                    {
                        phase = MealPhase.Reboarding;
                        MoveDinersToward(useTable: false, doorWorld);
                    }
                    else
                    {
                        CleanupDiners();
                        if (cabin != null) cabin.SetOnboardCount(savedOnboardBeforeMeal);
                        phase = MealPhase.WaitCloseDoor;
                        promptCooldown = 0f;
                        KenyaStreetAudio.Instance?.PlayPickupBlip();
                        NotifyMeal(loop, $"{hotelName}: ALL BACK ONBOARD!", "CLOSE DOOR [O] TO CONTINUE JOURNEY");
                        return;
                    }

                    toastTickTimer -= Time.deltaTime;
                    if (toastTickTimer <= 0f)
                    {
                        toastTickTimer = 3.0f;
                        string act = phase == MealPhase.Disembarking ? "PASSENGERS WALKING OUT TO EATERY TABLES"
                                   : (phase == MealPhase.Reboarding ? "PASSENGERS WALKING BACK TO BUS" : $"NYAMA CHOMA & CHAI • {walkHint}");
                        NotifyMeal(loop, $"{hotelName} ({Mathf.CeilToInt(remaining)}s)", act);
                    }
                    break;

                case MealPhase.WaitCloseDoor:
                    if (!doorOpen)
                    {
                        phase = MealPhase.Done;
                        KenyaEts2RouteAdvisor.Instance?.RestoreFullRestAndComfort();
                        KenyaTimeOfDay.Instance?.SetClockHour(KenyaTimeOfDay.Instance.CurrentHour + 0.35f, silent: true);
                        loop.AwardBonusKes(hospitalityBonusKes, $"{hotelName} MEAL STOP COMPLETE");
                        EnaCoachJourneyDirector.Instance?.OnMealStopCompleted(hotelName, hospitalityBonusKes);
                        KenyaStreetAudio.Instance?.PlayMilestoneSting();
                        NotifyMeal(loop, "MEAL STOP COMPLETE!", $"{hotelName} • PAX MOOD 100% • +KES {hospitalityBonusKes:N0}");
                        loop.hud?.ShowMilestoneBanner(
                            "20-SEC MEAL STOP COMPLETE!",
                            $"{hotelName}  •  REST & COMFORT 100%  •  +KES {hospitalityBonusKes:N0}");
                    }
                    else if (promptCooldown <= 0f)
                    {
                        promptCooldown = 4.0f;
                        NotifyMeal(loop, "PASSENGERS BACK ONBOARD", "CLOSE DOOR [O] TO CONTINUE JOURNEY");
                    }
                    break;
            }
        }

        private void Begin20SecondMealStop(Transform playerTr, KenyaStreetVehicle veh, KenyaVehicleDoorAndWipers doorSys, KenyaBusPassengerCabin cabin, StreetGameLoop loop)
        {
            CleanupDiners();
            phase = MealPhase.Disembarking;
            phaseTimer = 0f;
            toastTickTimer = 0f;
            savedOnboardBeforeMeal = cabin != null ? cabin.CurrentOnboardCount : 24;

            int dinerCount = Mathf.Clamp(savedOnboardBeforeMeal, 4, 6);
            Vector3 doorWorld = EnaCoachKenyaMapBridge.IsActiveMapBridge
                ? BusStageZone.GetCoachDoorWorldPoint(playerTr, doorSys)
                : (doorSys != null ? doorSys.GetDoorWorldPoint() : playerTr.position);
            if (cabin != null) cabin.SetOnboardCount(Mathf.Max(0, savedOnboardBeforeMeal - dinerCount));

            for (int i = 0; i < dinerCount; i++)
            {
                float tz = Mathf.Lerp(-7.6f, 7.6f, i / (float)Mathf.Max(1, dinerCount - 1));
                float tx = (i % 2 == 0) ? 2.4f : 3.9f;
                Vector3 tableWorld = transform.TransformPoint(new Vector3(tx, 0.30f, tz));
                Vector3 spawnPos = doorWorld + (playerTr.forward * (i * 0.32f - 0.7f));
                spawnPos.y = transform.position.y + 0.08f;
                Transform diner = cabin != null ? cabin.SpawnStandingRealPassenger(spawnPos, i * 17 + 5) : SpawnFallbackRealDiner(spawnPos, i);
                if (diner != null) activeDiners.Add((diner, tableWorld, i * 1.1f));
            }
            veh?.PulseBoardingSpring(0.8f);
            KenyaStreetAudio.Instance?.PlayPickupBlip();
            NotifyMeal(loop, $"{hotelName} (20s MEAL STOP)", "PASSENGERS WALKING OUT FOR NYAMA CHOMA & CHAI!");
        }

        private static Transform SpawnFallbackRealDiner(Vector3 pos, int idx)
        {
            var pf = Resources.Load<GameObject>($"RealHumans/Kenya_Pax_Walking_{(idx % 6) + 1}")
                  ?? Resources.Load<GameObject>("RealHumans/Kenya_Pax_Walking_1");
            if (pf == null) return null;
            var root = new GameObject($"MealDiner_{idx}");
            root.transform.position = pos;
            var vis = Instantiate(pf, root.transform, false);
            vis.name = "DriverVisual";
            foreach (var c in vis.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.quality = SkinQuality.Bone2;
            }
            var ai = root.AddComponent<KenyaPedestrianAI>();
            ai.mode = KenyaPedestrianAI.BehaviorMode.BusStageWaiter;
            KenyaPedestrianAI.BindSkeletalBones(root, ai);
            ai.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: false);
            return root.transform;
        }

        private void MoveDinersToward(bool useTable, Vector3 doorWorld)
        {
            for (int i = 0; i < activeDiners.Count; i++)
            {
                var d = activeDiners[i];
                if (d.tr == null) continue;
                var pedAi = d.tr.GetComponent<KenyaPedestrianAI>();
                Vector3 dest = useTable ? d.tablePos : doorWorld;
                dest.y = useTable ? d.tablePos.y : (transform.position.y + 0.08f);
                Vector3 cur = d.tr.position;
                Vector3 delta = dest - cur;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.14f)
                {
                    Vector3 next = Vector3.MoveTowards(cur, dest, Time.deltaTime * 2.45f);
                    next.y = dest.y;
                    d.tr.position = next;
                    d.tr.rotation = Quaternion.Slerp(d.tr.rotation, Quaternion.LookRotation(delta.normalized, Vector3.up), Time.deltaTime * 9f);
                    pedAi?.SetLoaderState(active: true, walking: true, carrying: false, raiseHandAllClear: false);
                }
                else
                {
                    pedAi?.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: false);
                    if (!useTable) d.tr.gameObject.SetActive(false);
                }
            }
        }

        private void AnimateDinersEating()
        {
            for (int i = 0; i < activeDiners.Count; i++)
            {
                var d = activeDiners[i];
                if (d.tr == null) continue;
                var pedAi = d.tr.GetComponent<KenyaPedestrianAI>();
                pedAi?.SetLoaderState(active: true, walking: false, carrying: false, raiseHandAllClear: false);
                Vector3 p = d.tablePos;
                d.tr.position = p;
                Vector3 toTable = transform.TransformPoint(new Vector3(3.4f, 0.30f, (i % 2 == 0) ? -2f : 2f)) - p;
                toTable.y = 0f;
                if (toTable.sqrMagnitude > 0.01f)
                    d.tr.rotation = Quaternion.Slerp(d.tr.rotation, Quaternion.LookRotation(toTable.normalized, Vector3.up), Time.deltaTime * 4f);
            }
        }
    }
}
