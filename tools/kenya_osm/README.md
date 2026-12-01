# Kenya Real-World OSM Data Pipeline

Builds the authoritative real-Kenya road network, settlements, geography, and POI database for `KenyaStreetSim` (`Assets/StreamingAssets/KenyaRealWorld/kenya_world.bin`).

## Attribution

Map data **© OpenStreetMap contributors**, available under the [Open Database License (ODbL 1.0)](https://www.openstreetmap.org/copyright).

## Workflow

```bash
# 1. Fetch cached Geofabrik Kenya shapefiles + Overpass road & city-street layers
python tools/kenya_osm/fetch.py

# 2. Bake ETS2-style 1:20 (with city lenses) binary world + A* verification report
python tools/kenya_osm/bake.py

# 3. Render SVG sanity previews (full Kenya, Nairobi CBD, Mombasa Island)
python tools/kenya_osm/verify_render.py
```

## Outputs

- `KenyaStreetSim/Assets/StreamingAssets/KenyaRealWorld/kenya_world.bin` — compact binary database read by `KenyaWorldData.cs`
- `KenyaStreetSim/Assets/StreamingAssets/KenyaRealWorld/kenya_world_summary.json` — road km per class, terminals, hotels, weighbridges, and national A* connectivity report
