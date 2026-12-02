using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KenyaStreetSim.NairobiHub
{
    public enum NairobiContractTier
    {
        CityCommuter,
        ExpresswayVipShuttle,
        NightSafariCharter
    }

    /// <summary>
    /// Pillar 5 (ETS2 Career Mode & Kenyan Bus Sacco Empire — [J] Console!):
    /// - Persistent Kenyan Bus Sacco HQ: choose your Sacco brand, earn XP & Driver Ranks
    ///   (Rookie Driver -> Express Captain -> Senior Fleet Boss -> Nairobi Sacco Tycoon)
    /// - Select between 3 Contract Tiers (City Commuter 1.0x, Expressway VIP 1.45x, Night/Safari Charter 1.65x)
    /// - Hire up to 5 AI Sacco Drivers (KSh 6,500 each) generating real passive Sacco dividends every 45 s
    /// - Coach Condition & Wash Bay (Service + Coach Wash for KSh 600 -> +10% Clean Coach passenger tips!)
    /// </summary>
    public sealed class NairobiSaccoCareerManager : MonoBehaviour
    {
        public static NairobiSaccoCareerManager Instance { get; private set; }

        private static readonly string[] SaccoPresets =
        {
            "NAIROBI METRO EXPRESS SACCO",
            "SUPER METRO 254 SACCO",
            "EASY COACH KENYA VIP",
            "NGANYA KINGS NAIROBI",
            "TAHMEED EXECUTIVE LINERS"
        };

        private const string PrefSaccoIdx = "NH_Career_SaccoIdx";
        private const string PrefXp       = "NH_Career_XP";
        private const string PrefDrivers  = "NH_Career_AiDrivers";
        private const string PrefTier     = "NH_Career_ContractTier";
        private const string PrefClean    = "NH_Career_Clean01";
        private const string PrefCond     = "NH_Career_Cond01";

        public int SaccoNameIndex { get; private set; }
        public string SaccoName => SaccoPresets[Mathf.Clamp(SaccoNameIndex, 0, SaccoPresets.Length - 1)];
        public int CareerXp { get; private set; }
        public int HiredDrivers { get; private set; }
        public NairobiContractTier ActiveContractTier { get; private set; } = NairobiContractTier.CityCommuter;
        public float Cleanliness01 { get; private set; } = 0.96f;
        public float Condition01 { get; private set; } = 0.98f;
        public bool IsOpen => overlayRoot != null && overlayRoot.activeSelf;

        public string DriverRank => CareerXp >= 3000 ? "NAIROBI SACCO TYCOON"
                                  : (CareerXp >= 1500 ? "SENIOR FLEET BOSS"
                                  : (CareerXp >= 600  ? "EXPRESS CAPTAIN"
                                  : (CareerXp >= 200  ? "LICENSED PSV DRIVER" : "ROOKIE DRIVER")));

        public float ContractPayoutMultiplier
        {
            get
            {
                float tierMult = ActiveContractTier switch
                {
                    NairobiContractTier.ExpresswayVipShuttle => 1.45f,
                    NairobiContractTier.NightSafariCharter   => 1.65f,
                    _                                        => 1.00f
                };
                float cleanBonus = Cleanliness01 >= 0.80f ? 1.10f : 1.00f;
                return tierMult * cleanBonus;
            }
        }

        private Canvas uiCanvas;
        private GameObject overlayRoot;
        private TextMeshProUGUI headerInfoTxt;
        private TextMeshProUGUI statsTxt;
        private TextMeshProUGUI tierStatusTxt;
        private TextMeshProUGUI fleetStatusTxt;
        private TextMeshProUGUI maintStatusTxt;
        private Sprite solidSprite;

        private float passiveIncomeTimer = 45f;
        private Vector3 lastWearPos;
        private bool hasWearPos;

        private void Awake()
        {
            Instance = this;
            SaccoNameIndex = PlayerPrefs.GetInt(PrefSaccoIdx, 0);
            CareerXp = PlayerPrefs.GetInt(PrefXp, 120);
            HiredDrivers = Mathf.Clamp(PlayerPrefs.GetInt(PrefDrivers, 0), 0, 5);
            ActiveContractTier = (NairobiContractTier)Mathf.Clamp(PlayerPrefs.GetInt(PrefTier, 0), 0, 2);
            Cleanliness01 = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefClean, 0.96f));
            Condition01 = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefCond, 0.98f));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            BuildSaccoCareerUi();
        }

        private void Update()
        {
            if (WasJPressed()) TogglePanel();
            if (IsOpen && WasEscPressed()) TogglePanel(false);

            var veh = KenyaRealWorldDriveController.ActiveVehicleStatic;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // Track realistic mileage wear & rain/murram dirt on coach!
            if (veh != null)
            {
                if (!hasWearPos) { lastWearPos = veh.transform.position; hasWearPos = true; }
                float moved = Vector3.Distance(veh.transform.position, lastWearPos);
                if (moved > 1f && moved < 60f)
                {
                    bool raining = KenyaWeatherSystem.Instance != null && KenyaWeatherSystem.Instance.IsRaining;
                    float dirtRate = raining ? 0.00018f : 0.000045f;
                    Cleanliness01 = Mathf.Clamp01(Cleanliness01 - moved * dirtRate);
                    Condition01 = Mathf.Clamp01(Condition01 - moved * 0.000028f);
                }
                lastWearPos = veh.transform.position;
            }

            // Passive Sacco Fleet Dividends from hired AI drivers every 45 seconds!
            if (HiredDrivers > 0)
            {
                passiveIncomeTimer -= dt;
                if (passiveIncomeTimer <= 0f)
                {
                    passiveIncomeTimer = 45f;
                    int div = HiredDrivers * 420;
                    NairobiHubEconomyManager.Instance?.AwardBonus(div,
                        $"{SaccoName} FLEET DIVIDEND ({HiredDrivers} AI DRIVERS): +KSh {div:N0}!");
                    CareerXp += HiredDrivers * 15;
                    SaveCareer();
                }
            }

            if (IsOpen) RefreshUiText();
        }

        public void RecordCompletedRoute(int basePayout)
        {
            int xpGain = 125 + Mathf.RoundToInt(basePayout * 0.04f);
            CareerXp += xpGain;
            SaveCareer();
        }

        public void TogglePanel(bool? forceState = null)
        {
            if (overlayRoot == null) return;
            bool next = forceState ?? !overlayRoot.activeSelf;
            if (next)
            {
                // Close Metro Map cleanly if open
                if (NairobiHubController.Instance != null && NairobiHubController.Instance.IsFullMapOpen)
                    NairobiHubController.Instance.ToggleFullMap(false);
                RefreshUiText();
            }
            overlayRoot.SetActive(next);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            KenyaStreetAudio.Instance?.PlayUiClick();
        }

        private void CycleSaccoName()
        {
            SaccoNameIndex = (SaccoNameIndex + 1) % SaccoPresets.Length;
            SaveCareer();
            RefreshUiText();
            KenyaStreetAudio.Instance?.PlayUiClick();
            KenyaRealWorldDriveController.ShowGlobalToast($"SACCO BRAND UPDATED: {SaccoName}");
        }

        private void SelectContractTier(NairobiContractTier tier)
        {
            ActiveContractTier = tier;
            SaveCareer();
            RefreshUiText();
            KenyaStreetAudio.Instance?.PlayUiClick();
            string msg = tier switch
            {
                NairobiContractTier.ExpresswayVipShuttle => "CONTRACT TIER: EXPRESSWAY VIP AIRPORT SHUTTLE (1.45x FARE!)",
                NairobiContractTier.NightSafariCharter   => "CONTRACT TIER: NIGHT / SAFARI CHARTER (1.65x FARE!)",
                _                                        => "CONTRACT TIER: CITY COMMUTER RUN (1.0x FARE)"
            };
            KenyaRealWorldDriveController.ShowGlobalToast(msg);
        }

        private void HireAiDriver()
        {
            var econ = NairobiHubEconomyManager.Instance;
            if (econ == null) return;
            if (HiredDrivers >= 5)
            {
                KenyaRealWorldDriveController.ShowGlobalToast("MAXIMUM 5 AI SACCO DRIVERS HIRED — FULL FLEET ACTIVE!");
                return;
            }
            const int hireCost = 6500;
            if (econ.WalletKsh < hireCost)
            {
                KenyaRealWorldDriveController.ShowGlobalToast($"NEED KSh {hireCost:N0} TO HIRE AI DRIVER (CURRENT: KSh {econ.WalletKsh:N0})!");
                return;
            }
            econ.SpendFunds(hireCost, $"HIRED AI SACCO DRIVER #{HiredDrivers + 1} (-KSh {hireCost:N0}) • EARNS +KSh 420 EVERY 45s!");
            HiredDrivers++;
            CareerXp += 180;
            SaveCareer();
            RefreshUiText();
        }

        private void ServiceAndWashCoach()
        {
            var econ = NairobiHubEconomyManager.Instance;
            if (econ == null) return;
            const int cost = 600;
            if (econ.WalletKsh < cost)
            {
                KenyaRealWorldDriveController.ShowGlobalToast($"NEED KSh {cost} FOR FULL SERVICE & COACH WASH!");
                return;
            }
            econ.SpendFunds(cost, "COACH WASHED & SERVICED TO 100% (-KSh 600) • +10% VIP CLEAN COACH BONUS ACTIVE!");
            Cleanliness01 = 1f;
            Condition01 = 1f;
            SaveCareer();
            RefreshUiText();
        }

        private void SaveCareer()
        {
            PlayerPrefs.SetInt(PrefSaccoIdx, SaccoNameIndex);
            PlayerPrefs.SetInt(PrefXp, CareerXp);
            PlayerPrefs.SetInt(PrefDrivers, HiredDrivers);
            PlayerPrefs.SetInt(PrefTier, (int)ActiveContractTier);
            PlayerPrefs.SetFloat(PrefClean, Cleanliness01);
            PlayerPrefs.SetFloat(PrefCond, Condition01);
            PlayerPrefs.Save();
        }

        private void RefreshUiText()
        {
            var econ = NairobiHubEconomyManager.Instance;
            int wallet = econ != null ? econ.WalletKsh : 0;
            int trips = econ != null ? econ.CompletedTrips : 0;

            if (headerInfoTxt != null)
                headerInfoTxt.text = $"{SaccoName}  •  RANK: <color=#FFD447>{DriverRank}</color> ({CareerXp:N0} XP)";
            if (statsTxt != null)
                statsTxt.text = $"WALLET: <color=#4CFF96><b>KSh {wallet:N0}</b></color>   |   COMPLETED TRIPS: <b>{trips}</b>   |   ACTIVE PAYOUT MULT: <color=#4CE8FF><b>{ContractPayoutMultiplier:0.00}x</b></color>";
            if (tierStatusTxt != null)
            {
                string tName = ActiveContractTier switch
                {
                    NairobiContractTier.ExpresswayVipShuttle => "EXPRESSWAY VIP SHUTTLE (1.45x)",
                    NairobiContractTier.NightSafariCharter   => "NIGHT / SAFARI CHARTER (1.65x)",
                    _                                        => "CITY COMMUTER RUN (1.00x)"
                };
                tierStatusTxt.text = $"ACTIVE CONTRACT TIER: <color=#FFD447><b>{tName}</b></color>";
            }
            if (fleetStatusTxt != null)
                fleetStatusTxt.text = $"HIRED AI DRIVERS: <b>{HiredDrivers} / 5</b>   •   PASSIVE FLEET INCOME: <color=#4CFF96><b>+KSh {HiredDrivers * 420:N0} / 45s</b></color>";
            if (maintStatusTxt != null)
                maintStatusTxt.text = $"COACH WASH: <b>{Cleanliness01 * 100f:0}%</b> {(Cleanliness01 >= 0.80f ? "<color=#4CFF96>(+10% VIP TIP!)</color>" : "<color=#FF8844>(WASH RECOMMENDED)</color>")}   |   TIRES & SERVICE: <b>{Condition01 * 100f:0}%</b>";
        }

        private void BuildSaccoCareerUi()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));

            var cGo = new GameObject("NairobiSaccoCareerCanvas");
            cGo.transform.SetParent(transform, false);
            uiCanvas = cGo.AddComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            uiCanvas.sortingOrder = 32;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            overlayRoot = MakePanel(cGo.transform, "SaccoCareerOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.08f, 0.94f));
            var ort = overlayRoot.GetComponent<RectTransform>();
            ort.offsetMin = Vector2.zero; ort.offsetMax = Vector2.zero;

            var card = MakePanel(overlayRoot.transform, "SaccoCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 680f), new Color(0.06f, 0.10f, 0.16f, 0.98f));

            MakeText(card.transform, "Title", "KENYA BUS SACCO CAREER & FLEET EMPIRE HQ  •  [J]", 23f, FontStyles.Bold, new Color(0.32f, 0.90f, 1f), new Vector2(0f, 298f), new Vector2(900f, 36f));
            headerInfoTxt = MakeText(card.transform, "HdrInfo", SaccoName, 17f, FontStyles.Bold, Color.white, new Vector2(0f, 255f), new Vector2(900f, 28f));
            statsTxt = MakeText(card.transform, "Stats", "", 15.5f, FontStyles.Normal, new Color(0.86f, 0.92f, 0.98f), new Vector2(0f, 222f), new Vector2(900f, 26f));

            MakeBtn(card.transform, "SWITCH SACCO BRAND NAME", new Vector2(0f, 176f), new Vector2(360f, 40f), new Color(0.16f, 0.34f, 0.56f, 0.96f), CycleSaccoName);

            // Section 1: Contract Tier Selector
            tierStatusTxt = MakeText(card.transform, "TierHdr", "", 15f, FontStyles.Bold, Color.white, new Vector2(0f, 114f), new Vector2(900f, 26f));
            MakeBtn(card.transform, "CITY COMMUTER (1.0x)", new Vector2(-290f, 66f), new Vector2(270f, 46f), new Color(0.14f, 0.28f, 0.42f, 0.96f), () => SelectContractTier(NairobiContractTier.CityCommuter));
            MakeBtn(card.transform, "EXPRESSWAY VIP (1.45x)", new Vector2(0f, 66f), new Vector2(270f, 46f), new Color(0.08f, 0.48f, 0.62f, 0.96f), () => SelectContractTier(NairobiContractTier.ExpresswayVipShuttle));
            MakeBtn(card.transform, "NIGHT / SAFARI (1.65x)", new Vector2(+290f, 66f), new Vector2(270f, 46f), new Color(0.64f, 0.36f, 0.08f, 0.96f), () => SelectContractTier(NairobiContractTier.NightSafariCharter));

            // Section 2: Hire AI Sacco Drivers (ETS2 Fleet Expansion!)
            fleetStatusTxt = MakeText(card.transform, "FleetHdr", "", 15f, FontStyles.Bold, Color.white, new Vector2(0f, -12f), new Vector2(900f, 26f));
            MakeBtn(card.transform, "HIRE AI SACCO DRIVER (KSh 6,500)  •  +KSh 420 / 45s", new Vector2(0f, -62f), new Vector2(560f, 48f), new Color(0.08f, 0.52f, 0.28f, 0.96f), HireAiDriver);

            // Section 3: Coach Wash & Service Bay
            maintStatusTxt = MakeText(card.transform, "MaintHdr", "", 15f, FontStyles.Bold, Color.white, new Vector2(0f, -138f), new Vector2(900f, 26f));
            MakeBtn(card.transform, "COACH WASH & FULL SERVICE BAY (KSh 600)  •  +10% VIP TIP", new Vector2(0f, -188f), new Vector2(560f, 48f), new Color(0.18f, 0.42f, 0.68f, 0.96f), ServiceAndWashCoach);

            // Close Button
            MakeBtn(card.transform, "CLOSE SACCO HQ & RETURN TO DRIVING [J]", new Vector2(0f, -278f), new Vector2(460f, 48f), new Color(0.76f, 0.18f, 0.16f, 0.96f), () => TogglePanel(false));

            overlayRoot.SetActive(false);
        }

        private GameObject MakePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sz, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sz;
            var img = go.AddComponent<Image>();
            img.sprite = solidSprite; img.color = col;
            return go;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, string txt, float sz, FontStyles st, Color col, Vector2 pos, Vector2 dims)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = dims;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = txt; tmp.fontSize = sz; tmp.fontStyle = st; tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center; tmp.raycastTarget = false;
            return tmp;
        }

        private void MakeBtn(Transform parent, string label, Vector2 pos, Vector2 sz, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = MakePanel(parent, "Btn_" + label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, sz, bg);
            go.AddComponent<Button>().onClick.AddListener(onClick);
            MakeText(go.transform, "Lbl", label, 13.5f, FontStyles.Bold, Color.white, Vector2.zero, sz);
        }

        private static bool WasJPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.jKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.J);
#endif
        }

        private static bool WasEscPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }
    }
}
