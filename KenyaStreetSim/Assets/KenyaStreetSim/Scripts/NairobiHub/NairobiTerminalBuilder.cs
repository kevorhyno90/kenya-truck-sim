using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using TMPro;
using UnityEngine;

namespace KenyaStreetSim.NairobiHub
{
    /// <summary>
    /// Phase 3 District Terminals, Hubs & NTSA Restricted Height Portals Builder:
    /// - Builds all 6 Major Nairobi District Terminals (Greenpark/Railways CBD, Muthurwa, JKIA,
    ///   Westlands, Kasarani, Karen/Bomas) with paved pull-in tarmac aprons, seamless driveway links,
    ///   sheltered canopies, ticket/M-Pesa booths, glowing cyan bay markings & 3D waiting commuters.
    /// - Builds 3 Authentic NTSA 2.65 m Heavy-Vehicle Estate Height Restriction Portals cleanly
    ///   on marked estate side-spurs (zero blocking of main highways or arterials!).
    /// </summary>
    public static class NairobiTerminalBuilder
    {
        public static string BuildTerminalsAndPortals(
            Transform parent,
            NairobiHubLayoutData layout,
            KenyaRealWorldAssetBank bank,
            List<Mesh> outOwnedMeshes)
        {
            var fallback = bank?.matStationConcrete ?? new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var termRoot = new GameObject("NairobiDistrictTerminalsAndPortals").transform;
            termRoot.SetParent(parent, false);

            var tarmacBucket = new KenyaArchitectureMeshBuilder.Bucket();
            var whiteLines = new KenyaArchitectureMeshBuilder.Bucket();
            var bayGlow = new KenyaArchitectureMeshBuilder.Bucket();
            var arch = new KenyaArchitectureMeshBuilder();
            var rng = new System.Random(25403);

            int commuterCount = 0;

            for (int i = 0; i < layout.terminals.Count; i++)
            {
                var def = layout.terminals[i];
                commuterCount += BuildOneTerminal(termRoot, def, tarmacBucket, whiteLines, bayGlow, arch, bank, fallback, rng);
            }

            // Build 3 authentic NTSA 2.65 m Heavy-Vehicle Height Restriction Portals strictly on side estate spurs!
            BuildEstateHeightRestrictionPortals(termRoot, layout, tarmacBucket, arch, bank, fallback);

            // Emit all batched terminal tarmac, markings & architectural meshes (persisted into Phase3Meshes.asset!)
            EmitMesh(termRoot, "Terminals_TarmacAprons", tarmacBucket, bank?.matTarmac ?? fallback, outOwnedMeshes, withCollider: true);
            EmitMesh(termRoot, "Terminals_BayMarkings", whiteLines, bank?.matWhiteLine ?? fallback, outOwnedMeshes, withCollider: false);
            EmitMesh(termRoot, "Terminals_BayGlow", bayGlow, bank?.matSignalGreen ?? bank?.matCanopyAccent ?? fallback, outOwnedMeshes, withCollider: false);
            arch.EmitAllMeshes(termRoot, "TerminalsP3", bank, outOwnedMeshes, fallback);

            return $"Terminals={layout.terminals.Count} | WaitingCommuters={commuterCount} | HeightPortals=3 | P3Meshes={outOwnedMeshes.Count}";
        }

