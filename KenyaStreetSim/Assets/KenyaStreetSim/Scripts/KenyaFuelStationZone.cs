using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Interactive Kenyan Highway Petrol Station refuel forecourt zone.
    /// Pull under the canopy and slow down (&lt; 14 km/h) to top up your diesel tank to 100%!
    /// </summary>
    public class KenyaFuelStationZone : MonoBehaviour
    {
        public static readonly List<KenyaFuelStationZone> All = new(32);

        public string stationName = "Kenya Highway Service Station";
        public float refuelRadius = 11.5f;
        public float refuelRatePerSec = 0.28f; // ~3.5s for full diesel tank (ETS2 feel)

        private bool notifiedFull;
        private bool wasInside;
        private float toastTimer;
        private float pendingKes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        public static KenyaFuelStationZone FindNearest(Vector3 pos)
        {
            KenyaFuelStationZone best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var f = All[i];
                if (f == null) continue;
                Vector3 d = f.transform.position - pos;
                d.y = 0f;
                float d2 = d.sqrMagnitude;
                if (d2 < bestSq) { bestSq = d2; best = f; }
            }
            return best;
        }

        private static void Notify(string title, string sub)
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            if (bridge != null) bridge.ShowDiscoveryBanner(title, sub, 2.2f);
            else StreetGameLoop.Instance?.hud?.ShowToast($"{title} — {sub}");
        }

        private void Update()
        {
            if (toastTimer > 0f) toastTimer -= Time.deltaTime;
            var loop = StreetGameLoop.Instance;
            var bridge = EnaCoachKenyaMapBridge.Instance;
            MarcopoloBusController coach = (bridge != null && bridge.bus != null) ? bridge.bus : null;
            var veh = loop != null ? loop.ActiveVehicle : null;
            Transform playerTr = coach != null ? coach.transform : (veh != null ? veh.transform : null);
            if (playerTr == null) { wasInside = false; return; }

            Vector3 diff = playerTr.position - transform.position;
            diff.y = 0f;
            if (diff.sqrMagnitude > refuelRadius * refuelRadius)
            {
                wasInside = false;
                notifiedFull = false;
                return;
            }

            float speedKmh = coach != null ? coach.CurrentSpeedKmh : (veh != null ? veh.SpeedKmh : 0f);
            float fuel01 = coach != null ? (coach.FuelPercent / 100f) : (veh != null ? veh.fuelNormalized : 1f);

            if (!wasInside)
            {
                wasInside = true;
                if (fuel01 < 0.99f)
                    Notify(stationName.ToUpperInvariant(), $"DIESEL {fuel01 * 100f:0}% — SLOW DOWN UNDER CANOPY TO REFUEL");
                else
                    Notify(stationName.ToUpperInvariant(), "DIESEL TANK FULL (100%) — SAFE JOURNEY CAPTAIN!");
            }

            if (speedKmh < 14f && fuel01 < 0.999f)
            {
                float step = Mathf.Min(refuelRatePerSec * Time.deltaTime, 1f - fuel01);
                if (coach != null) coach.RefuelPercent(step * 100f);
                if (veh != null) veh.RefuelStep(step);
                if (loop != null && loop.TotalKesEarned >= 50)
                {
                    pendingKes += step * 100f * 18f; // KES 18 per 1% diesel
                    int whole = Mathf.FloorToInt(pendingKes);
                    if (whole >= 10)
                    {
                        int charge = Mathf.Min(whole, Mathf.Max(0, loop.TotalKesEarned - 50));
                        if (charge > 0) loop.TrySpendKes(charge);
                        pendingKes -= whole;
                    }
                }
                fuel01 = coach != null ? (coach.FuelPercent / 100f) : (veh != null ? veh.fuelNormalized : 1f);
                if (fuel01 >= 0.999f && !notifiedFull)
                {
                    notifiedFull = true;
                    pendingKes = 0f;
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
                    EnaDashScreensRenderer.ActiveNavigator?.ClearTemporaryGpsTarget();
                    Notify($"REFUELED AT {stationName.ToUpperInvariant()}", "100% FULL DIESEL TANK!");
                }
                else if (toastTimer <= 0f)
                {
                    toastTimer = 0.85f;
                    Notify($"REFUELING — {stationName.ToUpperInvariant()}", $"DIESEL: {fuel01 * 100f:0}%");
                }
            }
        }
    }
}
