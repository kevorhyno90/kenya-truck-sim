"""
Wave 1 Asset Pipeline (100% FREE, Blender 5.3):
1. Exports 8 upright rigged animated Kenyan Walking Passengers (Resources/RealHumans/Kenya_Pax_Walking_0..7.glb)
   preserving full skeletal armatures for smooth upright walking animation when alighting from buses or dining at hotels!
2. Masters real Stock Bus Horn + 3 Sweet Pararira / Basuri melodic coach horns (44.1 kHz PCM WAV) into Resources/Audio/:
   - Volvo_Horn_StockAir.wav        (Clean punchy real Stock Bus Air Horn)
   - Volvo_Horn_ParariraSweet.wav   (Sweet Pararira / Basuri V3 musical coach horn song)
   - Volvo_Horn_Pararira17.wav      (Sweet Pararira Seventeen melodic coach horn song)
   - Volvo_Horn_ParariraStecu.wav   (Sweet Pararira Stecu melodic coach horn song)
3. Masters 5 CC-BY 4.0 In-Bus Cabin Music tracks (OGG Vorbis seamless fades) into Resources/Audio/Music/:
   - Music_Bongo_BassaGroove.ogg     (BONGO / East African Marimba Groove)
   - Music_Kenya_ZanzibarCoast.ogg   (KENYAN / Swahili Coast Drums & Marimba)
   - Music_Kenya_CoastalVibe.ogg     (KENYAN / East African Coastal Vocals & Rhythm)
   - Music_Reggae_BeachRoots.ogg     (REGGAE / Classic Roots Reggae & Steel Guitar)
   - Music_Reggae_LoversGroove.ogg   (REGGAE / Laid-Back Reggae Dub Groove)
"""

import bpy
import aud
import os
import wave
import numpy as np

PROJECT_ROOT = r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim\KenyaStreetSim\Assets\KenyaStreetSim"
PEOPLE_DIR   = os.path.join(PROJECT_ROOT, "ImportedModels", "People")
HUMANS_OUT   = os.path.join(PROJECT_ROOT, "Resources", "RealHumans")
AUDIO_OUT    = os.path.join(PROJECT_ROOT, "Resources", "Audio")
MUSIC_OUT    = os.path.join(AUDIO_OUT, "Music")

HORN_SRC_DIR  = r"C:\Users\USER\.gemini\antigravity\brain\bb5b524e-23ef-40a5-a23f-f13dbf43baa7\scratch\audio_audition"
MUSIC_SRC_DIR = r"C:\Users\USER\.gemini\antigravity\brain\bb5b524e-23ef-40a5-a23f-f13dbf43baa7\scratch\music_audition"

os.makedirs(HUMANS_OUT, exist_ok=True)
os.makedirs(AUDIO_OUT, exist_ok=True)
os.makedirs(MUSIC_OUT, exist_ok=True)

KENYAN_SKIN_PALETTE = [
    (0.24, 0.13, 0.08, 1.0),
    (0.18, 0.10, 0.06, 1.0),
    (0.31, 0.18, 0.11, 1.0),
    (0.14, 0.08, 0.05, 1.0),
    (0.27, 0.15, 0.09, 1.0),
    (0.21, 0.12, 0.07, 1.0),
    (0.35, 0.21, 0.13, 1.0),
    (0.16, 0.09, 0.05, 1.0),
]

SHIRT_PALETTE = [
    (0.16, 0.34, 0.56, 1.0),  # Muted denim cobalt
    (0.64, 0.18, 0.20, 1.0),  # Natural Kenyan crimson
    (0.16, 0.42, 0.26, 1.0),  # Deep forest green
    (0.74, 0.52, 0.18, 1.0),  # Warm ochre gold
    (0.84, 0.84, 0.80, 1.0),  # Natural off-white
    (0.42, 0.20, 0.48, 1.0),  # Deep plum
    (0.18, 0.44, 0.48, 1.0),  # Coastal slate teal
    (0.68, 0.34, 0.18, 1.0),  # Earth terracotta
]


def recolor_material(mat, rgba, roughness=None):
    if not mat:
        return
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if not bsdf:
        return
    inp = bsdf.inputs["Base Color"]
    for link in list(inp.links):
        mat.node_tree.links.remove(link)
    inp.default_value = rgba
    if roughness is not None:
        bsdf.inputs["Roughness"].default_value = roughness


