using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan Highway NTSA / Kenya Traffic Police Speed Checkpoint:
    /// - Flashing Kenyan Police Land Cruiser beacons + roadside speed-limit radar gantry.
    /// - Alerts the coach driver 135m ahead ("NTSA SPEED CHECKPOINT — MAX 80 KM/H!").
    /// - Passing smoothly <= 82 km/h awards +KES 500 Safe Driver Bonus & Safety rating boost.
    /// - Speeding past > 88 km/h triggers a brief Kenyan police siren alert & -KES 1,000 NTSA speeding fine!
    /// </summary>
    public class KenyaNtsaCheckpoint : MonoBehaviour
    {
        public string checkpointName = "SALAMA NTSA SPEED CHECK";
        public float speedLimitKmh = 80f;
        public Renderer beaconRed;
        public Renderer beaconBlue;

        private bool warnedApproach;
        private bool evaluatedPass;
        private float resetCooldown;
        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            // Alternate flashing red/blue Kenyan traffic police beacons!
            bool phaseA = Mathf.FloorToInt(Time.time * 5.2f) % 2 == 0;
            SetBeacon(beaconRed,  phaseA ? new Color(1.0f, 0.10f, 0.08f) * 4.5f : new Color(0.18f, 0.02f, 0.02f));
            SetBeacon(beaconBlue, !phaseA ? new Color(0.08f, 0.42f, 1.0f) * 4.5f : new Color(0.02f, 0.08f, 0.22f));

            var loop = StreetGameLoop.Instance;
            if (loop == null || loop.State != StreetGameLoop.RunState.Running || loop.ActiveVehicle == null)
                return;

            if (resetCooldown > 0f)
            {
                resetCooldown -= Time.deltaTime;
                return;
            }

            var veh = loop.ActiveVehicle;
            float dist = Vector3.Distance(veh.transform.position, transform.position);

            if (!warnedApproach && dist < 138f && dist > 38f)
            {
                warnedApproach = true;
                loop.hud?.ShowToast($"NTSA TRAFFIC POLICE AHEAD ({checkpointName}) — KEEP <= {speedLimitKmh:0} KM/H!");
            }
            else if (!evaluatedPass && dist <= 22f)
            {
                evaluatedPass = true;
                float spd = veh.SpeedKmh;
                if (spd <= speedLimitKmh + 4f)
                {
                    loop.AwardBonusKes(500, $"NTSA SAFE DRIVER BONUS (+KES 500) — PASSED {checkpointName} AT {spd:0} KM/H!");
                }
                else
                {
                    loop.RegisterSafetyPenalty(8, $"NTSA SPEEDING TICKET — CLOCKED {spd:0} KM/H (LIMIT {speedLimitKmh:0})!", 0.45f);
                    KenyaStreetAudio.Instance?.PlayStockHorn(false);
                }
            }
            else if (evaluatedPass && dist > 220f)
            {
                // Allow clean re-trigger on return journeys
                warnedApproach = false;
                evaluatedPass = false;
                resetCooldown = 15f;
            }
        }

        private void SetBeacon(Renderer r, Color em)
        {
            if (r == null || mpb == null) return;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorId, em);
            r.SetPropertyBlock(mpb);
        }
    }
}
