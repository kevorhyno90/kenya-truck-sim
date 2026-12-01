"""
Fast pure-Python ESRI Shapefile (.shp + .dbf) streaming reader (stdlib only).

Supports Point (1), PolyLine (3), Polygon (5), Null (0).
Can filter by DBF field values BEFORE unpacking SHP geometry, so scanning
large layers like gis_osm_roads_free_1 (272 MB) takes only a few seconds.
"""
import struct


def _read_dbf_header(f):
    hdr = f.read(32)
    num_records, header_len, record_len = struct.unpack_from("<IHH", hdr, 4)
    fields = []
    offset = 1  # byte 0 is deletion flag
    while f.tell() < header_len - 1:
        desc = f.read(32)
        if not desc or desc[0] == 0x0D:
            break
        name = desc[:11].split(b"\x00", 1)[0].decode("ascii", "replace")
        ftype = chr(desc[11])
        flen = desc[16]
        fdec = desc[17]
        fields.append((name, ftype, offset, flen, fdec))
        offset += flen
    f.seek(header_len)
    return num_records, record_len, fields


def _parse_field(raw: bytes, ftype: str, fdec: int):
    s = raw.decode("utf-8", "replace").strip()
    if not s:
        return "" if ftype == "C" else 0
    if ftype in ("N", "F"):
        try:
            return float(s) if (fdec > 0 or "." in s) else int(s)
        except ValueError:
            return 0
    return s


def iter_shapefile(base_path: str, wanted_fields=None, dbf_filter=None):
    """
    Yields (attrs_dict, shape_type, geom) for each matching record.

    geom format:
      - Point (1): (lon, lat)
      - PolyLine (3) / Polygon (5): list of parts, each part is list of (lon, lat)
      - Null (0): None

    dbf_filter: optional callable(attrs_dict) -> bool; if False, SHP bytes are skipped fast.
    """
    shp_path = base_path + ".shp"
    dbf_path = base_path + ".dbf"
    with open(shp_path, "rb") as fshp, open(dbf_path, "rb") as fdbf:
        fshp.seek(100)  # skip 100-byte SHP file header
        num_records, record_len, fields = _read_dbf_header(fdbf)
        if wanted_fields is not None:
            wanted_set = set(wanted_fields)
            active_fields = [fl for fl in fields if fl[0] in wanted_set]
        else:
            active_fields = fields

        for _ in range(num_records):
            rec_bytes = fdbf.read(record_len)
            if len(rec_bytes) < record_len:
                break
            rh = fshp.read(8)
            if len(rh) < 8:
                break
            _rec_num, content_words = struct.unpack(">II", rh)
            content_bytes = content_words * 2

            if rec_bytes[0] == 0x2A:  # deleted DBF record
                fshp.seek(content_bytes, 1)
                continue

            attrs = {}
            for name, ftype, off, flen, fdec in active_fields:
                attrs[name] = _parse_field(rec_bytes[off:off + flen], ftype, fdec)

            if dbf_filter is not None and not dbf_filter(attrs):
                fshp.seek(content_bytes, 1)
                continue

            body = fshp.read(content_bytes)
            if len(body) < 4:
                continue
            stype = struct.unpack_from("<i", body, 0)[0]
            if stype == 0:
                continue
            elif stype == 1:  # Point
                x, y = struct.unpack_from("<dd", body, 4)
                yield attrs, stype, (x, y)
            elif stype in (3, 5):  # PolyLine / Polygon
                num_parts, num_pts = struct.unpack_from("<ii", body, 36)
                parts = struct.unpack_from(f"<{num_parts}i", body, 44)
                pts_off = 44 + 4 * num_parts
                coords = struct.unpack_from(f"<{num_pts * 2}d", body, pts_off)
                rings = []
                for pi in range(num_parts):
                    start = parts[pi]
                    end = parts[pi + 1] if pi + 1 < num_parts else num_pts
                    rings.append([(coords[2 * i], coords[2 * i + 1]) for i in range(start, end)])
                yield attrs, stype, rings
            else:
                # MultiPoint / Z variants not used in Geofabrik free shapefiles
                continue