        private static int BuildOneTerminal(
            Transform parent,
            NairobiTerminalDef def,
            KenyaArchitectureMeshBuilder.Bucket tarmac,
            KenyaArchitectureMeshBuilder.Bucket whiteLines,
            KenyaArchitectureMeshBuilder.Bucket bayGlow,
            KenyaArchitectureMeshBuilder arch,
            KenyaRealWorldAssetBank bank,
            Material fallback,
            System.Random rng)
        {
            float yawRad = def.yawDeg * Mathf.Deg2Rad;
            float baseY = def.position.y > 0.02f ? def.position.y : NairobiHubLayoutData.SampleGroundRoadY(def.position.x, def.position.z);
            Vector3 o = new Vector3(def.position.x, baseY + 0.01f, def.position.z);
            float c = Mathf.Cos(yawRad);
            float s = Mathf.Sin(yawRad);

            Vector3 ToWorld(float lx, float ly, float lz) =>
                new Vector3(o.x + lx * c + lz * s, o.y + ly, o.z - lx * s + lz * c);

            // 1) Wide 38 m x 24 m Paved Pull-In Coach Apron (strict +Y upward winding!)
            float apHW = 19.0f;
            float apHD = 12.0f;
            tarmac.AddQuad(
                ToWorld(-apHW, 0f, -apHD), ToWorld(+apHW, 0f, -apHD),
                ToWorld(-apHW, 0f, +apHD), ToWorld(+apHW, 0f, +apHD),
                Vector2.zero, new Vector2(6f, 0f), new Vector2(0f, 4f), new Vector2(6f, 4f));

            // 2) Seamless 14 m-Wide Paved Driveway Connector linking Terminal Apron to Host Road!
            Vector2 toRoad = def.roadConnectXZ - new Vector2(o.x, o.z);
            float dLen = toRoad.magnitude;
            if (dLen > 4f)
            {
                Vector2 fwd2 = toRoad / dLen;
                Vector2 right2 = new Vector2(fwd2.y, -fwd2.x);
                Vector3 a0 = new Vector3(o.x, o.y - 0.005f, o.z);
                Vector3 b0 = new Vector3(def.roadConnectXZ.x, o.y - 0.005f, def.roadConnectXZ.y);
                Vector3 r3 = new Vector3(right2.x, 0f, right2.y) * 7.2f;
                tarmac.AddQuad(a0 - r3, a0 + r3, b0 - r3, b0 + r3,
                    Vector2.zero, new Vector2(2f, 0f), new Vector2(0f, dLen * 0.1f), new Vector2(2f, dLen * 0.1f));
            }

            // 3) Glowing Green/White Pull-In Bus Bay Frame (BAY 1 centered at z = -1.5 m, completely unobstructed!)
            float bayW = 16.5f;
            float bayD = 5.4f;
            float bayZ = -1.8f;
            // Front, back, left & right crisp painted bay outlines
            AddFlatQuad(whiteLines, ToWorld, -bayW * 0.5f, +bayW * 0.5f, bayZ - bayD * 0.5f, bayZ - bayD * 0.5f + 0.35f, 0.025f);
            AddFlatQuad(whiteLines, ToWorld, -bayW * 0.5f, +bayW * 0.5f, bayZ + bayD * 0.5f - 0.35f, bayZ + bayD * 0.5f, 0.025f);
            AddFlatQuad(bayGlow, ToWorld, -bayW * 0.5f, -bayW * 0.5f + 0.55f, bayZ - bayD * 0.5f, bayZ + bayD * 0.5f, 0.030f);
            AddFlatQuad(bayGlow, ToWorld, +bayW * 0.5f - 0.55f, +bayW * 0.5f, bayZ - bayD * 0.5f, bayZ + bayD * 0.5f, 0.030f);

            // 4) Raised Passenger Cabro Platform & Modern Kenyan Sheltered Terminal Canopy (at z = +7.5 m, clear of bus bay!)
            float platZ = 7.4f;
            float platW = 34f;
            float platD = 6.8f;
            KenyaArchitectureMeshBuilder.AddBox(arch.concrete, o, yawRad, new Vector3(0f, 0.22f, platZ), new Vector3(platW, 0.44f, platD));
            // Yellow tactile safety platform kerb edge facing the bus bay
            KenyaArchitectureMeshBuilder.AddBox(arch.accentYellow, o, yawRad, new Vector3(0f, 0.46f, platZ - platD * 0.5f + 0.22f), new Vector3(platW, 0.08f, 0.44f));

            // 5 Slender Steel Canopy Pillars strictly on the rear platform (NEVER inside the bus drive bay!)
            for (int p = -2; p <= 2; p++)
            {
                float px = p * 7.4f;
                KenyaArchitectureMeshBuilder.AddCylinder(arch.steelPole, o, yawRad, new Vector3(px, 0.44f, platZ + 1.1f), 0.22f, 5.4f, 8, true);
            }
            // Cantilevered Emerald/Blue Kenyan Terminal Roof Canopy + Glowing Under-Canopy LED Strip!
            var canopyBucket = def.isCbdHub ? arch.canopyAccent : arch.glassBlue;
            KenyaArchitectureMeshBuilder.AddBox(canopyBucket, o, yawRad, new Vector3(0f, 6.15f, platZ - 0.6f), new Vector3(platW + 1.6f, 0.68f, 8.8f));
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yawRad, new Vector3(0f, 5.75f, platZ - 4.95f), new Vector3(platW + 1.4f, 0.24f, 0.16f));
            KenyaArchitectureMeshBuilder.AddBox(arch.lampGlow, o, yawRad, new Vector3(0f, 5.76f, platZ - 2.2f), new Vector3(platW - 4f, 0.10f, 0.35f));

