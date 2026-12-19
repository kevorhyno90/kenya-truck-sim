#pragma warning disable IDE0130, IDE0090, IDE0017, IDE0031, IDE0029
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan wardrobe &amp; mixed-ethnicity skin generator for seated bus passengers AND station/street pedestrians.
    /// Produces crisp procedural woven fabric textures once (cached, ~64 KB total GPU RAM):
    ///   - 3 Kitenge / Ankara geometric wax-print patterns (emerald/gold, royal orange/indigo, crimson/ochre)
    ///   - 2 Mombasa Coastal Dera flowing floral batik prints (turquoise/gold, plum/coral)
    ///   - 2 Classic Indigo &amp; Slate Denim Jeans twill weaves
    ///   - 1 Khaki / Safari cotton twill weave
    /// Drivers, station managers, and bus washers keep their official uniforms untouched.
    /// </summary>
    public static class EnaKenyaHumanRealism
    {
        private static Texture2D[] cachedTops;
        private static Texture2D[] cachedBottoms;

        // Authentic diverse Kenyan passenger skin palette (~78% East African, ~22% Kenyan-Asian, Swahili coastal & international)
        public static readonly Color[] MixedPassengerSkins =
        {
            new(0.22f, 0.13f, 0.08f),
            new(0.26f, 0.15f, 0.09f),
            new(0.30f, 0.18f, 0.11f),
            new(0.19f, 0.11f, 0.07f),
            new(0.34f, 0.21f, 0.13f),
            new(0.28f, 0.16f, 0.10f),
            new(0.37f, 0.23f, 0.14f),
            new(0.24f, 0.14f, 0.09f),
            new(0.31f, 0.19f, 0.12f),
            new(0.60f, 0.43f, 0.30f), // Kenyan-Asian / Swahili warm brown
            new(0.68f, 0.51f, 0.37f), // Coastal / light-olive
            new(0.79f, 0.63f, 0.50f), // International traveler
        };

        // Authentic East African skin tones for all ENA Coach drivers
        public static readonly Color[] KenyaDriverSkins =
        {
            new(0.23f, 0.14f, 0.09f),
            new(0.29f, 0.17f, 0.11f),
            new(0.20f, 0.11f, 0.07f),
            new(0.35f, 0.21f, 0.13f),
            new(0.26f, 0.15f, 0.10f),
        };

        private static readonly Color[] PlainSmartShirts =
        {
            new(0.86f, 0.84f, 0.80f), // Crisp off-white cotton
            new(0.16f, 0.23f, 0.34f), // Deep navy smart blazer
            new(0.25f, 0.36f, 0.24f), // Highland olive jacket
            new(0.48f, 0.16f, 0.18f), // Deep maroon shirt
            new(0.22f, 0.24f, 0.27f), // Charcoal smart coat
        };

        private static void EnsureTextures()
        {
            if (cachedTops != null && cachedBottoms != null) return;
            cachedTops = new[]
            {
                BuildKitengeTexture(new Color(0.06f, 0.44f, 0.28f), new Color(0.94f, 0.72f, 0.12f), new Color(0.08f, 0.14f, 0.30f), 0), // Emerald/Gold/Navy Kitenge
                BuildKitengeTexture(new Color(0.86f, 0.32f, 0.08f), new Color(0.14f, 0.20f, 0.48f), new Color(0.98f, 0.80f, 0.20f), 1), // Sunset Orange/Indigo Kitenge
                BuildKitengeTexture(new Color(0.62f, 0.12f, 0.20f), new Color(0.92f, 0.64f, 0.14f), new Color(0.08f, 0.34f, 0.38f), 2), // Crimson/Ochre/Teal Kitenge
                BuildDeraTexture(new Color(0.08f, 0.56f, 0.62f), new Color(0.96f, 0.84f, 0.28f), new Color(0.96f, 0.96f, 0.92f)),       // Mombasa Turquoise Dera
                BuildDeraTexture(new Color(0.44f, 0.14f, 0.40f), new Color(0.96f, 0.54f, 0.34f), new Color(0.98f, 0.92f, 0.78f)),       // Coastal Plum/Coral Dera
            };
            cachedBottoms = new[]
            {
                BuildTwillTexture(new Color(0.17f, 0.27f, 0.44f), new Color(0.12f, 0.20f, 0.35f), isDenim: true),  // Classic Indigo Jeans
                BuildTwillTexture(new Color(0.24f, 0.28f, 0.33f), new Color(0.18f, 0.21f, 0.26f), isDenim: true),  // Slate Washed Jeans
                BuildTwillTexture(new Color(0.56f, 0.46f, 0.32f), new Color(0.48f, 0.38f, 0.25f), isDenim: false), // Classic Khaki Chinos
                BuildTwillTexture(new Color(0.18f, 0.18f, 0.20f), new Color(0.13f, 0.13f, 0.15f), isDenim: false), // Smart Charcoal Trousers
            };
        }

        /// <summary>Applies realistic mixed-ethnicity skin &amp; authentic Kenyan clothing (kitenge, dera, denim jeans, khaki).</summary>
        public static void ApplyKenyanStyle(GameObject humanRoot, int seed, bool isDriver = false, bool keepUniform = false)
        {
            if (humanRoot == null) return;
            EnsureTextures();

            Color[] skinPool = isDriver ? KenyaDriverSkins : MixedPassengerSkins;
            Color skin = skinPool[Mathf.Abs(seed) % skinPool.Length];
            int styleRoll = Mathf.Abs(seed * 7 + 3) % 10;
            bool wearKitengeOrDera = !keepUniform && styleRoll < 6; // 60% authentic Kitenge / Mombasa Dera, 40% smart shirts/jackets
            Texture2D topTex = wearKitengeOrDera ? cachedTops[Mathf.Abs(seed * 3) % cachedTops.Length] : null;
            Color plainTop = PlainSmartShirts[Mathf.Abs(seed * 5) % PlainSmartShirts.Length];
            Texture2D bottomTex = cachedBottoms[Mathf.Abs(seed * 11 + 1) % cachedBottoms.Length];

            foreach (var r in humanRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.materials;
                string rn = r.name.ToLowerInvariant();
                bool isLegMesh = rn.Contains("leg") || rn.Contains("pant") || rn.Contains("trouser") || rn.Contains("lower") || rn.Contains("skirt");
                bool isShoe = rn.Contains("shoe") || rn.Contains("foot") || rn.Contains("boot");
                bool changed = false;

                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    if (mn.Contains("skin") || mn.Contains("face") || mn.Contains("head"))
                    {
                        SetColor(m, skin, smooth: 0.14f);
                        changed = true;
                    }
                    else if (mn.Contains("hair") || mn.Contains("eyebrow"))
                    {
                        SetColor(m, new Color(0.06f, 0.05f, 0.045f), smooth: 0.12f);
                        changed = true;
                    }
                    else if (isShoe || mn.Contains("shoe") || mn.Contains("boot"))
                    {
                        SetColor(m, (seed % 3 == 0) ? new Color(0.26f, 0.15f, 0.09f) : new Color(0.08f, 0.08f, 0.09f), smooth: 0.28f);
                        changed = true;
                    }
                    else if (!keepUniform && (mn.Contains("purple") || mn.Contains("red") || mn.Contains("orange") || mn.Contains("yellow")
                        || mn.Contains("pink") || mn.Contains("lightblue") || mn.Contains("green") || mn.Contains("blue")
                        || mn.Contains("shirt") || mn.Contains("sweater") || mn.Contains("jacket") || mn.Contains("cloth") || mn.Contains("dress") || mn.Contains("pant")))
                    {
                        bool treatBottom = isLegMesh || mn.Contains("pant") || mn.Contains("trouser") || mn.Contains("jean");
                        if (treatBottom)
                        {
                            ApplyFabricTex(m, bottomTex, Color.white, 3.0f, smooth: 0.08f);
                        }
                        else if (topTex != null)
                        {
                            ApplyFabricTex(m, topTex, Color.white, 2.5f, smooth: 0.10f);
                        }
                        else
                        {
                            SetColor(m, plainTop, smooth: 0.10f);
                        }
                        changed = true;
                    }
                }
                if (changed) r.materials = mats;
            }
        }

        private static void SetColor(Material m, Color col, float smooth)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 1f - smooth);
        }

        private static void ApplyFabricTex(Material m, Texture2D tex, Color tint, float tile, float smooth)
        {
            SetColor(m, tint, smooth);
            if (tex == null) return;
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(tile, tile)); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", new Vector2(tile, tile)); }
            m.mainTexture = tex;
        }

        private static Texture2D BuildKitengeTexture(Color baseC, Color accentA, Color accentB, int variant)
        {
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "TEX_Kitenge_" + variant };
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float u = (x % 32) / 32f * 2f - 1f;
                    float v = (y % 32) / 32f * 2f - 1f;
                    float d = Mathf.Abs(u) + Mathf.Abs(v);
                    float weave = ((x + y) & 1) == 0 ? 1.04f : 0.96f;
                    Color c = baseC;
                    if (variant == 0)
                    {
                        if (d > 0.72f && d < 0.96f) c = accentA;
                        else if (d < 0.34f) c = accentB;
                        else if (Mathf.Abs(d - 0.52f) < 0.08f) c = Color.Lerp(accentA, Color.white, 0.25f);
                    }
                    else if (variant == 1)
                    {
                        float wave = Mathf.Sin((x / (float)sz) * Mathf.PI * 8f) * 0.22f + v * 0.5f;
                        if (Mathf.Abs(wave) < 0.14f) c = accentB;
                        else if (Mathf.Abs(wave - 0.32f) < 0.10f || Mathf.Abs(wave + 0.32f) < 0.10f) c = accentA;
                    }
                    else
                    {
                        float r = Mathf.Sqrt(u * u + v * v);
                        float ang = Mathf.Atan2(v, u);
                        float petals = Mathf.Sin(ang * 6f) * 0.16f + 0.58f;
                        if (r < 0.20f) c = accentA;
                        else if (r < petals && r > petals - 0.22f) c = accentB;
                        else if (d > 1.38f) c = accentA;
                    }
                    c *= weave;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildDeraTexture(Color baseC, Color floralA, Color floralB)
        {
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "TEX_Dera" };
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.14f + 3.1f, y * 0.14f + 7.2f);
                    float fx = ((x + 8) % 24) / 24f * 2f - 1f;
                    float fy = ((y + 4) % 24) / 24f * 2f - 1f;
                    float fr = Mathf.Sqrt(fx * fx + fy * fy);
                    Color c = Color.Lerp(baseC * 0.90f, baseC * 1.12f, n);
                    if (fr < 0.42f && fr > 0.18f) c = Color.Lerp(c, floralA, 0.85f);
                    else if (fr <= 0.18f) c = floralB;
                    else if (Mathf.Abs((x % 32) - 16) <= 1 && y % 6 < 3) c = floralB * 0.92f;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildTwillTexture(Color cA, Color cB, bool isDenim)
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = isDenim ? "TEX_Denim" : "TEX_Khaki" };
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float twill = (((x + y) % 4) < 2) ? 1f : 0f;
                    float grain = Mathf.PerlinNoise(x * 0.35f, y * 0.35f) * 0.18f;
                    Color c = Color.Lerp(cB, cA, twill * 0.65f + grain);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
