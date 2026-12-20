using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Animates Kenyan savanna wildlife (Zebras, Giraffes, Gazelles around Narok/Maasai Mara
    /// and Elephants/Zebras around Voi/Tsavo) calmly grazing or walking across highway wildlife corridors.
    /// Automatically yields cleanly if the player vehicle is right in front so driving stays realistic & smooth.
    /// </summary>
    public class KenyaWildlifeAI : MonoBehaviour
    {
        public Vector3 startPoint;
        public Vector3 endPoint;
        public float walkSpeed = 1.9f;
        public float phaseOffset;
        public bool isGrazerOnly;
        public Transform[] legs;
        public Transform neckPivot;
        public string animalName = "Wildlife";
        public int fineKes = 15000;

        private float progress;
        private float direction = 1f;
        private float pauseTimer;
        private bool isDead;
        private float fallT;
        private Quaternion deathStartRot;
        private Renderer[] cachedRends;
        private bool rendsOn = true;

        private void Start()
        {
            cachedRends = GetComponentsInChildren<Renderer>(true);
            progress = Mathf.Clamp01(phaseOffset % 1f);
            direction = (phaseOffset >= 1f) ? -1f : 1f;
            if (!isGrazerOnly)
            {
                Vector3 p = Vector3.Lerp(startPoint, endPoint, progress);
                p.y = KenyaNetworkData.GetElevationAt(p.x, p.z);
                transform.position = p;
            }
        }

        private void SetRenderersVisible(bool vis)
        {
            if (rendsOn == vis || cachedRends == null) return;
            rendsOn = vis;
            for (int i = 0; i < cachedRends.Length; i++)
                if (cachedRends[i] != null) cachedRends[i].enabled = vis;
        }

        private void Update()
        {
            var bridge = EnaCoachKenyaMapBridge.Instance;
            var g7Bus = (bridge != null && bridge.bus != null) ? bridge.bus : null;
            var loop = StreetGameLoop.Instance;
            Transform playerTr = g7Bus != null ? g7Bus.transform : (loop != null && loop.ActiveVehicle != null ? loop.ActiveVehicle.transform : null);

            if (playerTr != null)
            {
                Vector3 dCam = playerTr.position - transform.position;
                dCam.y = 0f;
                float d2 = dCam.sqrMagnitude;
                bool wantVis = d2 <= (rendsOn ? 275f * 275f : 245f * 245f);
                if (wantVis != rendsOn) SetRenderersVisible(wantVis);
                if (!wantVis) return; // Zero GPU/CPU cost for distant livestock & wildlife across Kenya!
            }

            if (isDead)
            {
                if (fallT < 1f)
                {
                    fallT = Mathf.Clamp01(fallT + Time.deltaTime * 3.2f);
                    float ease = Mathf.SmoothStep(0f, 1f, fallT);
                    transform.localRotation = deathStartRot * Quaternion.Euler(0f, 0f, 90f * ease);
                }
                return;
            }

            // Detect real collision with player's ENA Coach (or legacy vehicle): animal falls over & dies + instant ETS2 fine!
            if (playerTr != null)
            {
                Vector3 dBus = playerTr.position - transform.position;
                dBus.y = 0f;
                float hitRadius = g7Bus != null ? 3.85f : 3.2f;
                float spdKmh = g7Bus != null ? g7Bus.CurrentSpeedKmh : (loop != null && loop.ActiveVehicle != null ? loop.ActiveVehicle.SpeedKmh : 0f);
                if (dBus.sqrMagnitude < hitRadius * hitRadius && spdKmh > 6f)
                {
                    isDead = true;
                    fallT = 0f;
                    deathStartRot = transform.localRotation;
                    if (g7Bus != null)
                    {
                        if (g7Bus.busRigidbody != null) g7Bus.busRigidbody.linearVelocity *= 0.84f;
                        g7Bus.SetConditionPercent(g7Bus.ConditionPercent - 3.5f);
                    }
                    EnaCoachJourneyDirector.Instance?.ApplyAnimalCollisionFine(animalName, fineKes);
                    return;
                }
            }

            if (isGrazerOnly)
            {
                // Gentle grazing head/neck bob beside the road
                if (neckPivot != null)
                {
                    float graze = Mathf.Sin(Time.time * 1.15f + phaseOffset * 4f) * 14f;
                    neckPivot.localRotation = Quaternion.Euler(graze + 12f, 0f, 0f);
                }
                return;
            }

            Vector3 target = direction > 0f ? endPoint : startPoint;
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;

            // Yield gently if player's bus/truck is very close ahead along the crossing!
            bool yieldToPlayer = false;
            if (playerTr != null)
            {
                Vector3 toVeh = playerTr.position - transform.position;
                toVeh.y = 0f;
                float d = toVeh.magnitude;
                if (d < 13.5f && Vector3.Dot(toVeh.normalized, transform.forward) > 0.25f)
                {
                    yieldToPlayer = true;
                }
            }

            bool walking = false;
            if (pauseTimer > 0f)
            {
                pauseTimer -= Time.deltaTime;
            }
            else if (!yieldToPlayer)
            {
                float pathLen = Mathf.Max(2f, Vector3.Distance(startPoint, endPoint));
                progress += (direction * walkSpeed / pathLen) * Time.deltaTime;
                if (progress >= 1f)
                {
                    progress = 1f;
                    direction = -1f;
                    pauseTimer = 3.5f;
                }
                else if (progress <= 0f)
                {
                    progress = 0f;
                    direction = 1f;
                    pauseTimer = 3.5f;
                }
                walking = true;
            }

            Vector3 worldPos = Vector3.Lerp(startPoint, endPoint, progress);
            worldPos.y = KenyaNetworkData.GetElevationAt(worldPos.x, worldPos.z);
            transform.position = worldPos;

            Vector3 moveDir = (direction > 0f ? (endPoint - startPoint) : (startPoint - endPoint));
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion wantRot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, wantRot, Time.deltaTime * 4f);
            }

            // Articulated leg stride & gentle neck motion (plus organic walking bob/sway for sculpted Blender animals!)
            float stridePhase = walking ? Time.time * 5.2f + phaseOffset * 3f : 0f;
            if (legs != null && legs.Length > 0)
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    if (legs[i] == null) continue;
                    float swing = walking ? Mathf.Sin(stridePhase + (i % 2 == 0 ? 0f : Mathf.PI)) * 18f : 0f;
                    legs[i].localRotation = Quaternion.Euler(swing, 0f, 0f);
                }
            }
            else if (transform.childCount > 0)
            {
                var meshChild = transform.GetChild(0);
                float bob = walking ? Mathf.Abs(Mathf.Sin(stridePhase)) * 0.06f : 0f;
                float sway = walking ? Mathf.Sin(stridePhase) * 2.4f : 0f;
                meshChild.localPosition = new Vector3(0f, bob, 0f);
                meshChild.localRotation = Quaternion.Euler(0f, 180f, sway);
            }
            if (neckPivot != null)
            {
                float nod = walking ? Mathf.Sin(stridePhase * 0.5f) * 5f : (Mathf.Sin(Time.time * 1.2f + phaseOffset) * 12f + 10f);
                neckPivot.localRotation = Quaternion.Euler(nod, 0f, 0f);
            }
        }
    }
}
