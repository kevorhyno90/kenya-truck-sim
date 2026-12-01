using System;
using UnityEngine;

namespace KenyaStreetSim.RealWorld
{
    /// <summary>
    /// ETS2-style variable-scale convex-potential projection for the Republic of Kenya.
    /// Exact C# mirror of tools/kenya_osm/projection.py so map, roads, terrain, cities,
    /// landmarks, and traffic share one diffeomorphic (non-folding) coordinate transform.
    /// </summary>
    public sealed class KenyaProjection
    {
        public struct Lens
        {
            public float cxM;
            public float czM;
            public float k;
            public float r0M;
        }

        private const double EarthR = 6371008.8;
        private const double DegToRad = Math.PI / 180.0;

        public readonly double Lat0;
        public readonly double Lon0;
        public readonly double MetresPerDegLat;
        public readonly double MetresPerDegLon;
        public readonly float CountryScale;
        public readonly Lens[] Lenses;
        private readonly double originWx;
        private readonly double originWz;

        public KenyaProjection(double lat0, double lon0, float countryScale, Lens[] lenses)
        {
            Lat0 = lat0;
            Lon0 = lon0;
            CountryScale = countryScale;
            Lenses = lenses ?? Array.Empty<Lens>();
            MetresPerDegLat = EarthR * DegToRad;
            MetresPerDegLon = MetresPerDegLat * Math.Cos(lat0 * DegToRad);
            EvalRaw(0.0, 0.0, out originWx, out originWz);
        }

        private void EvalRaw(double xm, double zm, out double wx, out double wz)
        {
            wx = CountryScale * xm;
            wz = CountryScale * zm;
            for (int i = 0; i < Lenses.Length; i++)
            {
                Lens l = Lenses[i];
                double dx = xm - l.cxM;
                double dz = zm - l.czM;
                double invR2 = 1.0 / ((double)l.r0M * l.r0M);
                double f = Math.Sqrt(1.0 + (dx * dx + dz * dz) * invR2);
                double s = l.k / f;
                wx += s * dx;
                wz += s * dz;
            }
        }

        public Vector2 LatLonToWorld(double lat, double lon)
        {
            double xm = (lon - Lon0) * MetresPerDegLon;
            double zm = (lat - Lat0) * MetresPerDegLat;
            EvalRaw(xm, zm, out double wx, out double wz);
            return new Vector2((float)(wx - originWx), (float)(wz - originWz));
        }

        public void WorldToLatLon(Vector2 worldXZ, out double lat, out double lon)
        {
            double tx = worldXZ.x + originWx;
            double tz = worldXZ.y + originWz;
            double invS0 = 1.0 / Math.Max(CountryScale, 1e-4f);
            double xm = worldXZ.x * invS0;
            double zm = worldXZ.y * invS0;

            for (int iter = 0; iter < 10; iter++)
            {
                EvalRaw(xm, zm, out double rx, out double rz);
                double ex = rx - tx;
                double ez = rz - tz;
                if (ex * ex + ez * ez < 1e-6) break;

                double h00 = CountryScale;
                double h01 = 0.0;
                double h11 = CountryScale;
                for (int i = 0; i < Lenses.Length; i++)
                {
                    Lens l = Lenses[i];
                    double dx = xm - l.cxM;
                    double dz = zm - l.czM;
                    double invR2 = 1.0 / ((double)l.r0M * l.r0M);
                    double q = 1.0 + (dx * dx + dz * dz) * invR2;
                    double f = Math.Sqrt(q);
                    double s = l.k / f;
                    double c = s * invR2 / q;
                    h00 += s - c * dx * dx;
                    h01 += -c * dx * dz;
                    h11 += s - c * dz * dz;
                }
                double det = h00 * h11 - h01 * h01;
                if (det <= 1e-12) break;
                xm -= (h11 * ex - h01 * ez) / det;
                zm -= (-h01 * ex + h00 * ez) / det;
            }

            lat = Lat0 + zm / MetresPerDegLat;
            lon = Lon0 + xm / MetresPerDegLon;
        }

        public float LocalScaleAtWorld(Vector2 worldXZ)
        {
            WorldToLatLon(worldXZ, out double lat, out double lon);
            double xm = (lon - Lon0) * MetresPerDegLon;
            double zm = (lat - Lat0) * MetresPerDegLat;
            double s = CountryScale;
            for (int i = 0; i < Lenses.Length; i++)
            {
                Lens l = Lenses[i];
                double dx = xm - l.cxM;
                double dz = zm - l.czM;
                double f = Math.Sqrt(1.0 + (dx * dx + dz * dz) / ((double)l.r0M * l.r0M));
                s += l.k / f;
            }
            return (float)s;
        }
    }
}
