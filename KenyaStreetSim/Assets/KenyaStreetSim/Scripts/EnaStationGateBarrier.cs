using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Auto-opening dual-arm Kenyan ENA Coach station entry/exit boom barrier:
    /// - Remains CLOSED (horizontal, red lamp, solid collider blocking lane) when nothing is passing.
    /// - Smoothly raises both red-and-white striped arms (82 deg, green lamp, collider disabled)
    ///   whenever the player's coach or any live terminal shuttle bus approaches within openRadius (25 m).
    /// - Zero per-frame allocations; sleeps cheaply when player is far (&gt; 140 m).
    /// </summary>
    public sealed class EnaStationGateBarrier : MonoBehaviour
    {
        public Transform armLeft;
        public Transform armRight;
        public Collider blockCollider;
        public Renderer lampLeft;
        public Renderer lampRight;
        public Material matLampClosed;
        public Material matLampOpen;
        public float openRadius = 25f;
        public float closeRadius = 29f;
        public float openAngleDeg = 82f;
        public float sweepSpeedDeg = 95f;

        private float currentAngle;
        private bool isOpen;
        private bool lastLampOpen;
        private bool lampInit;
        private float nextCheckTime;
        private bool wantOpen;
        private BusStageZone parentStage;
        private bool isExitGate;
        private float nextBlockToastTime;

        public bool IsOpen => isOpen;
        public float CurrentAngle => currentAngle;

        private void Start()
        {
            parentStage = GetComponentInParent<BusStageZone>();
            isExitGate = transform.parent != null && transform.parent.name == "GateOUT";
            currentAngle = 0f;
            isOpen = false;
            ApplyPose(forceLamp: true);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now >= nextCheckTime)
            {
                Vector3 pos = transform.position;
                var bridge = EnaCoachKenyaMapBridge.Instance;
                Transform playerTr = (bridge != null && bridge.bus != null) ? bridge.bus.transform : null;

                float r = wantOpen ? closeRadius : openRadius;
                float r2 = r * r;
                bool detected = false;
                float playerD2 = float.MaxValue;

                if (playerTr != null)
                {
                    float dx = playerTr.position.x - pos.x;
                    float dz = playerTr.position.z - pos.z;
                    playerD2 = dx * dx + dz * dz;
                    if (playerD2 <= r2)
                    {
                        bool hasDetour = EnaDashScreensRenderer.ActiveNavigator != null && EnaDashScreensRenderer.ActiveNavigator.HasTemporaryGpsTarget;
                        bool holdAtExit = isExitGate && !hasDetour && parentStage != null && parentStage.HasPendingMandatoryWork && parentStage.PlayerInside;
                        if (holdAtExit)
                        {
                            if (now >= nextBlockToastTime)
                            {
                                nextBlockToastTime = now + 4.0f;
                                bridge.rig?.ShowHudToast(parentStage.GetPendingExitBlockReason(), 3.8f);
                            }
                        }
                        else
                        {
                            detected = true;
                        }
                    }
                }

                // Far from player: keep shut & poll only every 0.8s (zero CPU cost across 94 station gates!)
                if (!detected && playerD2 > 140f * 140f && currentAngle <= 0.1f)
                {
                    wantOpen = false;
                    nextCheckTime = now + 0.8f;
                    return;
                }

                if (!detected && EnaDriverWalkController.IsOnFootStatic)
                {
                    Vector3 dp = EnaDriverWalkController.DriverWorldPosStatic - pos;
                    if (dp.x * dp.x + dp.z * dp.z <= 6.5f * 6.5f) detected = true;
                }

                if (!detected)
                {
                    var shuttles = EnaTerminalBusShuttle.All;
                    for (int i = 0; i < shuttles.Count; i++)
                    {
                        var sh = shuttles[i];
                        if (sh == null || sh.IsWaitingToRespawn) continue;
                        Vector3 ds = sh.transform.position - pos;
                        if (ds.x * ds.x + ds.z * ds.z <= r2) { detected = true; break; }
                    }
                }

                wantOpen = detected;
                nextCheckTime = now + 0.12f;
            }

            float target = wantOpen ? openAngleDeg : 0f;
            if (Mathf.Abs(currentAngle - target) > 0.05f)
            {
                currentAngle = Mathf.MoveTowards(currentAngle, target, sweepSpeedDeg * Time.deltaTime);
                ApplyPose(forceLamp: false);
            }
            else if (isOpen != (currentAngle > 24f))
            {
                ApplyPose(forceLamp: false);
            }
        }

        private void ApplyPose(bool forceLamp)
        {
            // armLeft sits at -Z pointing toward +Z (raise by rotating -X); armRight sits at +Z pointing toward -Z (raise by rotating +X)
            if (armLeft != null) armLeft.localRotation = Quaternion.Euler(-currentAngle, 0f, 0f);
            if (armRight != null) armRight.localRotation = Quaternion.Euler(currentAngle, 0f, 0f);

            isOpen = currentAngle > 24f;
            if (blockCollider != null && blockCollider.enabled == isOpen)
                blockCollider.enabled = !isOpen;

            if (forceLamp || !lampInit || lastLampOpen != isOpen)
            {
                lampInit = true;
                lastLampOpen = isOpen;
                Material m = isOpen ? matLampOpen : matLampClosed;
                if (m != null)
                {
                    if (lampLeft != null) lampLeft.sharedMaterial = m;
                    if (lampRight != null) lampRight.sharedMaterial = m;
                }
            }
        }
    }
}
