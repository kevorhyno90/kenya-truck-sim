"""
ETS2-style variable-scale convex-potential projection for Kenya.

Identical math is mirrored in Assets/KenyaStreetSim/Scripts/RealWorld/KenyaProjection.cs
so roads, buildings, traffic, landmarks and the interactive map share ONE exact transform.

Math:
    1. WGS84 (lat, lon) -> real metres p = (x_m, z_m) centred at Nairobi CBD (LAT0, LON0).
    2. Convex potential Phi(p) = 0.5*s0*||p||^2 + sum_i k_i * r_i^2 * (sqrt(1 + ||p - c_i||^2 / r_i^2) - 1)
    3. World coordinate W(p) = grad Phi(p) - grad Phi(0):
         W_raw(p) = s0 * p + sum_i k_i * (p - c_i) / sqrt(1 + ||p - c_i||^2 / r_i^2)
    Because the Hessian of Phi is strictly SPD everywhere (s0 > 0, k_i > 0), W is a global
    orientation-preserving diffeomorphism: roads and cities can NEVER fold or overlap.
"""
import math

LAT0 = -1.2864
LON0 = 36.8222
EARTH_R = 6371008.8
DEG_TO_RAD = math.pi / 180.0
METRES_PER_DEG_LAT = EARTH_R * DEG_TO_RAD
METRES_PER_DEG_LON = METRES_PER_DEG_LAT * math.cos(LAT0 * DEG_TO_RAD)


def latlon_to_real_m(lat: float, lon: float):
    return (
        (lon - LON0) * METRES_PER_DEG_LON,
        (lat - LAT0) * METRES_PER_DEG_LAT,
    )


def real_m_to_latlon(xm: float, zm: float):
    return (
        LAT0 + zm / METRES_PER_DEG_LAT,
        LON0 + xm / METRES_PER_DEG_LON,
    )


def haversine_km(lat1: float, lon1: float, lat2: float, lon2: float) -> float:
    dlat = (lat2 - lat1) * DEG_TO_RAD
    dlon = (lon2 - lon1) * DEG_TO_RAD
    a = (
        math.sin(dlat * 0.5) ** 2
        + math.cos(lat1 * DEG_TO_RAD) * math.cos(lat2 * DEG_TO_RAD) * math.sin(dlon * 0.5) ** 2
    )
    return 2.0 * (EARTH_R / 1000.0) * math.asin(min(1.0, math.sqrt(a)))


class KenyaProjection:
    def __init__(self, country_scale: float, lenses):
        """
        lenses: list of (cx_m, cz_m, k, r0_m) in real metres.
        """
        self.country_scale = float(country_scale)
        self.lenses = [(float(cx), float(cz), float(k), float(r0)) for (cx, cz, k, r0) in lenses]
        ox, oz = self._raw(0.0, 0.0)
        self.origin_wx = ox
        self.origin_wz = oz

    def _raw(self, xm: float, zm: float):
        wx = self.country_scale * xm
        wz = self.country_scale * zm
        for cx, cz, k, r0 in self.lenses:
            dx = xm - cx
            dz = zm - cz
            inv_r2 = 1.0 / (r0 * r0)
            f = math.sqrt(1.0 + (dx * dx + dz * dz) * inv_r2)
            s = k / f
            wx += s * dx
            wz += s * dz
        return wx, wz

    def real_m_to_world(self, xm: float, zm: float):
        wx, wz = self._raw(xm, zm)
        return wx - self.origin_wx, wz - self.origin_wz

    def latlon_to_world(self, lat: float, lon: float):
        xm, zm = latlon_to_real_m(lat, lon)
        return self.real_m_to_world(xm, zm)

    def local_scale(self, lat: float, lon: float) -> float:
        """Approximate isotropic linear scale (world metres per real metre) at (lat, lon)."""
        xm, zm = latlon_to_real_m(lat, lon)
        s = self.country_scale
        for cx, cz, k, r0 in self.lenses:
            dx = xm - cx
            dz = zm - cz
            f = math.sqrt(1.0 + (dx * dx + dz * dz) / (r0 * r0))
            s += k / f
        return s

    def world_to_latlon(self, wx: float, wz: float):
        """Invert W(p) using Newton's method on the SPD Hessian (converges in ~5 iterations)."""
        tx = wx + self.origin_wx
        tz = wz + self.origin_wz
        # Initial guess
        xm = wx / max(self.country_scale, 1e-4)
        zm = wz / max(self.country_scale, 1e-4)
        for _ in range(10):
            rx, rz = self._raw(xm, zm)
            ex = rx - tx
            ez = rz - tz
            if ex * ex + ez * ez < 1e-6:
                break
            # Exact 2x2 Hessian of Phi
            h00 = self.country_scale
            h01 = 0.0
            h11 = self.country_scale
            for cx, cz, k, r0 in self.lenses:
                dx = xm - cx
                dz = zm - cz
                inv_r2 = 1.0 / (r0 * r0)
                q = 1.0 + (dx * dx + dz * dz) * inv_r2
                f = math.sqrt(q)
                s = k / f
                c = s * inv_r2 / q
                h00 += s - c * dx * dx
                h01 += -c * dx * dz
                h11 += s - c * dz * dz
            det = h00 * h11 - h01 * h01
            if det <= 1e-12:
                break
            xm -= (h11 * ex - h01 * ez) / det
            zm -= (-h01 * ex + h00 * ez) / det
        return real_m_to_latlon(xm, zm)
