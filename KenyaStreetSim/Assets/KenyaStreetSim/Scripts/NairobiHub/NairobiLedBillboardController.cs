using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Animates Nairobi's iconic giant digital LED video billboard screens ("Big Screen TVs")
    /// at Globe Cinema, Kenyatta Ave/Kimathi, Moi Ave/Archives, Westlands, Nyayo Stadium,
    /// Museum Hill, Thika Rd Roysambu & Ngong Rd Prestige — rotating vibrant Kenyan commercial
    /// slides day and night with luminous LED bloom!
    /// </summary>
    public sealed class NairobiLedBillboardController : MonoBehaviour
    {
        [System.Serializable]
        public sealed class LedScreenEntry
        {
            public Renderer screenRenderer;
            public TextMeshPro headlineTmp;
            public TextMeshPro subTmp;
            public int slideOffset;
        }

        public List<LedScreenEntry> screens = new List<LedScreenEntry>(12);

        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private float slideTimer;
        private int currentSlideIdx;

        private readonly (string brand, string sub, Color bg, Color glow)[] slides =
        {
            ("SAFARICOM 5G",    "TUKO MBELE PAMOJA  •  NAIROBI ULTRA-FAST",     new Color(0.05f, 0.56f, 0.18f), new Color(0.18f, 1.00f, 0.36f)),
            ("M-PESA GLOBAL",   "SEND & PAY INSTANTLY ACROSS KENYA",            new Color(0.04f, 0.44f, 0.14f), new Color(0.24f, 0.96f, 0.32f)),
            ("KENYA AIRWAYS",   "THE PRIDE OF AFRICA  •  DIRECT FROM JKIA",     new Color(0.68f, 0.06f, 0.08f), new Color(1.00f, 0.24f, 0.20f)),
            ("KCB BANK KENYA",  "FOR PEOPLE. FOR BETTER.  •  KENCOM CBD",       new Color(0.06f, 0.48f, 0.26f), new Color(0.20f, 0.92f, 0.52f)),
            ("NAIVAS KENYA",    "SAVES YOU MONEY EVERY DAY  •  FRESH MARKET",   new Color(0.86f, 0.34f, 0.04f), new Color(1.00f, 0.56f, 0.14f)),
            ("MOJA EXPRESSWAY", "JKIA TO WESTLANDS IN 20 MINS  •  ETC READY",   new Color(0.06f, 0.30f, 0.72f), new Color(0.24f, 0.64f, 1.00f)),
            ("EQUITY BANK",     "AFRICA'S PREMIER BANK  •  UPPER HILL HQ",      new Color(0.56f, 0.12f, 0.08f), new Color(0.95f, 0.32f, 0.22f)),
            ("TUSKER KENYA",    "100% KENYAN PRIDE  •  CHEERS NAIROBI!",        new Color(0.76f, 0.52f, 0.04f), new Color(1.00f, 0.80f, 0.20f))
        };

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            ApplyAllSlides();
        }

        private void Update()
        {
            if (screens == null || screens.Count == 0) return;
            slideTimer += Time.deltaTime;
            if (slideTimer >= 7.5f)
            {
                slideTimer = 0f;
                currentSlideIdx = (currentSlideIdx + 1) % slides.Length;
                ApplyAllSlides();
            }
        }

        private void ApplyAllSlides()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int i = 0; i < screens.Count; i++)
            {
                var sc = screens[i];
                if (sc == null) continue;
                var sl = slides[(currentSlideIdx + sc.slideOffset) % slides.Length];
                if (sc.screenRenderer != null)
                {
                    sc.screenRenderer.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, sl.bg);
                    mpb.SetColor(EmissionColorId, sl.glow * 1.45f);
                    sc.screenRenderer.SetPropertyBlock(mpb);
                }
                if (sc.headlineTmp != null) sc.headlineTmp.text = sl.brand;
                if (sc.subTmp != null) sc.subTmp.text = sl.sub;
            }
        }
    }
}
