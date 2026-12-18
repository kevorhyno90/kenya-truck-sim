using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// ETS2-style interactive ENA Coach Service &amp; Repair Garage zone.
    /// Pull into the glowing cyan service bay, stop (&lt; 8 km/h), and press [ENTER] to perform full
    /// maintenance (engine/chassis repair to 100%, full diesel top-up, pneumatic air tank recharge).
    /// </summary>
    public sealed class KenyaServiceGarageZone : MonoBehaviour
    {
        public static readonly List<KenyaServiceGarageZone> All = new(16);
        public static KenyaServiceGarageZone ActivePlayerGarage { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            ActivePlayerGarage = null;
        }

        public static KenyaServiceGarageZone FindNearest(Vector3 pos)
        {
            KenyaServiceGarageZone best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                var g = All[i];
                if (g == null) continue;
                Vector3 d = g.transform.position - pos;
                d.y = 0f;
                float d2 = d.sqrMagnitude;
                if (d2 < bestSq) { bestSq = d2; best = g; }
            }
            return best;
        }

        public string garageName = "ENA COACH SERVICE GARAGE";
        public string townName = "NAIROBI";
        public Vector3 bayLocalCenter = new(2.5f, 0f, 0f);
        public float bayRadius = 11.5f;
        public int serviceCostKes = 2500;
        public Renderer[] padRenderers;

        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private bool wasInside;
        private float promptCooldown;
        private float serviceCooldown;

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (ActivePlayerGarage == this) ActivePlayerGarage = null;
        }

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
        }

        private static bool WasEnterPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        private void Update()
        {
            if (promptCooldown > 0f) promptCooldown -= Time.deltaTime;
            if (serviceCooldown > 0f) serviceCooldown -= Time.deltaTime;

            var bridge = EnaCoachKenyaMapBridge.Instance;
            Transform playerTr = null;
            float speedKmh = 0f;
            MarcopoloBusController coach = null;
            if (bridge != null && bridge.bus != null)
            {
                coach = bridge.bus;
                playerTr = coach.transform;
                speedKmh = coach.CurrentSpeedKmh;
            }
            else if (StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveVehicle != null)
            {
                playerTr = StreetGameLoop.Instance.ActiveVehicle.transform;
                speedKmh = StreetGameLoop.Instance.ActiveVehicle.SpeedKmh;
            }
            if (playerTr == null) return;

            Vector3 bayWorld = transform.TransformPoint(bayLocalCenter);
            float dx = playerTr.position.x - bayWorld.x;
            float dz = playerTr.position.z - bayWorld.z;
            float distSq = dx * dx + dz * dz;
            if (distSq > 140f * 140f)
            {
                wasInside = false;
                if (ActivePlayerGarage == this) ActivePlayerGarage = null;
                return;
            }

            bool inside = distSq <= bayRadius * bayRadius;
            UpdatePadGlow(inside);

            if (!inside)
            {
                wasInside = false;
                if (ActivePlayerGarage == this) ActivePlayerGarage = null;
                return;
            }
            ActivePlayerGarage = this;

            if (!wasInside || promptCooldown <= 0f)
            {
                wasInside = true;
                promptCooldown = 4.2f;
                float cond = coach != null ? coach.ConditionPercent : 100f;
                float fuel = coach != null ? coach.FuelPercent : 100f;
                string sub = speedKmh > 8f
                    ? "STOP INSIDE THE BLUE BAY FOR GARAGE & UPGRADES"
                    : $"CONDITION {cond:0}% • DIESEL {fuel:0}% — PRESS [ENTER] TO OPEN GARAGE & UPGRADES";
                if (bridge != null) bridge.ShowDiscoveryBanner(garageName, sub, 3.8f);
                else StreetGameLoop.Instance?.hud?.ShowToast($"{garageName}: {sub}");
            }

            if (speedKmh <= 8f && serviceCooldown <= 0f && !EnaDriverWalkController.IsOnFootStatic && !EnaCoachUpgradeAndEconomy.AnyModalOpenStatic && WasEnterPressed())
            {
                serviceCooldown = 1.2f;
                if (EnaCoachUpgradeAndEconomy.Instance != null)
                    EnaCoachUpgradeAndEconomy.Instance.OpenGarage(this);
                else
                    PerformFullService(coach, bridge);
            }
        }

        private void PerformFullService(MarcopoloBusController coach, EnaCoachKenyaMapBridge bridge)
        {
            if (coach != null) coach.PerformFullGarageService();

            var loop = StreetGameLoop.Instance;
            if (loop != null && loop.ActiveVehicle != null)
            {
                loop.ActiveVehicle.RefuelStep(1f);
            }

            string feeNote;
            if (loop != null && loop.TrySpendKes(serviceCostKes))
                feeNote = $"-KES {serviceCostKes:N0} (OWNER ACCOUNT)";
            else
                feeNote = "COMPLIMENTARY ENA FLEET WARRANTY";

            KenyaStreetAudio.Instance?.PlayPickupBlip();
            coach?.GetComponent<VolvoBusAudioDriver>()?.PlayLightSwitch();

            string msg = $"100% REPAIRED • FULL DIESEL • AIR 9.0 BAR  ({feeNote})";
            if (bridge != null) bridge.ShowDiscoveryBanner($"SERVICED AT {garageName}!", msg, 4.5f);
            else loop?.hud?.ShowToast($"{garageName}: {msg}");
        }

        private void UpdatePadGlow(bool inside)
        {
            if (padRenderers == null || padRenderers.Length == 0 || mpb == null) return;
            float pulse = inside ? 1.15f : (0.70f + 0.30f * Mathf.Sin(Time.time * 3.2f));
            Color col = inside ? new Color(0.14f, 1.00f, 0.56f, 1f) : new Color(0.12f, 0.68f, 1.00f, 1f);
            Color emit = col * (2.2f * pulse);
            for (int i = 0; i < padRenderers.Length; i++)
            {
                var r = padRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, col);
                mpb.SetColor(EmissionColorId, emit);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
