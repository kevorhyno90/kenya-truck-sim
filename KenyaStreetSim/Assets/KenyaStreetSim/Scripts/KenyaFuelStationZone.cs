using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Interactive Kenyan Highway Petrol Station refuel forecourt zone.
    /// Pull under the canopy and slow down (< 14 km/h) to top up your diesel tank to 100%!
    /// </summary>
    public class KenyaFuelStationZone : MonoBehaviour
    {
        public string stationName = "Kenya Highway Service Station";
        public float refuelRadius = 11.5f;
        public float refuelRatePerSec = 0.28f; // ~3.5s for full diesel tank (ETS2 feel)

        private bool notifiedFull;
        private bool wasInside;
        private float toastTimer;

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
                float step = refuelRatePerSec * Time.deltaTime;
                if (coach != null) coach.RefuelPercent(step * 100f);
                if (veh != null) veh.RefuelStep(step);
                fuel01 = coach != null ? (coach.FuelPercent / 100f) : (veh != null ? veh.fuelNormalized : 1f);
                if (fuel01 >= 0.999f && !notifiedFull)
                {
                    notifiedFull = true;
                    KenyaStreetAudio.Instance?.PlayPickupBlip();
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