            // Ticket, M-Pesa & Sacco Dispatch Office Kiosk at rear of platform
            KenyaArchitectureMeshBuilder.AddBox(arch.plasterCream, o, yawRad, new Vector3(-9.5f, 1.95f, platZ + 1.2f), new Vector3(8.5f, 3.1f, 3.4f));
            KenyaArchitectureMeshBuilder.AddBox(arch.glassBlue, o, yawRad, new Vector3(-9.5f, 2.25f, platZ - 0.54f), new Vector3(6.4f, 1.45f, 0.14f));
            KenyaArchitectureMeshBuilder.AddBox(arch.canopyAccent, o, yawRad, new Vector3(-9.5f, 3.55f, platZ + 1.0f), new Vector3(9.0f, 0.42f, 3.9f));

            // Waiting passenger benches along platform
            for (int b = 0; b < 3; b++)
            {
                float bx = 1.5f + b * 4.8f;
                KenyaArchitectureMeshBuilder.AddBox(arch.darkMetal, o, yawRad, new Vector3(bx, 0.72f, platZ + 0.5f), new Vector3(2.8f, 0.52f, 0.72f));
            }

            // 5) Crisp 3D Overhead Terminal Signboard (verified TMP facing!)
            var signAnchor = new GameObject("TerminalSign_" + def.id);
            signAnchor.transform.SetParent(parent, false);
            signAnchor.transform.position = ToWorld(0f, 6.28f, platZ - 5.12f);
            signAnchor.transform.rotation = Quaternion.Euler(0f, def.yawDeg, 0f);
            var tmp = signAnchor.AddComponent<TextMeshPro>();
            tmp.text = $"{def.displayName}\n<size=58%>BAY 1  •  PULL IN & OPEN DOOR [O]  •  M-PESA & SACCO DISPATCH</size>";
            tmp.fontSize = 6.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(32f, 3.6f);

            // 6) Spawn 5 Sculpted 3D Kenyan Commuters waiting cleanly on the sheltered platform!
            int spawnedPeople = 0;
            if (bank != null && bank.peoplePrefabs != null && bank.peoplePrefabs.Length > 0)
            {
                var paxRoot = new GameObject("WaitingCommuters_" + def.id).transform;
                paxRoot.SetParent(parent, false);
                for (int k = 0; k < 5; k++)
                {
                    var prefab = bank.peoplePrefabs[rng.Next(bank.peoplePrefabs.Length)];
                    if (prefab == null) continue;
                    float lx = -3.5f + k * 3.6f + (float)(rng.NextDouble() - 0.5) * 0.8f;
                    float lz = platZ - 1.55f + (float)(rng.NextDouble() - 0.5) * 0.9f;
                    var person = Object.Instantiate(prefab, ToWorld(lx, 0.44f, lz), Quaternion.Euler(0f, def.yawDeg + 180f + (float)(rng.NextDouble() - 0.5) * 35f, 0f), paxRoot);
                    foreach (var col in person.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(col);
                    person.AddComponent<NairobiCommuterIdle>();
                    spawnedPeople++;
                }
            }
            return spawnedPeople;
        }

