using TMPro;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Live ETS2-style 3D Coach Cockpit Driver for KenyaTownStreets.unity coaches
    /// (Scania MF 1200, MAN Lion's Coach & Marcopolo Paradiso 1800 DD).
    /// Animates the sculpted 3D steering wheel, Speedo/RPM needles, 6 illuminated rocker switches,
    /// 7 glowing telltale icons, indicator & retarder stalks, red air-brake lever, gear shifter,
    /// dual flat-parked cockpit wipers, Trip Computer LCD, and Nav Controls monitor in real time.
    /// </summary>
    public class KenyaEts2CockpitController : MonoBehaviour
    {
        [Header("Core References")]
        public KenyaStreetVehicle vehicle;
        public KenyaVehicleDoorAndWipers doorAndWipers;
        public KenyaBusPassengerCabin passengerCabin;
        public GameObject cockpitRigRoot;
        public string coachShortTitle = "MARCOPOLO 1800 DD";

        [Header("Animated 3D Dashboard Controls")]
        public Transform cockpitSteeringWheel;
        public Transform speedNeedlePivot;
        public Transform rpmNeedlePivot;
        public Transform indicatorStalkPivot;
        public Transform retarderStalkPivot;
        public Transform airBrakeLeverPivot;
        public Transform gearShiftLeverPivot;
        public Transform wiperPivotL;
        public Transform wiperPivotR;

        [Header("6 Illuminated 3D Rocker Switches")]
        public Transform[] rockerSwitches;
        public Renderer[] rockerLeds;

        [Header("7 Glowing Instrument Telltales")]
        public Renderer telltaleLeft;
        public Renderer telltaleRight;
        public Renderer telltaleHeadlights;
        public Renderer telltaleBrake;
        public Renderer telltaleHazard;
        public Renderer telltaleWipers;
        public Renderer telltaleCruise;

        [Header("Live 3D LCD & Controls Screens")]
        public TextMeshPro tripComputerText;
        public TextMeshPro navScreenText;

        private Quaternion steerBaseRot = Quaternion.identity;
        private Quaternion speedNeedleBase = Quaternion.identity;
        private Quaternion rpmNeedleBase = Quaternion.identity;
        private Quaternion indStalkBase = Quaternion.identity;
        private Quaternion retStalkBase = Quaternion.identity;
        private Quaternion airBrakeBase = Quaternion.identity;
        private Quaternion gearBase = Quaternion.identity;
        private Quaternion[] rockerBases;

        private float wiperPhase;
        private float uiRefreshTimer;
        private float smoothSpeedKmh;
        private float smoothRpm;
        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (vehicle == null) vehicle = GetComponent<KenyaStreetVehicle>();
            if (doorAndWipers == null) doorAndWipers = GetComponent<KenyaVehicleDoorAndWipers>();
            if (passengerCabin == null) passengerCabin = GetComponent<KenyaBusPassengerCabin>();
            mpb = new MaterialPropertyBlock();

            if (cockpitSteeringWheel != null) steerBaseRot = cockpitSteeringWheel.localRotation;
            if (speedNeedlePivot != null) speedNeedleBase = speedNeedlePivot.localRotation;
            if (rpmNeedlePivot != null) rpmNeedleBase = rpmNeedlePivot.localRotation;
            if (indicatorStalkPivot != null) indStalkBase = indicatorStalkPivot.localRotation;
            if (retarderStalkPivot != null) retStalkBase = retarderStalkPivot.localRotation;
            if (airBrakeLeverPivot != null) airBrakeBase = airBrakeLeverPivot.localRotation;
            if (gearShiftLeverPivot != null) gearBase = gearShiftLeverPivot.localRotation;

            if (rockerSwitches != null && rockerSwitches.Length > 0)
            {
                rockerBases = new Quaternion[rockerSwitches.Length];
                for (int i = 0; i < rockerSwitches.Length; i++)
                {
                    if (rockerSwitches[i] != null)
                        rockerBases[i] = rockerSwitches[i].localRotation;
                }
            }

            PolishCockpitLeatheretteContrast();
        }

        /// <summary>Elevates the 3D cockpit dash cowl from flat matte grey to deep Swedish/German satin charcoal leatherette so backlit gauges & LCDs pop!</summary>
        private void PolishCockpitLeatheretteContrast()
        {
            if (cockpitRigRoot == null) return;
            foreach (var r in cockpitRigRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string nm = r.gameObject.name.ToLowerInvariant();
                if (nm.Contains("dash") || nm.Contains("cowl") || nm.Contains("console") || nm.Contains("trim") || nm.Contains("pillar"))
                {
                    var mat = r.sharedMaterial;
                    if (mat == null || mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null) continue;
                    Color baseCol = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.gray;
                    // Only deepen bright/flat grey dash surfaces without touching emissive/colored indicators or mirrors
                    float sat = Mathf.Max(baseCol.r, baseCol.g, baseCol.b) - Mathf.Min(baseCol.r, baseCol.g, baseCol.b);
                    if (sat < 0.14f && baseCol.r > 0.18f && baseCol.r < 0.72f)
                    {
                        r.GetPropertyBlock(mpb);
                        mpb.SetColor(BaseColorId, new Color(0.11f, 0.13f, 0.16f, 1f));
                        r.SetPropertyBlock(mpb);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (vehicle == null) return;
            if (cockpitRigRoot != null && !cockpitRigRoot.activeInHierarchy) return;

            float dt = Time.deltaTime;
            smoothSpeedKmh = Mathf.Lerp(smoothSpeedKmh, vehicle.SpeedKmh, dt * 10f);
            smoothRpm = Mathf.Lerp(smoothRpm, vehicle.EngineRpm, dt * 10f);

            // 1. Sculpted brand steering wheel turns smoothly +/-450 deg with steering input
            if (cockpitSteeringWheel != null)
            {
                cockpitSteeringWheel.localRotation = steerBaseRot * Quaternion.Euler(0f, vehicle.SteerInput * 450f, 0f);
            }

            // 2. Live 3D Analog Speedometer (0..140 km/h -> 240 deg sweep) & RPM (0..2500 -> 240 deg sweep)
            if (speedNeedlePivot != null)
            {
                float spdT = Mathf.Clamp01(smoothSpeedKmh / 140f);
                float angle = Mathf.Lerp(-120f, 120f, spdT);
                speedNeedlePivot.localRotation = speedNeedleBase * Quaternion.Euler(0f, 0f, -angle);
            }
            if (rpmNeedlePivot != null)
            {
                float rpmT = Mathf.Clamp01(smoothRpm / 2500f);
                float angle = Mathf.Lerp(-120f, 120f, rpmT);
                rpmNeedlePivot.localRotation = rpmNeedleBase * Quaternion.Euler(0f, 0f, -angle);
            }

            // 3. Steering-column stalks (Indicator left stalk + Retarder right stalk)
            if (indicatorStalkPivot != null)
            {
                float indDeg = (vehicle.LeftSignalOn && !vehicle.HazardsOn) ? 14f
                             : (vehicle.RightSignalOn && !vehicle.HazardsOn) ? -14f : 0f;
                indicatorStalkPivot.localRotation = Quaternion.Slerp(
                    indicatorStalkPivot.localRotation,
                    indStalkBase * Quaternion.Euler(0f, 0f, indDeg),
                    dt * 12f);
            }
            if (retarderStalkPivot != null)
            {
                float retDeg = vehicle.RetarderStage * 10f;
                retarderStalkPivot.localRotation = Quaternion.Slerp(
                    retarderStalkPivot.localRotation,
                    retStalkBase * Quaternion.Euler(0f, 0f, retDeg),
                    dt * 12f);
            }

            // 4. Red pneumatic Air-Brake lever (pulls back when Parking Brake or firm air braking is active!)
            if (airBrakeLeverPivot != null)
            {
                float leverDeg = vehicle.ParkingBrakeOn ? -36f : (-18f * vehicle.BrakePressure01);
                airBrakeLeverPivot.localRotation = Quaternion.Slerp(
                    airBrakeLeverPivot.localRotation,
                    airBrakeBase * Quaternion.Euler(leverDeg, 0f, 0f),
                    dt * 10f);
            }

            // 5. Animated Gear Selector Lever (R = back, N = upright, Forward = tilted forward)
            if (gearShiftLeverPivot != null)
            {
                float pitch = vehicle.GearLabel == "R" ? -18f : (vehicle.GearLabel == "N" ? 0f : 16f);
                gearShiftLeverPivot.localRotation = Quaternion.Slerp(
                    gearShiftLeverPivot.localRotation,
                    gearBase * Quaternion.Euler(pitch, 0f, 0f),
                    dt * 10f);
            }

            // 6. Dual sleek flat-parked cockpit windshield wipers ([K])
            bool wipersActive = doorAndWipers != null && doorAndWipers.WipersOn;
            if (wipersActive)
                wiperPhase += dt * 3.8f;
            else
                wiperPhase = Mathf.MoveTowards(wiperPhase, 0f, dt * 4.5f);

            float wiperAngle = -82f + Mathf.Sin(wiperPhase) * (wipersActive ? 54f : 0f);
            if (wiperPivotL != null) wiperPivotL.localRotation = Quaternion.Euler(0f, 0f, wiperAngle);
            if (wiperPivotR != null) wiperPivotR.localRotation = Quaternion.Euler(0f, 0f, wiperAngle);

            // 7. Six illuminated, tilting 3D Rocker Switches: [0]=LIGHT, [1]=HAZ, [2]=WIPER, [3]=CABIN, [4]=DOOR, [5]=RET
            bool cabinOn = passengerCabin != null && passengerCabin.CabinLightMode > 0;
            bool doorOpen = doorAndWipers != null && doorAndWipers.DoorOpen;
            bool[] states =
            {
                vehicle.HeadlightsOn,
                vehicle.HazardsOn,
                wipersActive,
                cabinOn,
                doorOpen,
                vehicle.RetarderStage > 0
            };
            Color[] ledCols =
            {
                new Color(0.20f, 0.92f, 1.00f),
                new Color(1.00f, 0.36f, 0.12f),
                new Color(0.30f, 0.95f, 0.55f),
                new Color(1.00f, 0.84f, 0.25f),
                new Color(1.00f, 0.55f, 0.16f),
                new Color(1.00f, 0.62f, 0.14f)
            };

            if (rockerSwitches != null && rockerBases != null)
            {
                for (int i = 0; i < rockerSwitches.Length && i < states.Length; i++)
                {
                    if (rockerSwitches[i] != null)
                    {
                        float tilt = states[i] ? -16f : 12f;
                        rockerSwitches[i].localRotation = Quaternion.Slerp(
                            rockerSwitches[i].localRotation,
                            rockerBases[i] * Quaternion.Euler(tilt, 0f, 0f),
                            dt * 14f);
                    }
                    if (rockerLeds != null && i < rockerLeds.Length && rockerLeds[i] != null)
                    {
                        SetIndicatorGlow(rockerLeds[i], states[i], ledCols[i], 3.2f);
                    }
                }
            }

            // 8. Seven Glowing / Blinking ETS2 Instrument Telltales
            bool blinkOn = vehicle.BlinkPhaseOn;
            bool leftBlink = blinkOn && (vehicle.LeftSignalOn || vehicle.HazardsOn);
            bool rightBlink = blinkOn && (vehicle.RightSignalOn || vehicle.HazardsOn);

            SetIndicatorGlow(telltaleLeft,       leftBlink,                                          new Color(0.15f, 1.00f, 0.35f), 4.0f);
            SetIndicatorGlow(telltaleRight,      rightBlink,                                         new Color(0.15f, 1.00f, 0.35f), 4.0f);
            SetIndicatorGlow(telltaleHeadlights, vehicle.HeadlightsOn,                               new Color(0.20f, 0.85f, 1.00f), 3.4f);
            bool lowAirFlash = vehicle.LowAirWarningActive && (Mathf.Sin(Time.time * 10f) > 0f);
            SetIndicatorGlow(telltaleBrake,      vehicle.ParkingBrakeOn || vehicle.IsBraking || lowAirFlash, new Color(1.00f, 0.16f, 0.12f), 4.2f);
            SetIndicatorGlow(telltaleHazard,     vehicle.HazardsOn && blinkOn,                       new Color(1.00f, 0.22f, 0.10f), 4.2f);
            SetIndicatorGlow(telltaleWipers,     wipersActive,                                       new Color(0.35f, 0.90f, 1.00f), 3.0f);
            SetIndicatorGlow(telltaleCruise,     vehicle.CruiseControlOn,                            new Color(0.25f, 1.00f, 0.48f), 3.4f);

            // 9. Live Digital Trip Computer LCD & Left Center Controls Monitor (~12 Hz)
            uiRefreshTimer += dt;
            if (uiRefreshTimer >= 0.08f)
            {
                uiRefreshTimer = 0f;
                UpdateDashboardScreens(wipersActive, cabinOn, doorOpen);
            }
        }

        private void UpdateDashboardScreens(bool wipersActive, bool cabinOn, bool doorOpen)
        {
            bool lugOpen = doorAndWipers != null && doorAndWipers.LuggageBayOpen;
            string engTag = vehicle.IsCranking ? "<color=#FFD24A>CRANK</color>" : (vehicle.EngineRunning ? "<color=#44FF88>ENG:ON</color>" : "<color=#FF5544>ENG:OFF</color>");

            if (tripComputerText != null)
            {
                string cc = vehicle.CruiseControlOn ? $"<color=#44FF88>{vehicle.CruiseTargetKmh:0}k</color>" : "OFF";
                string pb = vehicle.EmergencyAirBrakeActive ? " <color=#FF3322>[LOW AIR!]</color>" : (vehicle.ParkingBrakeOn ? " <color=#FF4433>[P]</color>" : (vehicle.IsBraking ? " <color=#FFAA22>[BRK]</color>" : ""));
                
                // Real twin air-pressure circuits simulation
                string airCol = vehicle.AirPressureBar < 5.5f ? "#FF3322" : (vehicle.AirPressureBar < 7.0f ? "#FFD24A" : "#44FF88");
                string retTag = vehicle.RetarderStage > 0 ? $"<color=#38E0FF>RET {vehicle.RetarderStage}/3</color>" : "RET:0";

                tripComputerText.text =
                    $"<b>{smoothSpeedKmh:000} km/h</b>  <color=#FFD24A>{vehicle.GearLabel}</color>{pb}  {engTag}\n" +
                    $"AIR: <color={airCol}>{vehicle.AirPressureBar:0.0}B</color> | TRB: <color=#38E0FF>{vehicle.TurboBoostBar:0.0}B</color> | FUEL: <color=#44FF88>{vehicle.FuelPercent:0}%</color>\n" +
                    $"{retTag} [J] | CC: {cc} | [M/N] SHIFT";
            }

            if (navScreenText != null)
            {
                string engRich = vehicle.IsCranking ? "<color=#FFD24A>CRANKING</color>"
                               : (vehicle.EngineRunning ? "<color=#44FF88>RUNNING [U]</color>" : "<color=#FF5544>STOPPED [U]</color>");
                string sig = vehicle.HazardsOn ? "<color=#FF8822>HAZARD [Z]</color>"
                           : vehicle.LeftSignalOn ? "<color=#44FF88>◄ LEFT [Q]</color>"
                           : vehicle.RightSignalOn ? "<color=#44FF88>RIGHT [E] ►</color>" : "OFF";
                string pb = vehicle.ParkingBrakeOn ? "<color=#FF5544>P-LOCK [P]</color>"
                          : (vehicle.IsBraking ? "<color=#FFAA33>BRAKE [S]</color>" : "<color=#44FF88>READY</color>");
                string doorStr = doorOpen ? "<color=#FFD24A>OPEN [O]</color>" : "<color=#44FF88>SHUT</color>";
                string wiperStr = wipersActive ? "<color=#38E0FF>ON [K]</color>" : "OFF";
                string lgtStr = vehicle.HeadlightMode == 2 ? "<color=#FFD24A>HIGH [L]</color>" : (vehicle.HeadlightMode == 1 ? "<color=#FFD24A>LOW [L]</color>" : "OFF");
                
                string stageName = StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveStage != null
                    ? StreetGameLoop.Instance.ActiveStage.stageName.ToUpperInvariant()
                    : (RealWorld.KenyaRealWorldDriveController.HasActiveWorldController && !string.IsNullOrEmpty(RealWorld.KenyaRealWorldDriveController.CurrentPlaceLabelStatic)
                        ? RealWorld.KenyaRealWorldDriveController.CurrentPlaceLabelStatic
                        : "KENYA HIGHWAY");
                if (stageName.Length > 20) stageName = stageName.Substring(0, 20);
                string musicLbl = KenyaBusMusicPlayer.Instance != null ? KenyaBusMusicPlayer.Instance.CurrentGenreLabel : "OFF";
                string hornLbl  = KenyaStreetAudio.Instance != null ? KenyaStreetAudio.Instance.ActiveHornShortLabel : "PARARIRA";

                navScreenText.text =
                    $"<color=#38E0FF><b>{coachShortTitle}</b></color> | {engRich}\n" +
                    $"SPD: {smoothSpeedKmh:0} km/h | GEAR: {vehicle.GearLabel} | {pb}\n" +
                    $"LGT: {lgtStr} | WIPER: {wiperStr} | DOOR: {doorStr}\n" +
                    $"SIG: {sig} | HORN: {hornLbl} [H/F5]\n" +
                    $"MUSIC: <color=#55FF99>{musicLbl} [F7]</color> | <color=#FFD24A>{stageName}</color>";
            }
        }

        private void SetIndicatorGlow(Renderer r, bool active, Color col, float intensity)
        {
            if (r == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            Color baseCol = active ? col : new Color(0.10f, 0.12f, 0.14f, 1f);
            Color emit = active ? col * intensity : Color.black;
            mpb.SetColor(BaseColorId, baseCol);
            mpb.SetColor(ColorId, baseCol);
            mpb.SetColor(EmissionColorId, emit);
            r.SetPropertyBlock(mpb);
        }
    }
}
