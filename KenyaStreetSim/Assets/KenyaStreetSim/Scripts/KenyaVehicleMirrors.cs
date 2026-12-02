using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KenyaStreetSim
{
    /// <summary>
    /// Live ETS2-style rear-view Left & Right Side Mirrors + Live 3D Cockpit Dashboard Telemetry.
    /// Uses lightweight RenderTextures (256x384) and ONLY renders mirror cameras while the player
    /// is inside Cockpit view (C key) so frame rate stays smooth across the entire Kenya map.
    /// </summary>
    public class KenyaVehicleMirrors : MonoBehaviour
    {
        [Header("Mirror Render Targets")]
        public Renderer[] leftMirrorSurfaces;
        public Renderer[] rightMirrorSurfaces;
        public Transform leftMirrorCameraAnchor;
        public Transform rightMirrorCameraAnchor;

        [Header("Live 3D Dashboard Telemetry")]
        public TextMeshPro dashSpeedText;
        public TextMeshPro dashStatusText;
        [Tooltip("Optional interior-only cockpit rig (hidden in exterior Chase view, shown cleanly when pressing C)")]
        public GameObject cockpitOnlyRig;

        public static RenderTexture ActiveReverseTexture { get; private set; }
        public static bool IsReverseMonitorActive { get; private set; }
        public static RenderTexture ActiveLeftMirrorTexture { get; private set; }
        public static RenderTexture ActiveRightMirrorTexture { get; private set; }
        public static bool VirtualMirrorsRequested { get; set; }

        private Camera leftMirrorCam;
        private Camera rightMirrorCam;
        private Camera reverseCam;
        private RenderTexture leftRt;
        private RenderTexture rightRt;
        private RenderTexture reverseRt;
        private Material leftMirrorMat;
        private Material rightMirrorMat;
        private KenyaStreetVehicle vehicle;

        private void Awake()
        {
            vehicle = GetComponent<KenyaStreetVehicle>();
            if (cockpitOnlyRig != null) cockpitOnlyRig.SetActive(false);
            SetupMirror("LeftMirror", leftMirrorCameraAnchor, leftMirrorSurfaces, out leftRt, out leftMirrorCam, out leftMirrorMat);
            SetupMirror("RightMirror", rightMirrorCameraAnchor, rightMirrorSurfaces, out rightRt, out rightMirrorCam, out rightMirrorMat);
            SetupReverseBackupCamera();
        }

        private void OnDestroy()
        {
            if (ActiveReverseTexture == reverseRt)
            {
                ActiveReverseTexture = null;
                IsReverseMonitorActive = false;
            }
            if (ActiveLeftMirrorTexture == leftRt) ActiveLeftMirrorTexture = null;
            if (ActiveRightMirrorTexture == rightRt) ActiveRightMirrorTexture = null;
            if (leftMirrorCam != null) leftMirrorCam.targetTexture = null;
            if (rightMirrorCam != null) rightMirrorCam.targetTexture = null;
            if (reverseCam != null) reverseCam.targetTexture = null;
            if (leftRt != null) { leftRt.Release(); Destroy(leftRt); }
            if (rightRt != null) { rightRt.Release(); Destroy(rightRt); }
            if (reverseRt != null) { reverseRt.Release(); Destroy(reverseRt); }
            if (leftMirrorMat != null) Destroy(leftMirrorMat);
            if (rightMirrorMat != null) Destroy(rightMirrorMat);
        }

        private void SetupReverseBackupCamera()
        {
            reverseRt = new RenderTexture(480, 270, 16, RenderTextureFormat.Default)
            {
                name = $"{name}_ReverseCam_RT",
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear
            };
            reverseRt.Create();

            var bc = GetComponent<BoxCollider>();
            float rearZ = bc != null ? (bc.center.z - bc.size.z * 0.5f - 0.10f) : -7.25f;
            float camY = bc != null ? Mathf.Clamp(bc.center.y + bc.size.y * 0.42f, 2.25f, 3.45f) : 2.90f;

            var camGo = new GameObject("RearBackupCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, camY, rearZ);
            camGo.transform.localRotation = Quaternion.Euler(20f, 180f, 0f);

            reverseCam = camGo.AddComponent<Camera>();
            reverseCam.targetTexture = reverseRt;
            reverseCam.fieldOfView = 76f;
            reverseCam.nearClipPlane = 0.20f;
            reverseCam.farClipPlane = 180f;
            reverseCam.depth = -6f;
            reverseCam.allowHDR = false;
            reverseCam.allowMSAA = false;
            reverseCam.enabled = false;

            var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = false;
            urpData.renderShadows = false;
            urpData.antialiasing = AntialiasingMode.None;
        }

        private void SetupMirror(
            string label,
            Transform camAnchor,
            Renderer[] surfaces,
            out RenderTexture rt,
            out Camera mirrorCam,
            out Material mat)
        {
            rt = null;
            mirrorCam = null;
            mat = null;
            if (camAnchor == null || surfaces == null || surfaces.Length == 0) return;

            rt = new RenderTexture(512, 640, 16, RenderTextureFormat.Default)
            {
                name = $"{name}_{label}_RT",
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear
            };
            rt.Create();

            var camGo = new GameObject($"{label}Camera");
            camGo.transform.SetParent(camAnchor, false);
            camGo.transform.localPosition = Vector3.zero;
            camGo.transform.localRotation = Quaternion.identity;

            mirrorCam = camGo.AddComponent<Camera>();
            mirrorCam.targetTexture = rt;
            mirrorCam.fieldOfView = 46f;
            mirrorCam.nearClipPlane = 0.25f;
            mirrorCam.farClipPlane = 360f;
            mirrorCam.depth = -5f;
            mirrorCam.allowHDR = true;
            mirrorCam.allowMSAA = true;
            mirrorCam.enabled = false;

            var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = false;
            urpData.renderShadows = false;
            urpData.antialiasing = AntialiasingMode.None;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Texture");
            mat = new Material(unlitShader);
            mat.SetTexture("_BaseMap", rt);
            mat.mainTexture = rt;
            // Flip horizontally so the rear-view camera reflects like a real physical vehicle mirror!
            mat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
            mat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            mat.mainTextureScale = new Vector2(-1f, 1f);
            mat.mainTextureOffset = new Vector2(1f, 0f);
            mat.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1f, 1f));

            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] != null)
                {
                    surfaces[i].sharedMaterial = mat;
                }
            }
        }

        private void LateUpdate()
        {
            var loop = StreetGameLoop.Instance;
            bool rwActive = RealWorld.KenyaRealWorldDriveController.IsDrivingActive && RealWorld.KenyaRealWorldDriveController.ActiveVehicleStatic == vehicle;
            bool isActiveVehicle = (loop != null && loop.ActiveVehicle == vehicle) || rwActive;
            bool running = (loop != null && loop.State == StreetGameLoop.RunState.Running) || rwActive;
            var activeCam = loop != null ? loop.streetCamera : RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic;
            bool inCockpit = isActiveVehicle &&
                             activeCam != null &&
                             activeCam.CurrentMode == KenyaStreetCamera.CameraMode.CockpitRHD &&
                             running;
            bool needMirrors = isActiveVehicle && running && (inCockpit || VirtualMirrorsRequested);

            if (cockpitOnlyRig != null && cockpitOnlyRig.activeSelf != inCockpit)
            {
                cockpitOnlyRig.SetActive(inCockpit);
            }
            if (leftMirrorCam != null && leftMirrorCam.enabled != needMirrors)
            {
                leftMirrorCam.enabled = needMirrors;
            }
            if (rightMirrorCam != null && rightMirrorCam.enabled != needMirrors)
            {
                rightMirrorCam.enabled = needMirrors;
            }
            if (isActiveVehicle)
            {
                ActiveLeftMirrorTexture  = needMirrors ? leftRt : null;
                ActiveRightMirrorTexture = needMirrors ? rightRt : null;
            }

            bool reversingNow = isActiveVehicle && vehicle != null && vehicle.IsReversingActive && running;
            if (reverseCam != null && reverseCam.enabled != reversingNow)
            {
                reverseCam.enabled = reversingNow;
            }
            if (isActiveVehicle)
            {
                IsReverseMonitorActive = reversingNow && reverseRt != null;
                ActiveReverseTexture = IsReverseMonitorActive ? reverseRt : null;
            }

            if (inCockpit && vehicle != null)
            {
                if (dashSpeedText != null)
                {
                    dashSpeedText.text = $"{Mathf.RoundToInt(vehicle.SpeedKmh):00} km/h  |  G:{vehicle.GearLabel}";
                }
                if (dashStatusText != null)
                {
                    string sig = vehicle.HazardsOn ? "◄► HAZ"
                               : vehicle.LeftSignalOn ? "◄ LEFT"
                               : vehicle.RightSignalOn ? "RIGHT ►"
                               : "ENA GPS OK";
                    string stage = (loop != null && loop.ActiveStage != null)
                        ? loop.ActiveStage.stageName
                        : (rwActive && !string.IsNullOrEmpty(RealWorld.KenyaRealWorldDriveController.CurrentPlaceLabelStatic)
                            ? RealWorld.KenyaRealWorldDriveController.CurrentPlaceLabelStatic
                            : "KENYA");
                    if (stage.Length > 20) stage = stage.Substring(0, 20);
                    dashStatusText.text = $"{sig}\n{stage}";
                }
            }
        }
    }
}