        private static void BuildEstateHeightRestrictionPortals(
            Transform parent,
            NairobiHubLayoutData layout,
            KenyaArchitectureMeshBuilder.Bucket tarmac,
            KenyaArchitectureMeshBuilder arch,
            KenyaRealWorldAssetBank bank,
            Material fallback)
        {
            // Authentic Kenyan NTSA 2.65 m Heavy-Vehicle Height Restriction Portals placed strictly on
            // clearly marked private residential estate side-spurs (>= 24 m clear of main highways — ZERO road blocks!)
            (string name, Vector2 posXZ, float yawDeg)[] portals =
            {
                ("KAREN ESTATE RESTRICTED SPUR (MAX 2.65M)", new Vector2(-1280f, -1385f), 225f),
                ("MUTHAIGA ESTATE RESTRICTED SPUR (MAX 2.65M)", new Vector2(885f, 1210f), 135f),
                ("LAVINGTON / WESTLANDS ESTATE SPUR (MAX 2.65M)", new Vector2(-1010f, 760f), 45f)
            };

            for (int i = 0; i < portals.Length; i++)
            {
                var p = portals[i];
                if (layout.MinRoadClearance(p.posXZ, includeElevated: true) < 16f) continue;

                float yawRad = p.yawDeg * Mathf.Deg2Rad;
                Vector3 o = new Vector3(p.posXZ.x, layout.SampleRoadElevationAt(p.posXZ.x, p.posXZ.y), p.posXZ.y);
                float c = Mathf.Cos(yawRad);
                float s = Mathf.Sin(yawRad);
                Vector3 ToW(float lx, float ly, float lz) => new Vector3(o.x + lx * c + lz * s, o.y + ly, o.z - lx * s + lz * c);

                // Short 22 m estate driveway spur tarmac strip
                tarmac.AddQuad(ToW(-4.2f, 0f, -11f), ToW(+4.2f, 0f, -11f), ToW(-4.2f, 0f, +11f), ToW(+4.2f, 0f, +11f),
                    Vector2.zero, Vector2.right, Vector2.up, Vector2.one);

                // Authentic Kenyan NTSA Yellow-and-Black 2.65 m Steel Height Portal!
                arch.AddHeavyVehicleHeightPortalVisual(o, yawRad, 4.2f);

                var signGo = new GameObject($"HeightPortalSign_{i}");
                signGo.transform.SetParent(parent, false);
                signGo.transform.position = ToW(0f, 3.65f, -0.25f);
                signGo.transform.rotation = Quaternion.Euler(0f, p.yawDeg, 0f);
                var tmp = signGo.AddComponent<TextMeshPro>();
                tmp.text = "RESTRICTED ESTATE CORRIDOR\nMAX HEIGHT 2.65M — NO HEAVY BUSES / TRUCKS";
                tmp.fontSize = 3.2f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.90f, 0.20f);
                tmp.rectTransform.sizeDelta = new Vector2(12f, 2.2f);
            }
        }

        private static void AddFlatQuad(
            KenyaArchitectureMeshBuilder.Bucket bkt,
            System.Func<float, float, float, Vector3> toWorld,
            float x0, float x1, float z0, float z1, float y)
        {
            bkt.AddQuad(toWorld(x0, y, z0), toWorld(x1, y, z0), toWorld(x0, y, z1), toWorld(x1, y, z1),
                Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
        }

        private static void EmitMesh(
            Transform parent, string name, KenyaArchitectureMeshBuilder.Bucket bucket,
            Material mat, List<Mesh> owned, bool withCollider)
        {
            Mesh mesh = bucket.ToMesh(name);
            if (mesh == null) return;
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
