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
        public string hotelName = "NAROK SAVANNA HIGHWAY HOTEL";
        public float parkRadius = 18.0f;
        public float mealDurationSeconds = 20.0f;
        public int hospitalityBonusKes = 750;
        public Transform[] greeterRightArms;
        public Transform[] greeterRoots;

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
            if (loop == null || loop.State != StreetGameLoop.RunState.Running || loop.ActiveVehicle == null) return;

            var veh = loop.ActiveVehicle;
            Vector3 d = veh.transform.position - transform.position;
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

            var doorSys = veh.GetComponent<KenyaVehicleDoorAndWipers>();
            var cabin = veh.GetComponent<KenyaBusPassengerCabin>();
            bool stopped = veh.SpeedKmh < 5.5f;
            bool doorOpen = doorSys != null && doorSys.DoorOpen;

            if (promptCooldown > 0f) promptCooldown -= Time.deltaTime;

            switch (phase)
            {
                case MealPhase.Idle:
                    if (stopped && doorOpen)
                    {
                        Begin20SecondMealStop(veh, doorSys, cabin, loop);
                    }
                    else if (promptCooldown <= 0f)
                    {
                        promptCooldown = 5.5f;
                        loop.hud?.ShowToast($"{hotelName}  •  STOP & OPEN DOOR [O] FOR 20-SEC PASSENGER MEAL & CHAI STOP!");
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
                    Vector3 doorWorld = doorSys != null ? doorSys.GetDoorWorldPoint() : veh.transform.position;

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
                        loop.hud?.ShowToast($"{hotelName}: ALL PASSENGERS BACK ONBOARD! CLOSE DOOR [O] TO CONTINUE!");
                        return;
                    }

                    toastTickTimer -= Time.deltaTime;
                    if (toastTickTimer <= 0f)
                    {
                        toastTickTimer = 3.0f;
                        string act = phase == MealPhase.Disembarking ? "PASSENGERS WALKING OUT TO EATERY TABLES"
                                   : (phase == MealPhase.Reboarding ? "PASSENGERS WALKING BACK TO BUS" : "PASSENGERS EATING NYAMA CHOMA & CHAI • PRESS [P] TO STEP OUT");
                        loop.hud?.ShowToast($"{hotelName} ({Mathf.CeilToInt(remaining)}s): {act}");
                    }
                    break;

                case MealPhase.WaitCloseDoor:
                    if (!doorOpen)
                    {
                        phase = MealPhase.Done;
                        KenyaEts2RouteAdvisor.Instance?.RestoreFullRestAndComfort();
                        KenyaTimeOfDay.Instance?.SetClockHour(KenyaTimeOfDay.Instance.CurrentHour + 0.35f, silent: true);
                        loop.AwardBonusKes(hospitalityBonusKes, $"{hotelName} MEAL STOP COMPLETE");
                        KenyaStreetAudio.Instance?.PlayMilestoneSting();
                        loop.hud?.ShowMilestoneBanner(
                            "20-SEC MEAL STOP COMPLETE!",
                            $"{hotelName}  •  REST & COMFORT 100%  •  +KES {hospitalityBonusKes:N0}");
                    }
                    else if (promptCooldown <= 0f)
                    {
                        promptCooldown = 4.0f;
                        loop.hud?.ShowToast("PASSENGERS BACK ONBOARD — CLOSE DOOR [O] TO CONTINUE JOURNEY!");
                    }
                    break;
            }
        }

        private void Begin20SecondMealStop(KenyaStreetVehicle veh, KenyaVehicleDoorAndWipers doorSys, KenyaBusPassengerCabin cabin, StreetGameLoop loop)
        {
            CleanupDiners();
            phase = MealPhase.Disembarking;
            phaseTimer = 0f;
            toastTickTimer = 0f;
            savedOnboardBeforeMeal = cabin != null ? cabin.CurrentOnboardCount : 24;

            int dinerCount = Mathf.Clamp(savedOnboardBeforeMeal, 4, 6);
            if (cabin != null)
            {
                cabin.SetOnboardCount(Mathf.Max(0, savedOnboardBeforeMeal - dinerCount));
                Vector3 doorWorld = doorSys != null ? doorSys.GetDoorWorldPoint() : veh.transform.position;
                // Spawn real UPRIGHT animated walking 3D passengers stepping out of the open bus door over to the outdoor tables!
                for (int i = 0; i < dinerCount; i++)
                {
                    float tz = Mathf.Lerp(-7.6f, 7.6f, i / (float)Mathf.Max(1, dinerCount - 1));
                    float tx = (i % 2 == 0) ? 2.4f : 3.9f;
                    Vector3 tableWorld = transform.TransformPoint(new Vector3(tx, 0.30f, tz));
                    Vector3 spawnPos = doorWorld + (veh.transform.forward * (i * 0.32f - 0.7f));
                    spawnPos.y = transform.position.y + 0.08f;
                    Transform diner = cabin.SpawnStandingRealPassenger(spawnPos, i * 17 + 5);
                    if (diner != null)
                    {
                        activeDiners.Add((diner, tableWorld, i * 1.1f));
                    }
                }
            }
            veh.PulseBoardingSpring(0.8f);
            KenyaStreetAudio.Instance?.PlayPickupBlip();
            loop.hud?.ShowToast($"{hotelName} (20s): PASSENGERS WALKING OUT TO EAT & DRINK — YOU CAN STEP OUT WITH [P]!");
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
