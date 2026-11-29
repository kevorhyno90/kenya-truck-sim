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
            SetIndicatorGlow(telltaleBrake,      vehicle.ParkingBrakeOn || vehicle.IsBraking,        new Color(1.00f, 0.16f, 0.12f), 4.0f);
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
            string engTag = vehicle.IsCranking ? "CRANK" : (vehicle.EngineRunning ? "ENG:ON" : "ENG:OFF");

            if (tripComputerText != null)
            {
                string cc = vehicle.CruiseControlOn ? $"{vehicle.CruiseTargetKmh:0}" : "OFF";
                string pb = vehicle.ParkingBrakeOn ? " [P]" : (vehicle.IsBraking ? " BRK" : "");
                tripComputerText.text =
                    $"{smoothSpeedKmh:000} km/h  {vehicle.GearLabel}{pb}  {engTag}\n" +
                    $"AIR {vehicle.AirPressureBar:0.0} BAR | FUEL {vehicle.FuelPercent:0}%\n" +
                    $"RET {vehicle.RetarderStage} | CC {cc} | [M/N] GEAR";
            }

            if (navScreenText != null)
            {
                string engRich = vehicle.IsCranking ? "<color=#FFD24A>CRANKING</color>"
                               : (vehicle.EngineRunning ? "<color=#44FF88>ON [U]</color>" : "<color=#FF5544>OFF [U]</color>");
                string sig = vehicle.HazardsOn ? "HAZARD"
                           : vehicle.LeftSignalOn ? "LEFT <"
                           : vehicle.RightSignalOn ? "> RIGHT" : "OFF";
                string pb = vehicle.ParkingBrakeOn ? "<color=#FF5544>LOCK</color>"
                          : (vehicle.IsBraking ? "<color=#FFAA33>BRAKE</color>" : "<color=#44FF88>FREE</color>");
                string doorStr = doorOpen ? "<color=#FFD24A>OPEN</color>" : "SHUT";
                string lugStr = lugOpen ? "<color=#FFD24A>OPEN</color>" : "SHUT";
                string stageName = StreetGameLoop.Instance != null && StreetGameLoop.Instance.ActiveStage != null
                    ? StreetGameLoop.Instance.ActiveStage.stageName.ToUpperInvariant()
                    : "KENYA HIGHWAY";
                if (stageName.Length > 20) stageName = stageName.Substring(0, 20);
                string musicLbl = KenyaBusMusicPlayer.Instance != null ? KenyaBusMusicPlayer.Instance.CurrentGenreLabel : "OFF";
                string hornLbl  = KenyaStreetAudio.Instance != null ? KenyaStreetAudio.Instance.ActiveHornShortLabel : "PARARIRA";

                navScreenText.text =
                    $"<color=#38E0FF><b>{coachShortTitle}</b></color> | {engRich}\n" +
                    $"SPD: {smoothSpeedKmh:0} km/h | GEAR: {vehicle.GearLabel} | BRK: {pb}\n" +
                    $"LGT: {vehicle.HeadlightModeLabel} | SIG: {sig} | DOOR: {doorStr}\n" +
                    $"HORN: {hornLbl} | MUSIC: <color=#55FF99>{musicLbl}</color>\n" +
                    $"<color=#FFD24A>{stageName}</color>";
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
