using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace KenyaStreetSim
{
    /// <summary>
    /// ETS2-grade live 3D Coach Cockpit controller for the Marcopolo Paradiso 1800 DD:
    ///   - Shows the sculpted 3D dashboard, steering wheel, stalks, air-brake lever, rocker switches,
    ///     wipers, and live RenderTexture left/right rear-view mirrors when in Cockpit View.
    ///   - Animates analog Speedometer (0-140 km/h) & Tachometer (0-3000 RPM) needles live.
    ///   - Animates steering wheel (+/-450 deg), turn-signal stalk, retarder stalk, air-brake lever,
    ///     gear shifter, dual 3D windshield wipers, and all 6 illuminated 3D rocker switches + telltales.
    /// </summary>
    public class MarcopoloEts2Cockpit : MonoBehaviour
    {
        [Header("Core References")]
        public MarcopoloBusController bus;
        public GameObject cockpitRigRoot;

        [Header("Steering & Analog Gauges")]
        public Transform cockpitSteeringWheel;
        public Transform speedNeedlePivot;
        public Transform rpmNeedlePivot;
        public TextMeshPro tripComputerText;
        public TextMeshPro navScreenText;

        [Header("Physical Animated Controls")]
        public Transform indicatorStalkPivot;
        public Transform retarderStalkPivot;
        public Transform airBrakeLeverPivot;
        public Transform gearShiftLeverPivot;
        public Transform wiperPivotL;
        public Transform wiperPivotR;

        [Header("6 Illuminated 3D Rocker Switches & LEDs")]
        // 0=Headlights, 1=Hazard, 2=Wipers, 3=Cabin, 4=ParkBrake, 5=Retarder
        public Transform[] rockerSwitches;
        public Renderer[] rockerLeds;

        [Header("Dashboard Telltale Icons")]
        public Renderer telltaleLeft;
        public Renderer telltaleRight;
        public Renderer telltaleHeadlights;
        public Renderer telltaleBrake;
        public Renderer telltaleHazard;
        public Renderer telltaleWipers;
        public Renderer telltaleCruise;

        [Header("Live ETS2 Left & Right Side Mirrors")]
        public Renderer[] leftMirrorSurfaces;
        public Renderer[] rightMirrorSurfaces;
        public Transform leftMirrorCameraAnchor;
        public Transform rightMirrorCameraAnchor;

        private bool cockpitActive = true;
        private Camera leftMirrorCam;
        private Camera rightMirrorCam;
        private RenderTexture leftRt;
        private RenderTexture rightRt;
        private Material leftMirrorMat;
        private Material rightMirrorMat;

        private Quaternion wheelRestRot = Quaternion.identity;
        private Quaternion speedRestRot = Quaternion.identity;
        private Quaternion rpmRestRot = Quaternion.identity;
        private Quaternion indStalkRest = Quaternion.identity;
        private Quaternion retStalkRest = Quaternion.identity;
        private Quaternion airBrakeRest = Quaternion.identity;
        private Quaternion gearShiftRest = Quaternion.identity;
        private Quaternion[] rockerRestRots;
        private float wiperPhase;
        private float airBrakeLerp;
        private float indStalkLerp;
        private float retStalkLerp;
        private float gearLeverLerp;
        private float[] rockerLerps;

        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (bus == null) bus = GetComponent<MarcopoloBusController>();
            mpb = new MaterialPropertyBlock();

            if (cockpitSteeringWheel != null) wheelRestRot = cockpitSteeringWheel.localRotation;
            if (speedNeedlePivot != null) speedRestRot = speedNeedlePivot.localRotation;
            if (rpmNeedlePivot != null) rpmRestRot = rpmNeedlePivot.localRotation;
            if (indicatorStalkPivot != null) indStalkRest = indicatorStalkPivot.localRotation;
            if (retarderStalkPivot != null) retStalkRest = retarderStalkPivot.localRotation;
            if (airBrakeLeverPivot != null) airBrakeRest = airBrakeLeverPivot.localRotation;
            if (gearShiftLeverPivot != null) gearShiftRest = gearShiftLeverPivot.localRotation;

            if (rockerSwitches != null && rockerSwitches.Length > 0)
            {
                rockerRestRots = new Quaternion[rockerSwitches.Length];
                rockerLerps = new float[rockerSwitches.Length];
                for (int i = 0; i < rockerSwitches.Length; i++)
                {
                    if (rockerSwitches[i] != null)
                        rockerRestRots[i] = rockerSwitches[i].localRotation;
                }
            }

            SetupMirror("LeftMirror", leftMirrorCameraAnchor, leftMirrorSurfaces, out leftRt, out leftMirrorCam, out leftMirrorMat);
            SetupMirror("RightMirror", rightMirrorCameraAnchor, rightMirrorSurfaces, out rightRt, out rightMirrorCam, out rightMirrorMat);
            SetCockpitVisible(cockpitActive);
        }

        private void OnDestroy()
        {
            if (leftMirrorCam != null) leftMirrorCam.targetTexture = null;
            if (rightMirrorCam != null) rightMirrorCam.targetTexture = null;
            if (leftRt != null) { leftRt.Release(); Destroy(leftRt); }
            if (rightRt != null) { rightRt.Release(); Destroy(rightRt); }
            if (leftMirrorMat != null) Destroy(leftMirrorMat);
            if (rightMirrorMat != null) Destroy(rightMirrorMat);
        }

        public void SetCockpitVisible(bool visible)
        {
            cockpitActive = visible;
            if (cockpitRigRoot != null && cockpitRigRoot.activeSelf != visible)
                cockpitRigRoot.SetActive(visible);
            if (leftMirrorCam != null && leftMirrorCam.enabled != visible)
                leftMirrorCam.enabled = visible;
            if (rightMirrorCam != null && rightMirrorCam.enabled != visible)
                rightMirrorCam.enabled = visible;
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

            rt = new RenderTexture(384, 512, 16, RenderTextureFormat.Default)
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
            mirrorCam.fieldOfView = 42f;
            mirrorCam.nearClipPlane = 0.25f;
            mirrorCam.farClipPlane = 450f;
            mirrorCam.depth = -5f;
            mirrorCam.allowHDR = false;
            mirrorCam.allowMSAA = false;
            mirrorCam.enabled = cockpitActive;

            var urpData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = false;
            urpData.renderShadows = false;
            urpData.antialiasing = AntialiasingMode.None;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            mat = new Material(unlitShader);
            mat.SetTexture("_BaseMap", rt);
            mat.mainTexture = rt;
            // Mirror horizontally like a real glass wing mirror
            mat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
            mat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            mat.mainTextureScale = new Vector2(-1f, 1f);
            mat.mainTextureOffset = new Vector2(1f, 0f);
            mat.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1f, 1f));

            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] != null)
                    surfaces[i].sharedMaterial = mat;
            }
        }

        private void LateUpdate()
        {
            if (!cockpitActive || bus == null) return;
            float dt = Time.deltaTime;

            // 1. Sculpted 3D Steering Wheel (+/-450 deg real multi-turn coach steering!)
            if (cockpitSteeringWheel != null)
            {
                float wheelAngle = -bus.SmoothedSteer * 450f;
                cockpitSteeringWheel.localRotation = wheelRestRot * Quaternion.AngleAxis(wheelAngle, Vector3.up);
            }

            // 2. Live Sweeping Analog Speedometer (0-140 km/h) & Tachometer (0-3000 RPM) Needles
            if (speedNeedlePivot != null)
            {
                float speed01 = Mathf.Clamp01(bus.CurrentSpeedKmh / 140f);
                float deg = Mathf.Lerp(132f, -132f, speed01);
                speedNeedlePivot.localRotation = speedRestRot * Quaternion.Euler(0f, 0f, deg);
            }
            if (rpmNeedlePivot != null)
            {
                float rpm01 = Mathf.Clamp01(bus.EngineRpm / 3000f);
                float deg = Mathf.Lerp(132f, -132f, rpm01);
                rpmNeedlePivot.localRotation = rpmRestRot * Quaternion.Euler(0f, 0f, deg);
            }

            // 3. Physical Column Stalks, Red Air-Brake Lever & Gear Shifter
            float targetInd = bus.IndicatorState == -1 ? -1f : (bus.IndicatorState == 1 ? 1f : 0f);
            indStalkLerp = Mathf.MoveTowards(indStalkLerp, targetInd, dt * 10f);
            if (indicatorStalkPivot != null)
                indicatorStalkPivot.localRotation = indStalkRest * Quaternion.Euler(0f, 0f, indStalkLerp * 18f);

            float targetRet = bus.RetarderStage * 0.5f + (bus.WipersOn ? 0.35f : 0f);
            retStalkLerp = Mathf.MoveTowards(retStalkLerp, targetRet, dt * 8f);
            if (retarderStalkPivot != null)
                retarderStalkPivot.localRotation = retStalkRest * Quaternion.Euler(0f, 0f, -retStalkLerp * 22f);

            airBrakeLerp = Mathf.MoveTowards(airBrakeLerp, bus.ParkingBrakeOn ? 1f : 0f, dt * 7f);
            if (airBrakeLeverPivot != null)
                airBrakeLeverPivot.localRotation = airBrakeRest * Quaternion.Euler(-airBrakeLerp * 36f, 0f, 0f);

            float targetGearPos = bus.GearLabel == "R" ? -1f : (bus.GearLabel.StartsWith("D") ? 1f : 0f);
            gearLeverLerp = Mathf.MoveTowards(gearLeverLerp, targetGearPos, dt * 8f);
            if (gearShiftLeverPivot != null)
                gearShiftLeverPivot.localRotation = gearShiftRest * Quaternion.Euler(gearLeverLerp * 16f, 0f, 0f);

            // 4. Dual 3D Windshield Wipers (rest horizontally flat along cowl at -82 deg, sweep upward across glass when ON)
            if (bus.WipersOn)
            {
                wiperPhase += dt * 4.2f;
                float sweep = (0.5f - 0.5f * Mathf.Cos(wiperPhase)) * 68f;
                if (wiperPivotL != null) wiperPivotL.localRotation = Quaternion.Euler(0f, 0f, -82f + sweep);
                if (wiperPivotR != null) wiperPivotR.localRotation = Quaternion.Euler(0f, 0f, -82f + sweep);
            }
            else if (wiperPhase > 0.01f)
            {
                wiperPhase = Mathf.MoveTowards(wiperPhase, 0f, dt * 6f);
                if (wiperPivotL != null) wiperPivotL.localRotation = Quaternion.Euler(0f, 0f, -82f);
                if (wiperPivotR != null) wiperPivotR.localRotation = Quaternion.Euler(0f, 0f, -82f);
            }

            // 5. All 6 Illuminated 3D Rocker Switches & LEDs
            bool blink = bus.BlinkPhaseOn;
            bool[] swStates =
            {
                bus.HeadlightsOn,
                bus.HazardsActive,
                bus.WipersOn,
                bus.CabinLightsOn,
                bus.ParkingBrakeOn,
                bus.RetarderStage > 0
            };
            Color[] swColors =
            {
                new Color(0.12f, 0.95f, 0.42f), // 0 Headlights Green
                new Color(1.00f, 0.14f, 0.10f), // 1 Hazards Red
                new Color(0.10f, 0.85f, 1.00f), // 2 Wipers Cyan
                new Color(1.00f, 0.78f, 0.18f), // 3 Cabin Warm Amber
                new Color(1.00f, 0.14f, 0.10f), // 4 Parking Brake Red
                new Color(1.00f, 0.58f, 0.08f)  // 5 Retarder Amber
            };

            if (rockerSwitches != null && rockerRestRots != null)
            {
                for (int i = 0; i < rockerSwitches.Length && i < swStates.Length; i++)
                {
                    rockerLerps[i] = Mathf.MoveTowards(rockerLerps[i], swStates[i] ? 1f : 0f, dt * 12f);
                    if (rockerSwitches[i] != null)
                        rockerSwitches[i].localRotation = rockerRestRots[i] * Quaternion.Euler(Mathf.Lerp(-12f, 12f, rockerLerps[i]), 0f, 0f);
                }
            }
            if (rockerLeds != null)
            {
                for (int i = 0; i < rockerLeds.Length && i < swStates.Length; i++)
                {
                    bool lit = (i == 1) ? (swStates[i] && blink) : swStates[i];
                    SetIndicatorGlow(rockerLeds[i], swColors[i], lit ? 3.2f : 0.08f);
                }
            }

            // 6. Glowing Cluster Telltale Icons
            SetIndicatorGlow(telltaleLeft,       new Color(0.10f, 1.00f, 0.30f), (bus.LeftIndicatorActive && blink) ? 4.2f : 0.04f);
            SetIndicatorGlow(telltaleRight,      new Color(0.10f, 1.00f, 0.30f), (bus.RightIndicatorActive && blink) ? 4.2f : 0.04f);
            SetIndicatorGlow(telltaleHeadlights, new Color(0.14f, 0.85f, 1.00f), bus.HeadlightsOn ? 3.5f : 0.04f);
            SetIndicatorGlow(telltaleBrake,      new Color(1.00f, 0.12f, 0.10f), bus.IsBraking ? 4.5f : 0.04f);
            SetIndicatorGlow(telltaleHazard,     new Color(1.00f, 0.18f, 0.08f), (bus.HazardsActive && blink) ? 4.5f : 0.04f);
            SetIndicatorGlow(telltaleWipers,     new Color(0.12f, 0.88f, 1.00f), bus.WipersOn ? 3.2f : 0.04f);
            SetIndicatorGlow(telltaleCruise,     new Color(0.18f, 0.96f, 0.55f), bus.CruiseControlOn ? 3.5f : 0.04f);

            // 7. Live Center Trip Computer LCD & Infotainment Monitor Text
            if (tripComputerText != null)
            {
                string cc = bus.CruiseControlOn ? $"CC {bus.CruiseTargetKmh:0}" : "CC OFF";
                string ret = bus.RetarderStage > 0 ? $"RET {bus.RetarderStage}" : "RET 0";
                tripComputerText.text =
                    $"<b>{Mathf.RoundToInt(bus.CurrentSpeedKmh):000}</b> km/h  <color=#FFD24A><b>{bus.GearLabel}</b></color>\n" +
                    $"AIR {bus.AirPressureBar:0.0} BAR | FUEL {bus.FuelPercent:0}%\n" +
                    $"{ret} | {cc} | {bus.OdometerKm:0.0} km";
            }

            if (navScreenText != null)
            {
                string sigStr = bus.HazardsActive ? "HAZARD" : (bus.LeftIndicatorActive ? "< LEFT" : (bus.RightIndicatorActive ? "RIGHT >" : "OFF"));
                navScreenText.text =
                    "<b><color=#29D8FF>MARCOPOLO 1800 DD</color></b>\n" +
                    $"SPD: <b>{Mathf.RoundToInt(bus.CurrentSpeedKmh):0} km/h</b> | RPM: {Mathf.RoundToInt(bus.EngineRpm)}\n" +
                    $"LIGHTS: {(bus.HeadlightsOn ? "<color=#38FF7A>ON</color>" : "OFF")} | SIG: <color=#FFB82E>{sigStr}</color>\n" +
                    $"WIPER: {(bus.WipersOn ? "<color=#29D8FF>ON</color>" : "OFF")} | CABIN: {(bus.CabinLightsOn ? "<color=#FFD24A>ON</color>" : "OFF")}\n" +
                    $"P-BRAKE: {(bus.ParkingBrakeOn ? "<color=#FF4238>LOCKED</color>" : "<color=#38FF7A>FREE</color>")} | RET: {bus.RetarderStage}/2";
            }
        }

        private void SetIndicatorGlow(Renderer r, Color color, float intensity)
        {
            if (r == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            if (r.sharedMaterial != null) r.sharedMaterial.EnableKeyword("_EMISSION");
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, intensity > 0.25f ? color : color * 0.16f);
            mpb.SetColor(EmissionColorId, intensity > 0.25f ? (color * intensity) : Color.black);
            r.SetPropertyBlock(mpb);
        }
    }
}
