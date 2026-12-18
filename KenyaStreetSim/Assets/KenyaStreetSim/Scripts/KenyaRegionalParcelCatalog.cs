using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Authentic regional Kenyan ENA Coach parcel &amp; courier catalog mapped to all 47 town hubs
    /// (e.g. Kisii: matoke bananas, sugarcane, gunia sacks &amp; briefcases; Kisumu: clay nyungu pots,
    /// charcoal jikos, reed brooms, woven sisal baskets &amp; fish cooler crates; Naivasha: cut flowers;
    /// Kericho: tea baskets &amp; milk cans; Mombasa: palm vikapu, coconuts &amp; leso bales; etc.).
    /// Builds crisp, lightweight, zero-collider procedural 3D props using shared URP Lit materials.
    /// </summary>
    public static class KenyaRegionalParcelCatalog
    {
        public enum CargoKind
        {
            BananaBunch,
            SugarcaneBundle,
            GuniaSack,
            Briefcase,
            ClayPot,
            CharcoalJiko,
            ReedBrooms,
            WovenBasket,
            FishCrate,
            Jerrycan,
            MilkCan,
            FabricBale,
            FlowerBox,
            FruitCrate,
            CourierCarton,
            Suitcase,
        }

        public readonly struct CargoItemDef
        {
            public readonly CargoKind kind;
            public readonly string displayName;
            public readonly int feeKes;
            public readonly int weightKg;

            public CargoItemDef(CargoKind kind, string displayName, int feeKes, int weightKg)
            {
                this.kind = kind;
                this.displayName = displayName;
                this.feeKes = feeKes;
                this.weightKg = weightKg;
            }
        }

        public sealed class ParcelManifest
        {
            public int originHub;
            public string originName;
            public int destinationHub = -1;
            public string destinationName;
            public readonly List<(CargoItemDef item, int count)> lines = new(6);
            public int totalItems;
            public int totalFeeKes;
            public string shortSummary;
            public bool loadedOnBus;
            public bool delivered;
            public bool paidToParcelAccount;
        }

        private static readonly CargoItemDef[] KisiiItems =
        {
            new(CargoKind.BananaBunch,     "Matoke Banana Bunch", 260, 28),
            new(CargoKind.SugarcaneBundle, "Sugarcane Bundle",    210, 24),
            new(CargoKind.GuniaSack,       "Avocado Gunia Sack",  460, 50),
            new(CargoKind.Briefcase,       "Travel Briefcase",    360, 12),
        };

        private static readonly CargoItemDef[] KisumuItems =
        {
            new(CargoKind.ClayPot,         "Clay Water Pot (Nyungu)", 320, 14),
            new(CargoKind.CharcoalJiko,    "Charcoal Jiko",           360, 16),
            new(CargoKind.ReedBrooms,      "Reed Brooms Bundle",      180,  8),
            new(CargoKind.WovenBasket,     "Woven Sisal Basket",      260, 10),
            new(CargoKind.FishCrate,       "Tilapia Cooler Crate",    540, 32),
        };

        private static readonly CargoItemDef[] AheroItems =
        {
            new(CargoKind.GuniaSack,       "Ahero Rice Gunia Sack", 490, 50),
            new(CargoKind.ClayPot,         "Clay Water Pot",        300, 14),
            new(CargoKind.WovenBasket,     "Woven Reed Basket",     250, 10),
            new(CargoKind.ReedBrooms,      "Reed Brooms Bundle",    180,  8),
        };

        private static readonly CargoItemDef[] SugarBeltItems =
        {
            new(CargoKind.SugarcaneBundle, "Sugarcane Bundle",        220, 26),
            new(CargoKind.GuniaSack,       "Maize Gunia Sack",        460, 50),
            new(CargoKind.Jerrycan,        "Yellow 20L Jerrycan",     280, 22),
            new(CargoKind.Briefcase,       "Cross-Border Briefcase",  390, 12),
        };

        private static readonly CargoItemDef[] CoastItems =
        {
            new(CargoKind.WovenBasket,     "Palm Basket (Kikapu)",    280, 10),
            new(CargoKind.GuniaSack,       "Coconut Gunia Sack",      440, 48),
            new(CargoKind.FabricBale,      "Leso & Spices Bale",      520, 35),
            new(CargoKind.CourierCarton,   "Export Courier Carton",   380, 18),
        };

        private static readonly CargoItemDef[] NairobiItems =
        {
            new(CargoKind.CourierCarton,   "Electronics Carton",      460, 16),
            new(CargoKind.Briefcase,       "Executive Briefcase",     420, 10),
            new(CargoKind.FabricBale,      "Wrapped Garment Bale",    490, 40),
            new(CargoKind.Suitcase,        "Courier Hard Suitcase",   350, 20),
        };

        private static readonly CargoItemDef[] ThikaItems =
        {
            new(CargoKind.FruitCrate,      "Thika Pineapple Crate",   360, 26),
            new(CargoKind.CourierCarton,   "Spare Parts Carton",      420, 20),
            new(CargoKind.FabricBale,      "Textile Bale",            460, 38),
            new(CargoKind.Briefcase,       "Courier Briefcase",       350, 11),
        };

        private static readonly CargoItemDef[] TeaDairyItems =
        {
            new(CargoKind.WovenBasket,     "Tea-Leaf Woven Basket",   290, 14),
            new(CargoKind.MilkCan,         "Aluminum Milk Can",       390, 25),
            new(CargoKind.GuniaSack,       "Green Tea Gunia Sack",    470, 45),
            new(CargoKind.CourierCarton,   "Highland Parcel Carton",  320, 15),
        };

        private static readonly CargoItemDef[] NaivashaItems =
        {
            new(CargoKind.FlowerBox,       "Cut-Flower Export Box",   540, 18),
            new(CargoKind.GuniaSack,       "Potato Gunia Sack",       410, 50),
            new(CargoKind.MilkCan,         "Aluminum Milk Can",       360, 24),
            new(CargoKind.Suitcase,        "Travel Suitcase",         340, 20),
        };

        private static readonly CargoItemDef[] RiftAgriItems =
        {
            new(CargoKind.GuniaSack,       "Potato & Maize Sack",     420, 50),
            new(CargoKind.MilkCan,         "Aluminum Milk Can",       370, 25),
            new(CargoKind.Jerrycan,        "Yellow 20L Jerrycan",     270, 22),
            new(CargoKind.Suitcase,        "Travel Suitcase",         340, 20),
        };

        private static readonly CargoItemDef[] NarokItems =
        {
            new(CargoKind.GuniaSack,       "Wheat & Maize Sack",      440, 50),
            new(CargoKind.FabricBale,      "Maasai Shuka Bale",       490, 32),
            new(CargoKind.Jerrycan,        "Yellow 20L Jerrycan",     270, 22),
            new(CargoKind.Briefcase,       "Safari Briefcase",        360, 12),
        };

        private static readonly CargoItemDef[] MakueniTsavoItems =
        {
            new(CargoKind.FruitCrate,      "Mango & Orange Crate",    350, 25),
            new(CargoKind.GuniaSack,       "Charcoal / Maize Sack",   410, 46),
            new(CargoKind.Jerrycan,        "Yellow 20L Jerrycan",     260, 22),
            new(CargoKind.CourierCarton,   "Highway Courier Carton",  330, 16),
        };

        private static readonly CargoItemDef[] WesternItems =
        {
            new(CargoKind.GuniaSack,       "Maize Gunia Sack",        460, 50),
            new(CargoKind.SugarcaneBundle, "Western Sugarcane",       220, 24),
            new(CargoKind.WovenBasket,     "Woven Market Basket",     260, 10),
            new(CargoKind.CourierCarton,   "Border Trade Carton",     420, 18),
        };

        public static CargoItemDef[] GetHubCatalog(int hubIdx)
        {
            return hubIdx switch
            {
                0 or 41 => NairobiItems,
                1 => ThikaItems,
                3 => NarokItems,
                4 or 5 or 6 or 7 or 34 => TeaDairyItems,
                8 or 9 or 10 or 19 => KisiiItems,
                11 or 12 or 13 => SugarBeltItems,
                14 or 15 or 16 or 17 or 18 or 20 or 21 or 23 => KisumuItems,
                22 => AheroItems,
                24 or 25 or 26 or 29 or 30 or 46 => WesternItems,
                27 or 28 or 32 or 33 or 35 or 2 => RiftAgriItems,
                31 => NaivashaItems,
                36 or 37 or 42 or 43 or 44 => MakueniTsavoItems,
                38 or 39 or 40 or 45 => CoastItems,
                _ => NairobiItems,
            };
        }

        public static string GetHubSpecialtyTag(int hubIdx)
        {
            return hubIdx switch
            {
                8 or 9 or 10 or 19 => "Bananas, Sugarcane, Sacks & Briefcases",
                14 or 15 or 16 or 17 or 18 or 20 or 21 or 23 => "Clay Pots, Jikos, Brooms & Baskets",
                22 => "Ahero Rice Sacks, Pots & Brooms",
                11 or 12 or 13 => "Sugarcane, Maize Sacks & Jerrycans",
                38 or 39 or 40 or 45 => "Palm Vikapu, Coconuts & Leso Bales",
                4 or 5 or 6 or 7 or 34 => "Tea Baskets, Milk Cans & Sacks",
                31 => "Cut Flowers, Potatoes & Milk Cans",
                3 => "Wheat Sacks & Maasai Shuka Bales",
                1 => "Pineapples, Spare Parts & Bales",
                24 or 25 or 26 or 29 or 30 or 46 => "Maize Sacks, Sugarcane & Trade Cartons",
                36 or 37 or 42 or 43 or 44 => "Mango/Orange Crates, Sacks & Cartons",
                _ => "Courier Cartons, Briefcases & Bales",
            };
        }

        public static ParcelManifest GenerateManifest(int hubIdx, int seedOffset = 0)
        {
            var items = GetHubCatalog(hubIdx);
            string nm = (hubIdx >= 0 && hubIdx < KenyaNetworkData.Hubs.Length)
                ? KenyaNetworkData.Hubs[hubIdx].name.ToUpperInvariant()
                : "KENYA HUB";
            var m = new ParcelManifest { originHub = hubIdx, originName = nm };
            var parts = new List<string>(items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                int cnt = 1 + ((Mathf.Abs(hubIdx * 7 + i * 3 + seedOffset)) % 3);
                m.lines.Add((items[i], cnt));
                m.totalItems += cnt;
                m.totalFeeKes += cnt * items[i].feeKes;
                parts.Add($"{cnt}x {items[i].displayName}");
            }
            m.shortSummary = string.Join(", ", parts);
            return m;
        }

        private static readonly Dictionary<string, Material> MatCache = new(StringComparer.Ordinal);
        /// <summary>Optional Editor-time factory to persist materials as .mat assets so saved scenes never lose them.</summary>
        public static Func<string, Color, float, float, Material> EditorMaterialFactory;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearMatCache() => MatCache.Clear();

        private static Material GetMat(string key, Color col, float smooth = 0.18f, float metal = 0.0f)
        {
            if (MatCache.TryGetValue(key, out var existing) && existing != null) return existing;
            if (!Application.isPlaying && EditorMaterialFactory != null)
            {
                var persisted = EditorMaterialFactory(key, col, smooth, metal);
                if (persisted != null) { MatCache[key] = persisted; return persisted; }
            }
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = "KParcel_" + key };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            MatCache[key] = m;
            return m;
        }

        private static GameObject Part(PrimitiveType pt, string name, Transform parent, Vector3 lp, Vector3 sc, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(pt);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = sc;
            var r = go.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; }
            return go;
        }

        /// <summary>Spawns a recognizable lightweight 3D Kenyan parcel prop resting on local y = 0.</summary>
        public static GameObject BuildCargoProp(CargoKind kind, Transform parent, string name, float scale = 1f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            var t = root.transform;

            switch (kind)
            {
                case CargoKind.BananaBunch:
                {
                    var mGrn = GetMat("MatokeGrn", new Color(0.28f, 0.54f, 0.14f), 0.28f);
                    var mStalk = GetMat("BananaStalk", new Color(0.32f, 0.36f, 0.14f), 0.16f);
                    Part(PrimitiveType.Cylinder, "Stalk", t, new(0f, 0.24f, 0f), new(0.11f, 0.26f, 0.11f), mStalk, new(12f, 0f, 8f));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Part(PrimitiveType.Capsule, $"Hand_{i}", t,
                            new(Mathf.Cos(a) * 0.16f, 0.20f + (i % 2) * 0.08f, Mathf.Sin(a) * 0.16f),
                            new(0.16f, 0.16f, 0.16f), mGrn, new(36f * Mathf.Sin(a), 0f, -36f * Mathf.Cos(a)));
                    }
                    break;
                }
                case CargoKind.SugarcaneBundle:
                {
                    var mCane = GetMat("Sugarcane", new Color(0.56f, 0.64f, 0.26f), 0.30f);
                    var mTie = GetMat("Twine", new Color(0.44f, 0.30f, 0.16f), 0.12f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        float r = i == 0 ? 0f : 0.055f;
                        Part(PrimitiveType.Cylinder, $"Cane_{i}", t,
                            new(0f, 0.14f + Mathf.Sin(a) * r, Mathf.Cos(a) * r),
                            new(0.055f, 0.62f, 0.055f), mCane, new(0f, 0f, 90f));
                    }
                    Part(PrimitiveType.Cylinder, "TieL", t, new(-0.34f, 0.14f, 0f), new(0.17f, 0.03f, 0.17f), mTie, new(0f, 0f, 90f));
                    Part(PrimitiveType.Cylinder, "TieR", t, new( 0.34f, 0.14f, 0f), new(0.17f, 0.03f, 0.17f), mTie, new(0f, 0f, 90f));
                    break;
                }
                case CargoKind.GuniaSack:
                {
                    var mGunia = GetMat("Gunia", new Color(0.62f, 0.48f, 0.28f), 0.10f);
                    var mTie = GetMat("Twine", new Color(0.44f, 0.30f, 0.16f), 0.12f);
                    Part(PrimitiveType.Capsule, "Body", t, new(0f, 0.34f, 0f), new(0.46f, 0.32f, 0.38f), mGunia, new(0f, 12f, 4f));
                    Part(PrimitiveType.Cylinder, "Neck", t, new(0f, 0.62f, 0f), new(0.18f, 0.04f, 0.18f), mTie);
                    break;
                }
                case CargoKind.Briefcase:
                {
                    var mCase = GetMat("Briefcase", new Color(0.16f, 0.13f, 0.11f), 0.42f, 0.08f);
                    var mMetal = GetMat("Chrome", new Color(0.80f, 0.82f, 0.85f), 0.78f, 0.85f);
                    Part(PrimitiveType.Cube, "Body", t, new(0f, 0.20f, 0f), new(0.50f, 0.34f, 0.14f), mCase);
                    Part(PrimitiveType.Cube, "Handle", t, new(0f, 0.40f, 0f), new(0.16f, 0.05f, 0.04f), mCase);
                    Part(PrimitiveType.Cube, "ClaspL", t, new(-0.14f, 0.37f, 0.04f), new(0.05f, 0.04f, 0.04f), mMetal);
                    Part(PrimitiveType.Cube, "ClaspR", t, new( 0.14f, 0.37f, 0.04f), new(0.05f, 0.04f, 0.04f), mMetal);
                    break;
                }
                case CargoKind.ClayPot:
                {
                    var mClay = GetMat("NyunguClay", new Color(0.58f, 0.28f, 0.14f), 0.18f);
                    var mRim = GetMat("NyunguRim", new Color(0.46f, 0.22f, 0.11f), 0.20f);
                    Part(PrimitiveType.Sphere, "Belly", t, new(0f, 0.22f, 0f), new(0.42f, 0.38f, 0.42f), mClay);
                    Part(PrimitiveType.Cylinder, "Neck", t, new(0f, 0.42f, 0f), new(0.22f, 0.08f, 0.22f), mRim);
                    Part(PrimitiveType.Cylinder, "Lip", t, new(0f, 0.48f, 0f), new(0.27f, 0.025f, 0.27f), mClay);
                    break;
                }
                case CargoKind.CharcoalJiko:
                {
                    var mIron = GetMat("JikoIron", new Color(0.18f, 0.19f, 0.21f), 0.38f, 0.65f);
                    var mClay = GetMat("NyunguClay", new Color(0.58f, 0.28f, 0.14f), 0.18f);
                    Part(PrimitiveType.Cylinder, "Base", t, new(0f, 0.10f, 0f), new(0.28f, 0.10f, 0.28f), mIron);
                    Part(PrimitiveType.Cylinder, "TopBowl", t, new(0f, 0.26f, 0f), new(0.36f, 0.11f, 0.36f), mIron);
                    Part(PrimitiveType.Cylinder, "Liner", t, new(0f, 0.35f, 0f), new(0.30f, 0.03f, 0.30f), mClay);
                    Part(PrimitiveType.Cube, "HandleL", t, new(-0.21f, 0.27f, 0f), new(0.06f, 0.04f, 0.10f), mIron);
                    Part(PrimitiveType.Cube, "HandleR", t, new( 0.21f, 0.27f, 0f), new(0.06f, 0.04f, 0.10f), mIron);
                    break;
                }
                case CargoKind.ReedBrooms:
                {
                    var mStraw = GetMat("Straw", new Color(0.80f, 0.68f, 0.34f), 0.10f);
                    var mStick = GetMat("WoodStick", new Color(0.46f, 0.30f, 0.16f), 0.18f);
                    var mTie = GetMat("Twine", new Color(0.44f, 0.30f, 0.16f), 0.12f);
                    for (int i = -1; i <= 1; i++)
                    {
                        Part(PrimitiveType.Cylinder, $"Stick_{i}", t, new(i * 0.07f, 0.56f, 0f), new(0.035f, 0.54f, 0.035f), mStick, new(0f, 0f, i * 6f));
                        Part(PrimitiveType.Cylinder, $"Fan_{i}", t, new(i * 0.12f, 0.14f, 0f), new(0.18f, 0.15f, 0.10f), mStraw, new(0f, 0f, i * 6f));
                    }
                    Part(PrimitiveType.Cylinder, "Band", t, new(0f, 0.42f, 0f), new(0.18f, 0.03f, 0.10f), mTie);
                    break;
                }
                case CargoKind.WovenBasket:
                {
                    var mWov = GetMat("Sisal", new Color(0.76f, 0.60f, 0.32f), 0.12f);
                    var mBand = GetMat("SisalDark", new Color(0.48f, 0.24f, 0.12f), 0.12f);
                    Part(PrimitiveType.Cylinder, "Body", t, new(0f, 0.19f, 0f), new(0.42f, 0.19f, 0.42f), mWov);
                    Part(PrimitiveType.Cylinder, "Stripe", t, new(0f, 0.22f, 0f), new(0.435f, 0.04f, 0.435f), mBand);
                    Part(PrimitiveType.Cube, "Handle", t, new(0f, 0.42f, 0f), new(0.32f, 0.04f, 0.05f), mBand);
                    break;
                }
                case CargoKind.FishCrate:
                {
                    var mBlu = GetMat("CoolerBlu", new Color(0.10f, 0.44f, 0.78f), 0.48f);
                    var mWht = GetMat("LabelWht", new Color(0.95f, 0.96f, 0.96f), 0.40f);
                    Part(PrimitiveType.Cube, "Box", t, new(0f, 0.20f, 0f), new(0.58f, 0.36f, 0.38f), mBlu);
                    Part(PrimitiveType.Cube, "Lid", t, new(0f, 0.40f, 0f), new(0.61f, 0.06f, 0.41f), mWht);
                    break;
                }
                case CargoKind.Jerrycan:
                {
                    var mYel = GetMat("JerryYel", new Color(0.96f, 0.76f, 0.08f), 0.46f);
                    var mCap = GetMat("CapBlk", new Color(0.08f, 0.09f, 0.10f), 0.35f);
                    Part(PrimitiveType.Cube, "Body", t, new(0f, 0.22f, 0f), new(0.28f, 0.42f, 0.34f), mYel);
                    Part(PrimitiveType.Cylinder, "Cap", t, new(0f, 0.46f, 0.08f), new(0.07f, 0.04f, 0.07f), mCap);
                    Part(PrimitiveType.Cube, "Handle", t, new(0f, 0.45f, -0.06f), new(0.06f, 0.05f, 0.14f), mYel);
                    break;
                }
                case CargoKind.MilkCan:
                {
                    var mAlu = GetMat("MilkAlu", new Color(0.84f, 0.87f, 0.90f), 0.76f, 0.86f);
                    Part(PrimitiveType.Cylinder, "Body", t, new(0f, 0.24f, 0f), new(0.32f, 0.24f, 0.32f), mAlu);
                    Part(PrimitiveType.Cylinder, "Neck", t, new(0f, 0.50f, 0f), new(0.21f, 0.07f, 0.21f), mAlu);
                    Part(PrimitiveType.Cylinder, "Lid", t, new(0f, 0.58f, 0f), new(0.24f, 0.03f, 0.24f), mAlu);
                    break;
                }
                case CargoKind.FabricBale:
                {
                    var mBale = GetMat("BaleRed", new Color(0.68f, 0.14f, 0.16f), 0.12f);
                    var mStrap = GetMat("LabelWht", new Color(0.95f, 0.96f, 0.96f), 0.40f);
                    Part(PrimitiveType.Cube, "Bale", t, new(0f, 0.24f, 0f), new(0.64f, 0.46f, 0.48f), mBale);
                    Part(PrimitiveType.Cube, "Strap1", t, new(-0.18f, 0.24f, 0f), new(0.04f, 0.48f, 0.50f), mStrap);
                    Part(PrimitiveType.Cube, "Strap2", t, new( 0.18f, 0.24f, 0f), new(0.04f, 0.48f, 0.50f), mStrap);
                    break;
                }
                case CargoKind.FlowerBox:
                {
                    var mWht = GetMat("LabelWht", new Color(0.95f, 0.96f, 0.96f), 0.32f);
                    var mGrn = GetMat("FlowerGrn", new Color(0.14f, 0.56f, 0.24f), 0.24f);
                    Part(PrimitiveType.Cube, "Box", t, new(0f, 0.14f, 0f), new(0.92f, 0.26f, 0.36f), mWht);
                    Part(PrimitiveType.Cube, "Stripe", t, new(0f, 0.14f, 0f), new(0.93f, 0.08f, 0.37f), mGrn);
                    break;
                }
                case CargoKind.FruitCrate:
                {
                    var mWood = GetMat("CrateWood", new Color(0.64f, 0.44f, 0.22f), 0.16f);
                    var mFruit = GetMat("FruitOrg", new Color(0.95f, 0.62f, 0.08f), 0.32f);
                    Part(PrimitiveType.Cube, "Crate", t, new(0f, 0.16f, 0f), new(0.54f, 0.30f, 0.38f), mWood);
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Sphere, $"Fr_{i}", t, new(-0.14f + (i % 2) * 0.28f, 0.32f, -0.07f + (i / 2) * 0.14f), new(0.16f, 0.14f, 0.16f), mFruit);
                    break;
                }
                case CargoKind.Suitcase:
                {
                    var mSuit = GetMat("SuitNavy", new Color(0.12f, 0.22f, 0.42f), 0.38f);
                    var mCap = GetMat("CapBlk", new Color(0.08f, 0.09f, 0.10f), 0.35f);
                    Part(PrimitiveType.Cube, "Body", t, new(0f, 0.28f, 0f), new(0.42f, 0.54f, 0.24f), mSuit);
                    Part(PrimitiveType.Cube, "Handle", t, new(0f, 0.60f, 0f), new(0.16f, 0.08f, 0.04f), mCap);
                    break;
                }
                default: // CourierCarton
                {
                    var mBox = GetMat("KraftBox", new Color(0.74f, 0.54f, 0.30f), 0.14f);
                    var mTape = GetMat("TapeYel", new Color(0.94f, 0.84f, 0.42f), 0.32f);
                    var mLbl = GetMat("LabelWht", new Color(0.95f, 0.96f, 0.96f), 0.30f);
                    Part(PrimitiveType.Cube, "Box", t, new(0f, 0.20f, 0f), new(0.54f, 0.40f, 0.44f), mBox);
                    Part(PrimitiveType.Cube, "Tape", t, new(0f, 0.405f, 0f), new(0.55f, 0.016f, 0.10f), mTape);
                    Part(PrimitiveType.Cube, "Label", t, new(0.275f, 0.24f, 0f), new(0.012f, 0.14f, 0.18f), mLbl);
                    break;
                }
            }
            return root;
        }
    }
}
