using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Animated 3D ENA Coach Station Bus Washer at major/flagship Kenyan terminals.
    /// Walks out beside the parked player coach in BAY 1 holding a long-handled wash brush,
    /// actively scrubs along the flank &amp; windshield with white soapy-water spray particles,
    /// restores bus cleanliness (DirtPercent -&gt; 0%), and walks neatly back to his bucket.
    /// Sleeps with zero CPU cost when the player is &gt; 110 m away.
    /// </summary>
    public sealed class EnaStationWasherAI : MonoBehaviour
    {
        public static readonly List<EnaStationWasherAI> All = new(32);

        public KenyaPedestrianAI pedAi;
        public ParticleSystem soapParticles;
        public Vector3 homeLocalPos;
        public Quaternion homeLocalRot;

        private enum State { Idle, WalkToSpot, Scrubbing, WalkHome }
        private State state = State.Idle;
        public bool IsWashing => state == State.Scrubbing;
        public string DebugState => state.ToString();
        private Transform targetBus;
        private int spotIdx;
        private float spotTimer;
        private float scrubPhase;
        private float cooldownUntil;
        private bool chargeFeeOnFinish;
        private bool homeSaved;
        private Transform brushPivot;

        private static Material sharedPoleMat;
        private static Material sharedHeadMat;
        private static Material sharedSoapMat;

        private static readonly Vector3[] BusWashLocalOffsets =
        {
            new(2.05f, 0.0f,  5.6f), // Front-right cab & windshield
            new(2.05f, 0.0f,  1.2f), // Mid-right flank & ENA logo
            new(2.05f, 0.0f, -3.4f), // Rear-right flank & chrome wheels
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            sharedPoleMat = null;
            sharedHeadMat = null;
            sharedSoapMat = null;
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private void Start()
        {
            if (pedAi == null) pedAi = GetComponent<KenyaPedestrianAI>();
            // Make CapsuleCollider non-solid so the washer never nudges/snags on the parked coach while scrubbing!
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            SaveHome();
            AttachBrushProp();
            EnsureSoapParticles();
        }

        private void SaveHome()
        {
            if (homeSaved) return;
            homeSaved = true;
            homeLocalPos = transform.localPosition;
            homeLocalRot = transform.localRotation;
        }

        private void AttachBrushProp()
        {
            var existing = transform.Find("WashBrushProp");
            if (existing != null) { brushPivot = existing; return; }
            // Parent to washer root (1:1 scale) instead of a 0.01-scaled glTF bone so the brush is always full human size!
            brushPivot = new GameObject("WashBrushProp").transform;
            brushPivot.SetParent(transform, false);
            brushPivot.localPosition = new Vector3(0.30f, 1.05f, 0.28f);
            brushPivot.localRotation = Quaternion.Euler(22f, 0f, -6f);
            if (sharedPoleMat == null || sharedHeadMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                sharedPoleMat = new Material(lit) { name = "ENA_WashPole" }; sharedPoleMat.SetColor("_BaseColor", new Color(0.14f, 0.56f, 0.88f)); sharedPoleMat.SetFloat("_Smoothness", 0.5f);
                sharedHeadMat = new Material(lit) { name = "ENA_WashHead" }; sharedHeadMat.SetColor("_BaseColor", new Color(0.96f, 0.82f, 0.14f)); sharedHeadMat.SetFloat("_Smoothness", 0.15f);
            }
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(brushPivot, false);
            pole.transform.localScale = new Vector3(0.036f, 0.72f, 0.036f);
            pole.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            var pr = pole.GetComponent<Renderer>(); pr.sharedMaterial = sharedPoleMat; pr.shadowCastingMode = ShadowCastingMode.Off;

            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(brushPivot, false);
            head.transform.localScale = new Vector3(0.38f, 0.13f, 0.13f);
            head.transform.localPosition = new Vector3(0f, 1.08f, 0f);
            var hr = head.GetComponent<Renderer>(); hr.sharedMaterial = sharedHeadMat; hr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void UpdateBrushPose(bool scrubbing, bool walking)
        {
            if (brushPivot == null) return;
            if (scrubbing)
            {
                float u = Mathf.Sin(scrubPhase);
                float s = Mathf.Cos(scrubPhase * 0.65f);
                brushPivot.localPosition = new Vector3(0.24f + s * 0.14f, 1.18f + u * 0.18f, 0.42f);
                brushPivot.localRotation = Quaternion.Euler(46f - u * 16f, s * 14f, s * 10f);
            }
            else if (walking)
            {
                float sw = Mathf.Sin(Time.time * 6f) * 8f;
                brushPivot.localPosition = new Vector3(0.30f, 1.02f, 0.28f);
                brushPivot.localRotation = Quaternion.Euler(58f + sw, 0f, -8f);
            }
            else
            {
                brushPivot.localPosition = new Vector3(0.30f, 0.92f, 0.24f);
                brushPivot.localRotation = Quaternion.Euler(14f, 0f, -6f);
            }
        }

        private void EnsureSoapParticles()
        {
            if (soapParticles != null) return;
            var psGo = new GameObject("SoapSudsSpray");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0.12f, 1.48f, 0.65f);
            soapParticles = psGo.AddComponent<ParticleSystem>();
            var main = soapParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 0.65f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.55f;
            main.startColor = new Color(0.92f, 0.97f, 1.0f, 0.85f);
            main.maxParticles = 32;
            var em = soapParticles.emission;
            em.rateOverTime = 18f;
            var shape = soapParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 24f;
            shape.radius = 0.18f;
            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            if (sharedSoapMat == null)
            {
                Shader pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                sharedSoapMat = new Material(pSh) { name = "ENA_SoapSuds" };
                if (sharedSoapMat.HasProperty("_BaseColor")) sharedSoapMat.SetColor("_BaseColor", new Color(0.92f, 0.98f, 1f, 0.80f));
            }
            pr.sharedMaterial = sharedSoapMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            soapParticles.Stop();
        }

        public bool BeginWash(Transform busTr, bool force = false, bool chargeFee = false)
        {
            if (busTr == null) return false;
            if (!force && (state != State.Idle || Time.time < cooldownUntil)) return false;
            var ctrl = busTr.GetComponent<MarcopoloBusController>();
            if (!force && ctrl != null && ctrl.CurrentSpeedKmh > 3.5f) return false;
            SaveHome();
            targetBus = busTr;
            spotIdx = 0;
            spotTimer = 0f;
            scrubPhase = 0f;
            chargeFeeOnFinish = chargeFee;
            state = State.WalkToSpot;
            return true;
        }

        private void Update()
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            Transform playerBus = (bridge != null && bridge.bus != null) ? bridge.bus.transform : null;
            if (playerBus == null) return;
            Vector3 d = playerBus.position - transform.position;
            d.y = 0f;
            if (state == State.Idle && d.sqrMagnitude > 110f * 110f) return;

            if (state == State.Idle)
            {
                // Auto-start realistic complimentary ENA crew wash shortly after parking in this station's BAY 1!
                if (d.sqrMagnitude < 28f * 28f && Time.time >= cooldownUntil && bridge.bus.CurrentSpeedKmh < 1.5f)
                {
                    if (bridge.bus.DirtPercent >= 8f || Time.timeSinceLevelLoad < 12f)
                        BeginWash(playerBus, force: false, chargeFee: false);
                }
                return;
            }

            // Abort wash cleanly if the player drives away or teleports to another town
            if (targetBus == null || bridge.bus.CurrentSpeedKmh > 4.5f || d.sqrMagnitude > 45f * 45f)
            {
                StopSoap();
                state = State.WalkHome;
            }

            float dt = Time.deltaTime;
            if (state == State.WalkToSpot)
            {
                Vector3 goalW = targetBus.TransformPoint(BusWashLocalOffsets[spotIdx]);
                goalW.y = transform.parent != null ? transform.parent.TransformPoint(homeLocalPos).y : transform.position.y;
                if (MoveTowardWorld(goalW, 1.85f, dt))
                {
                    state = State.Scrubbing;
                    spotTimer = 3.2f;
                    if (soapParticles != null && !soapParticles.isPlaying) soapParticles.Play();
                }
                else
                {
                    pedAi?.SetWasherState(active: true, walking: true, scrubbing: false, 0f);
                    UpdateBrushPose(scrubbing: false, walking: true);
                }
            }
            else if (state == State.Scrubbing)
            {
                // Face the bus flank directly & scrub vigorously up-and-down!
                Vector3 lookW = -targetBus.right;
                lookW.y = 0f;
                if (lookW.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookW.normalized, Vector3.up), dt * 8f);
                scrubPhase += dt * 7.5f;
                spotTimer -= dt;
                pedAi?.SetWasherState(active: true, walking: false, scrubbing: true, scrubPhase);
                UpdateBrushPose(scrubbing: true, walking: false);
                bridge.bus.WashBus(dt * 12f);

                if (spotTimer <= 0f)
                {
                    spotIdx++;
                    if (spotIdx < BusWashLocalOffsets.Length)
                    {
                        StopSoap();
                        state = State.WalkToSpot;
                    }
                    else
                    {
                        StopSoap();
                        bridge.bus.WashBus(100f);
                        string note = "COMPLIMENTARY ENA CREW WASH";
                        if (chargeFeeOnFinish && StreetGameLoop.Instance != null && StreetGameLoop.Instance.TrySpendKes(200))
                            note = "-KES 200";
                        bridge.rig?.ShowHudToast($"BUS WASHED & SHINING! (100% CLEAN • {note})", 3.2f);
                        cooldownUntil = Time.time + 150f;
                        state = State.WalkHome;
                    }
                }
            }
            else if (state == State.WalkHome)
            {
                Vector3 homeW = transform.parent != null ? transform.parent.TransformPoint(homeLocalPos) : homeLocalPos;
                if (MoveTowardWorld(homeW, 1.75f, dt))
                {
                    transform.localRotation = homeLocalRot;
                    pedAi?.SetWasherState(active: false, walking: false, scrubbing: false, 0f);
                    UpdateBrushPose(scrubbing: false, walking: false);
                    state = State.Idle;
                }
                else
                {
                    pedAi?.SetWasherState(active: true, walking: true, scrubbing: false, 0f);
                    UpdateBrushPose(scrubbing: false, walking: true);
                }
            }
        }

        private void StopSoap()
        {
            if (soapParticles != null && soapParticles.isPlaying) soapParticles.Stop();
        }

        private bool MoveTowardWorld(Vector3 goalW, float speed, float dt)
        {
            Vector3 to = goalW - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.25f) return true;
            Vector3 dir = to / dist;
            transform.position += dir * Mathf.Min(dist, speed * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 8f);
            return false;
        }
    }
}
