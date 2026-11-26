using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Long-Distance Kenyan Coach Routes Catalog across all 46 Kenyan Towns & 15 Highways.
    /// Supports realistic Kenyan departure schedules (e.g., Mombasa-bound buses depart at 16:30 / 4:30 PM
    /// so night falls along the highway and dawn breaks approaching Mombasa in the morning!).
    /// </summary>
    public static class KenyaRouteCatalog
    {
        public enum RouteKind
        {
            BusPassenger,
            FrrParcelCargo,
            GrandKenyaTour
        }

        public struct RouteDef
        {
            public int id;
            public string shortName;
            public string fullTitle;
            public string highwaySummary;
            public RouteKind kind;
            public int[] stopHubIndices;
            public int[] highwayIndices;
            public int bonusKes;
            public float departureHour24; // Real Kenyan coach departure clock (e.g. 16.5f = 4:30 PM for Mombasa runs!)
            public bool isMombasaBound;
        }

        public static readonly RouteDef[] Routes =
        {
            new RouteDef
            {
                id = 0,
                shortName = "NAIROBI – MOMBASA (4:30 PM NIGHT EXPRESS)",
                fullTitle = "A109 Nairobi Expressway → Tsavo → Mombasa Coast",
                highwaySummary = "Nairobi Bus Station → Mlolongo → Emali → Makindu → Mtito Andei [Hotel] → Voi → Mariakani → Mombasa",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 41, 42, 43, 36, 44, 37, 45, 38 },
                highwayIndices = new[] { 0, 14 },
                bonusKes = 9500,
                departureHour24 = 16.5f, // 4:30 PM evening departure -> night drive -> morning Mombasa arrival!
                isMombasaBound = true
            },
            new RouteDef
            {
                id = 1,
                shortName = "MIGORI – NAROK – NAIROBI – MOMBASA (4:30 PM)",
                fullTitle = "Epic Cross-Kenya Coach Expedition (Evening → Morning)",
                highwaySummary = "Migori → Kisii → Bomet → Narok [Hotel Meal Stop] → Nairobi → Emali → Mtito Andei → Voi → Mombasa",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 13, 9, 4, 3, 0, 42, 36, 37, 45, 38 },
                highwayIndices = new[] { 1, 7, 0, 14 },
                bonusKes = 16500,
                departureHour24 = 16.5f, // Classic Kenyan Migori-Mombasa 4:30 PM departure!
                isMombasaBound = true
            },
            new RouteDef
            {
                id = 2,
                shortName = "NAIROBI – NAROK – KISII – MIGORI",
                fullTitle = "B3/A1 South Rift & Gusii Express (Narok Hotel Stop)",
                highwaySummary = "Nairobi Bus Station → Mai Mahiu → Narok [Hotel Meal Stop] → Bomet → Sotik → Kisii → Rongo → Migori",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 2, 3, 4, 6, 9, 11, 13 },
                highwayIndices = new[] { 0, 7, 1 },
                bonusKes = 8200,
                departureHour24 = 8.0f, // 8:00 AM crisp Kenyan morning run
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 3,
                shortName = "NAIROBI – NAKURU – ELDORET – MALABA",
                fullTitle = "A104 Great Rift Superhighway & Uganda Border",
                highwaySummary = "Nairobi → Naivasha → Nakuru [Hotel] → Salgaa → Eldoret → Webuye → Bungoma → Malaba",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 31, 32, 33, 35, 26, 29, 30 },
                highwayIndices = new[] { 0, 12, 13, 6 },
                bonusKes = 9200,
                departureHour24 = 7.5f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 4,
                shortName = "NAIROBI – NAKURU – KERICHO – KISUMU",
                fullTitle = "A104/B1 Tea Highlands & Lakeside City Express",
                highwaySummary = "Nairobi → Naivasha → Nakuru → Total → Kericho → Ahero → Kisumu City Bus Park",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 0, 31, 32, 33, 34, 22, 23 },
                highwayIndices = new[] { 0, 12, 10, 11, 4 },
                bonusKes = 8600,
                departureHour24 = 8.5f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 5,
                shortName = "KISUMU – KAKAMEGA – WEBUYE – KITALE",
                fullTitle = "A1 Lake Victoria to Western Rainforest & North-West",
                highwaySummary = "Kisumu Bus Park → Vihiga → Kakamega → Webuye → Kiminini → Kitale Bus Station",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 23, 24, 25, 26, 27, 28 },
                highwayIndices = new[] { 5 },
                bonusKes = 7400,
                departureHour24 = 9.0f,
                isMombasaBound = false
            },
            new RouteDef
            {
                id = 6,
                shortName = "KISUMU – NAIROBI – MOMBASA (4:30 PM NIGHT)",
                fullTitle = "Lake to Indian Ocean Overnight Executive Coach",
                highwaySummary = "Kisumu → Kericho → Nakuru → Nairobi → Emali → Mtito Andei [Hotel] → Voi → Mombasa",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 23, 34, 32, 0, 42, 36, 37, 38 },
                highwayIndices = new[] { 4, 11, 10, 12, 0, 14 },
                bonusKes = 15800,
                departureHour24 = 16.5f, // 4:30 PM departure to Mombasa!
                isMombasaBound = true
            },
            new RouteDef
            {
                id = 7,
                shortName = "MOMBASA – KILIFI – MALINDI (COASTAL EXPRESS)",
                fullTitle = "B8 Indian Ocean Palm Boulevard",
                highwaySummary = "Mombasa Mwembe Tayari → Kilifi Creek → Malindi Beach Bus Station",
                kind = RouteKind.BusPassenger,
                stopHubIndices = new[] { 38, 39, 40 },
                highwayIndices = new[] { 14 },
                bonusKes = 5800,
                departureHour24 = 9.5f,
                isMombasaBound = false
            }
        };

        public static RouteDef GetRoute(int index)
        {
            int idx = Mathf.Clamp(index, 0, Routes.Length - 1);
            return Routes[idx];
        }

        public static bool IsHighwayOnRoute(int routeIndex, int highwayIndex)
        {
            var r = GetRoute(routeIndex);
            for (int i = 0; i < r.highwayIndices.Length; i++)
            {
                if (r.highwayIndices[i] == highwayIndex) return true;
            }
            return false;
        }

        public static bool IsHubOnRoute(int routeIndex, int hubIndex)
        {
            var r = GetRoute(routeIndex);
            for (int i = 0; i < r.stopHubIndices.Length; i++)
            {
                if (r.stopHubIndices[i] == hubIndex) return true;
            }
            return false;
        }

        public static List<Vector3> BuildOrderedRoutePoints(int routeIndex, float stepMeters = 14f)
        {
            var r = GetRoute(routeIndex);
            var pts = new List<Vector3>(1024);
            for (int i = 0; i < r.highwayIndices.Length; i++)
            {
                int h = r.highwayIndices[i];
                if (h < 0 || h >= KenyaNetworkData.Highways.Length) continue;
                var seg = KenyaNetworkData.SampleHighway(KenyaNetworkData.Highways[h], stepMeters);
                for (int k = 0; k < seg.Count; k++)
                {
                    pts.Add(seg[k]);
                }
            }
            return pts;
        }
    }
}
