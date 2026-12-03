using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Centralized high-performance runtime controller for all marinated Nairobi street-life elements:
    /// - Distance-culls heavy GLB props (Petrol Stations, Kenyan Eateries, Footbridges, Markets, Schools) > 580 m
    /// - Cycles 3-aspect emissive CBD Traffic Signals (RED -> GREEN -> AMBER)
    /// - Animates walking Kenyan pedestrians across overhead metallic footbridges AND along CBD cabro sidewalks
    ///   with natural relaxed arms (zero T-pose!) and walking stride sway.
    /// </summary>
    public sealed class NairobiLivingPropsController : MonoBehaviour
    {
        public static NairobiLivingPropsController Instance { get; private set; }

        [System.Serializable]
        public sealed class SignalEntry
        {
            public Renderer redLens;
            public Renderer amberLens;
            public Renderer greenLens;
            public float phaseOffset;
            [System.NonSerialized] public bool isRedOrAmber;
            [System.NonSerialized] public Vector3 worldPos;
        }

        [System.Serializable]
        public sealed class AircraftEntry
        {
            public Transform root;
            public Vector3 startPos;
            public Vector3 endPos;
            public float speed;
            public float progress;
        }

        [System.Serializable]
        public sealed class BrandBoardEntry
        {
            public Renderer board;
            public Color color;
        }

        [System.Serializable]
        public sealed class WalkerEntry
        {
            public Transform root;
            public Vector3 pointA;
            public Vector3 pointB;
            public float speed;
            public float progress;
            public float dir = 1f;
            public float phase;

            [System.NonSerialized] public Transform leftArm;
            [System.NonSerialized] public Transform rightArm;
            [System.NonSerialized] public Transform leftLeg;
            [System.NonSerialized] public Transform rightLeg;
            [System.NonSerialized] public Quaternion baseLArm;
            [System.NonSerialized] public Quaternion baseRArm;
            [System.NonSerialized] public Quaternion baseLLeg;
            [System.NonSerialized] public Quaternion baseRLeg;
        }

        public List<GameObject> cullableProps = new List<GameObject>();
        public List<SignalEntry> trafficSignals = new List<SignalEntry>();
        public List<WalkerEntry> walkers = new List<WalkerEntry>();
        public List<BrandBoardEntry> brandBoards = new List<BrandBoardEntry>();
        public List<AircraftEntry> jkiaAircraft = new List<AircraftEntry>();

        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private float nextCullTime;

        private void Awake()
        {
            Instance = this;
            mpb = new MaterialPropertyBlock();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            // Apply crisp Kenyan brand colors to every Bank, Mall, Petrol Station & School signboard!
            for (int i = 0; i < brandBoards.Count; i++)
            {
                var bb = brandBoards[i];
                if (bb.board == null) continue;
                bb.board.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, bb.color);
                mpb.SetColor(ColorId, bb.color);
                bb.board.SetPropertyBlock(mpb);
            }

            // Relax all walker arms naturally out of T-pose & cache limb bones for smooth walking stride!
            for (int i = 0; i < walkers.Count; i++)
            {
                var w = walkers[i];
                if (w.root == null) continue;
                SetupWalkerRig(w);
            }
        }

        private void Update()
        {
            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            Vector3 playerPos = veh != null ? veh.transform.position : Vector3.zero;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // 1. Distance-cull heavy Kenyan GLB complexes every 0.35 s (360 m street clutter / 540 m major POIs!)
            if (Time.time >= nextCullTime)
            {
                nextCullTime = Time.time + 0.35f;
                for (int i = 0; i < cullableProps.Count; i++)
                {
                    var go = cullableProps[i];
                    if (go == null) continue;
                    Vector3 p = go.transform.position;
                    float dx = p.x - playerPos.x;
                    float dz = p.z - playerPos.z;
                    float maxD = go.name.StartsWith("CBD_ParkedCar_") || go.name.StartsWith("Kenya_BodaStage_") ? 260f : 480f;
                    bool show = (dx * dx + dz * dz) < (maxD * maxD);
                    if (go.activeSelf != show) go.SetActive(show);
                }
            }

            // 2. Live 3-Aspect Kenyan CBD Traffic Signals (18-second realistic cycle: 8s Green, 2s Amber, 8s Red)
            for (int i = 0; i < trafficSignals.Count; i++)
            {
                var sig = trafficSignals[i];
                float cyc = (Time.time + sig.phaseOffset) % 18f;
                bool green = cyc < 8f;
                bool amber = cyc >= 8f && cyc < 10f;
                bool red = cyc >= 10f;

                sig.isRedOrAmber = red || amber;
                if (sig.redLens != null) sig.worldPos = sig.redLens.transform.position;

                SetLens(sig.redLens, red, new Color(0.95f, 0.12f, 0.08f));
                SetLens(sig.amberLens, amber, new Color(1.00f, 0.72f, 0.08f));
                SetLens(sig.greenLens, green, new Color(0.10f, 0.94f, 0.36f));
            }

            // 2B. Animate Overhead JKIA Kenyan Commercial Jetliners climbing & descending over Sector 2!
            for (int i = 0; i < jkiaAircraft.Count; i++)
            {
                var jet = jkiaAircraft[i];
                if (jet.root == null) continue;
                float legLen = Mathf.Max(50f, Vector3.Distance(jet.startPos, jet.endPos));
                jet.progress = (jet.progress + (jet.speed / legLen) * dt) % 1f;
                Vector3 pos = Vector3.Lerp(jet.startPos, jet.endPos, jet.progress);
                jet.root.position = pos;
                Vector3 dir = (jet.endPos - jet.startPos).normalized;
                if (dir.sqrMagnitude > 0.001f)
                {
                    jet.root.rotation = Quaternion.LookRotation(dir, Vector3.up);
                }
            }

            // 3. Animate Overhead Footbridge & CBD Cabro Sidewalk Kenyan Pedestrians!
            for (int i = 0; i < walkers.Count; i++)
            {
                var w = walkers[i];
                if (w.root == null) continue;

                float dx = w.pointA.x - playerPos.x;
                float dz = w.pointA.z - playerPos.z;
                bool active = (dx * dx + dz * dz) < (340f * 340f);
                if (w.root.gameObject.activeSelf != active) w.root.gameObject.SetActive(active);
                if (!active) continue;

                float dist = Mathf.Max(2f, Vector3.Distance(w.pointA, w.pointB));
                w.progress += (w.dir * w.speed / dist) * dt;
                if (w.progress >= 1f) { w.progress = 1f; w.dir = -1f; }
                else if (w.progress <= 0f) { w.progress = 0f; w.dir = 1f; }

                Vector3 pos = Vector3.Lerp(w.pointA, w.pointB, w.progress);
                float bob = Mathf.Abs(Mathf.Sin(Time.time * 6.4f + w.phase)) * 0.045f;
                w.root.position = pos + Vector3.up * bob;

                Vector3 fwd = w.dir > 0f ? (w.pointB - w.pointA) : (w.pointA - w.pointB);
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.001f)
                    w.root.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);

                // Subtle natural arm & leg walking swing (arms strictly relaxed downward at sides!)
                float swing = Mathf.Sin(Time.time * 6.4f + w.phase);
                if (w.leftArm != null) w.leftArm.localRotation = w.baseLArm * Quaternion.Euler(swing * 16f, 0f, +68f);
                if (w.rightArm != null) w.rightArm.localRotation = w.baseRArm * Quaternion.Euler(-swing * 16f, 0f, -68f);
                if (w.leftLeg != null) w.leftLeg.localRotation = w.baseLLeg * Quaternion.Euler(-swing * 22f, 0f, 0f);
                if (w.rightLeg != null) w.rightLeg.localRotation = w.baseRLeg * Quaternion.Euler(swing * 22f, 0f, 0f);
            }
        }

        /// <summary>
        /// Returns true when a RED/AMBER CBD traffic signal lies 5..24 m ahead of a ground vehicle in its lane!
        /// Powers realistic GTA/ETS2 signal-obeying Kenyan AI traffic.
        /// </summary>
        public bool IsTrafficSignalRedAhead(Vector3 vehiclePos, Vector3 heading)
        {
            if (vehiclePos.y > 2.5f) return false;
            Vector3 fwd = new Vector3(heading.x, 0f, heading.z);
            if (fwd.sqrMagnitude < 0.001f) return false;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

            for (int i = 0; i < trafficSignals.Count; i++)
            {
                var sig = trafficSignals[i];
                if (!sig.isRedOrAmber) continue;
                Vector3 toSig = sig.worldPos - vehiclePos;
                toSig.y = 0f;
                if (toSig.sqrMagnitude > 26f * 26f) continue;
                float ahead = Vector3.Dot(fwd, toSig);
                float lat = Mathf.Abs(Vector3.Dot(right, toSig));
                if (ahead > 4.5f && ahead < 23f && lat < 11f)
                    return true;
            }
            return false;
        }

        private void SetLens(Renderer r, bool on, Color col)
        {
            if (r == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, on ? col : new Color(0.10f, 0.10f, 0.11f));
            mpb.SetColor(EmissionColorId, on ? col * 3.0f : Color.black);
            r.SetPropertyBlock(mpb);
        }

        private static void SetupWalkerRig(WalkerEntry w)
        {
            // Disable any default static T-pose Animator so procedural stride & relaxed arms hold cleanly!
            foreach (var anim in w.root.GetComponentsInChildren<Animator>(true))
                anim.enabled = false;

            foreach (var t in w.root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (w.leftArm == null && (n == "shoulder.l" || n == "upperarm.l" || n == "upper_arm.l" || n.Contains("leftarm") || n == "arm_l"))
                {
                    w.leftArm = t; w.baseLArm = t.localRotation;
                    t.localRotation = w.baseLArm * Quaternion.Euler(0f, 0f, +68f);
                }
                else if (w.rightArm == null && (n == "shoulder.r" || n == "upperarm.r" || n == "upper_arm.r" || n.Contains("rightarm") || n == "arm_r"))
                {
                    w.rightArm = t; w.baseRArm = t.localRotation;
                    t.localRotation = w.baseRArm * Quaternion.Euler(0f, 0f, -68f);
                }
                else if (w.leftLeg == null && (n == "upperleg.l" || n == "upper_leg.l" || n.Contains("leftupleg") || n == "thigh.l"))
                {
                    w.leftLeg = t; w.baseLLeg = t.localRotation;
                }
                else if (w.rightLeg == null && (n == "upperleg.r" || n == "upper_leg.r" || n.Contains("rightupleg") || n == "thigh.r"))
                {
                    w.rightLeg = t; w.baseRLeg = t.localRotation;
                }
            }
        }
    }
}