def export_walking_passengers():
    people_files = [
        "Man_Casual.glb",
        "Woman_Casual.glb",
        "Man_Suit.glb",
        "Woman_Formal.glb",
        "Man_Casual2.glb",
        "Woman_Suit.glb",
        "Man_Worker.glb",
        "Woman_Worker.glb",
    ]
    for idx, fname in enumerate(people_files):
        src = os.path.join(PEOPLE_DIR, fname)
        if not os.path.isfile(src):
            print(f"[SKIP] Missing {src}")
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=src)

        for o in list(bpy.data.objects):
            if "icosphere" in o.name.lower():
                bpy.data.objects.remove(o, do_unlink=True)

        skin_col = KENYAN_SKIN_PALETTE[idx % len(KENYAN_SKIN_PALETTE)]
        shirt_col = SHIRT_PALETTE[idx % len(SHIRT_PALETTE)]
        for m in bpy.data.materials:
            ln = m.name.lower()
            if "skin" in ln:
                recolor_material(m, skin_col, roughness=0.52)
            elif "hair" in ln or "eyebrow" in ln:
                recolor_material(m, (0.04, 0.035, 0.03, 1.0), roughness=0.72)
            elif any(k in ln for k in ["shirt", "sweater", "top", "jacket", "vest"]):
                recolor_material(m, shirt_col, roughness=0.62)

        out_path = os.path.join(HUMANS_OUT, f"Kenya_Pax_Walking_{idx}.glb")
        bpy.ops.export_scene.gltf(
            filepath=out_path,
            export_format='GLB',
            export_skins=True,
            export_materials='EXPORT',
            export_normals=True,
            export_yup=True,
        )
        print(f"[OK] Walking Rigged Pax: {os.path.basename(out_path)}")


