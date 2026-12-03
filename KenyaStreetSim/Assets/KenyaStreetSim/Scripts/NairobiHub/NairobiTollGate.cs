using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Interactive Nairobi Expressway MTC / M-Pesa Toll Plaza Barrier Arm.
    /// Smoothly detects approaching player coaches on either lane, opens the striped barrier boom
    /// automatically before contact (never blocks driving!), chimes, and announces MTC toll clearance.
    /// </summary>
    public sealed class NairobiTollGate : MonoBehaviour
    {
        public string plazaName = "NAIROBI EXPRESSWAY TOLL PLAZA";
        public int tollKsh = 250;
        public Transform[] barrierPivots;
        public Renderer[] signalLightRenderers;

        private float openBlend;
        private float lastTriggerTime = -20f;
        private MaterialPropertyBlock mpb;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            var veh = RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic;
            bool near = false;
            if (veh != null)
            {
                Vector3 delta = veh.transform.position - transform.position;
                float horizSq = delta.x * delta.x + delta.z * delta.z;
                if (horizSq < 46f * 46f && Mathf.Abs(delta.y) < 4.5f)
                {
                    near = true;
                    if (horizSq < 20f * 20f && Time.time - lastTriggerTime > 12f)
                    {
                        lastTriggerTime = Time.time;
                        KenyaStreetAudio.Instance?.PlayUiClick();
                        if (NairobiHubEconomyManager.Instance != null)
                        {
                            NairobiHubEconomyManager.Instance.ChargeExpresswayToll(plazaName, tollKsh);
                        }
                        else
                        {
                            RealWorld.KenyaRealWorldDriveController.ShowGlobalToast(
                                $"MTC EXPRESS PASS • {plazaName} — KSh {tollKsh} CLEARED • BARRIER OPEN");
                        }
                    }
                }
            }

            float target = near ? 1f : 0f;
            openBlend = Mathf.MoveTowards(openBlend, target, Time.deltaTime * (near ? 4.2f : 1.6f));

            if (barrierPivots != null)
            {
                // Positive +Z rotation in Unity left-handed coords lifts the +X boom cleanly UPWARD toward +Y!
                float angle = Mathf.Lerp(0f, +82f, openBlend * openBlend * (3f - 2f * openBlend));
                for (int i = 0; i < barrierPivots.Length; i++)
                {
                    if (barrierPivots[i] != null)
                        barrierPivots[i].localRotation = Quaternion.Euler(0f, 0f, angle);
                }
            }

            if (signalLightRenderers != null && signalLightRenderers.Length > 0)
            {
                if (mpb == null) mpb = new MaterialPropertyBlock();
                Color col = near ? new Color(0.12f, 0.95f, 0.36f) : new Color(0.96f, 0.72f, 0.12f);
                Color em = col * (near ? 2.4f : 1.5f);
                mpb.SetColor(BaseColorId, col);
                mpb.SetColor(EmissionColorId, em);
                for (int i = 0; i < signalLightRenderers.Length; i++)
                {
                    if (signalLightRenderers[i] != null)
                        signalLightRenderers[i].SetPropertyBlock(mpb);
                }
            }
        }
    }
}