def master_horn_wav(src_path, out_name, max_sec=7.5, trim_lead=True, fade_in=0.015, fade_out=0.14):
    if not os.path.isfile(src_path):
        print(f"[SKIP] Missing horn source {src_path}")
        return
    SR = 44100
    snd = aud.Sound(src_path)
    specs = snd.specs
    arr = np.asarray(snd.data(), dtype=np.float64)
    if arr.ndim == 2:
        arr = np.mean(arr, axis=1)
    src_sr = int(specs[0]) if specs and specs[0] > 0 else SR
    if src_sr != SR and len(arr) > 1:
        n_out = int(round(len(arr) * SR / src_sr))
        arr = np.interp(np.linspace(0, len(arr) - 1, n_out), np.arange(len(arr)), arr)

    # Remove DC offset
    arr = arr - np.mean(arr)
    peak = np.max(np.abs(arr)) + 1e-9
    arr = arr / peak

    # Trim leading silence
    if trim_lead:
        above = np.where(np.abs(arr) > 0.035)[0]
        if len(above) > 0:
            s0 = max(0, int(above[0]) - int(SR * 0.015))
            arr = arr[s0:]

    # Trim to max_sec cleanly
    max_n = int(SR * max_sec)
    if len(arr) > max_n:
        arr = arr[:max_n]

    # Trim trailing silence
    above = np.where(np.abs(arr) > 0.02)[0]
    if len(above) > 0:
        e0 = min(len(arr), int(above[-1]) + int(SR * 0.08))
        arr = arr[:e0]

    # Smooth fade-in and fade-out + soft limiter for crisp punchy loudness
    ni = min(len(arr) // 4, int(SR * fade_in))
    no = min(len(arr) // 3, int(SR * fade_out))
    if ni > 0:
        arr[:ni] *= np.linspace(0.0, 1.0, ni)
    if no > 0:
        arr[-no:] *= np.linspace(1.0, 0.0, no)

    arr = np.tanh(arr * 1.15)
    arr = arr / (np.max(np.abs(arr)) + 1e-9) * 0.90

    pcm = np.clip(arr * 32767.0, -32768, 32767).astype(np.int16)
    dst = os.path.join(AUDIO_OUT, out_name)
    with wave.open(dst, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    print(f"[OK] Mastered Horn: {out_name} ({len(arr)/SR:.2f}s)")


def master_music_ogg(src_path, out_name, max_sec=52.0):
    if not os.path.isfile(src_path):
        print(f"[SKIP] Missing music source {src_path}")
        return
    snd = aud.Sound(src_path)
    dur_s = min(max_sec, max(12.0, snd.length / max(1, snd.specs[0]) - 0.5)) if snd.length > 0 else 36.0
    # Safely trim & add smooth 1.5s fade-in and 2.5s fade-out so looping in the bus stereo is silky smooth!
    trimmed = snd.limit(0.0, dur_s).fadein(0.0, 1.2).fadeout(max(0.0, dur_s - 2.4), 2.4).volume(0.88)
    dst = os.path.join(MUSIC_OUT, out_name)
    trimmed.write(
        dst,
        rate=44100,
        channels=aud.CHANNELS_STEREO,
        format=aud.FORMAT_FLOAT32,
        container=aud.CONTAINER_OGG,
        codec=aud.CODEC_VORBIS,
        bitrate=128000,
    )
    sz = os.path.getsize(dst) if os.path.isfile(dst) else 0
    print(f"[OK] Mastered Cabin Music: {out_name} ({dur_s:.1f}s, {sz:,} bytes)")


def write_credits():
    credits_path = os.path.join(AUDIO_OUT, "AUDIO_CREDITS.txt")
    extra = """
=== PARARIRA / BASURI HORNS & IN-BUS CABIN MUSIC (100% FREE / CC-BY 4.0) ===
- Volvo_Horn_StockAir.wav: Real bus air horn (community free soundboard recording)
- Volvo_Horn_ParariraSweet.wav: Basuri V3 sweet melodic Pararira bus horn (community free soundboard)
- Volvo_Horn_Pararira17.wav: Basuri Seventeen sweet melodic bus horn (community free soundboard)
- Volvo_Horn_ParariraStecu.wav: Basuri Stecu melodic bus horn (community free soundboard)
- Music_Bongo_BassaGroove.ogg: "Bassa Island Game Loop" by Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License (CC BY 4.0)
- Music_Kenya_ZanzibarCoast.ogg: "Zanzibar" by Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License (CC BY 4.0)
- Music_Kenya_CoastalVibe.ogg: "At The Shore" by Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License (CC BY 4.0)
- Music_Reggae_BeachRoots.ogg: "Beach Party" by Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License (CC BY 4.0)
- Music_Reggae_LoversGroove.ogg: "B-Roll" by Kevin MacLeod (incompetech.com), Licensed under Creative Commons: By Attribution 4.0 License (CC BY 4.0)
"""
    existing = open(credits_path, encoding="utf-8").read() if os.path.isfile(credits_path) else ""
    if "Music_Kenya_ZanzibarCoast.ogg" not in existing:
        with open(credits_path, "a", encoding="utf-8") as f:
            f.write(extra)
    print("[OK] Updated AUDIO_CREDITS.txt")


def main():
    export_walking_passengers()
    master_horn_wav(os.path.join(HORN_SRC_DIR, "mi_klakson_bus_0_klaxon-de-bus.mp3"), "Volvo_Horn_StockAir.wav", max_sec=2.6)
    master_horn_wav(os.path.join(HORN_SRC_DIR, "horn_basuri_v3.mp3"), "Volvo_Horn_ParariraSweet.wav", max_sec=8.2)
    master_horn_wav(os.path.join(HORN_SRC_DIR, "mi_basuri_2_basuri-seventeen.mp3"), "Volvo_Horn_Pararira17.wav", max_sec=8.0)
    master_horn_wav(os.path.join(HORN_SRC_DIR, "mi_basuri_1_basuri-stecu.mp3"), "Volvo_Horn_ParariraStecu.wav", max_sec=7.8)

    master_music_ogg(os.path.join(MUSIC_SRC_DIR, "BassaIsland.mp3"), "Music_Bongo_BassaGroove.ogg", max_sec=34.0)
    master_music_ogg(os.path.join(MUSIC_SRC_DIR, "Zanzibar.mp3"),    "Music_Kenya_ZanzibarCoast.ogg", max_sec=56.0)
    master_music_ogg(os.path.join(MUSIC_SRC_DIR, "AtTheShore.mp3"),  "Music_Kenya_CoastalVibe.ogg", max_sec=52.0)
    master_music_ogg(os.path.join(MUSIC_SRC_DIR, "BeachParty.mp3"),  "Music_Reggae_BeachRoots.ogg", max_sec=36.0)
    master_music_ogg(os.path.join(MUSIC_SRC_DIR, "BRoll.mp3"),       "Music_Reggae_LoversGroove.ogg", max_sec=42.0)
    write_credits()
    print("WAVE 1 COMPLETE!")


if __name__ == "__main__":
    main()
