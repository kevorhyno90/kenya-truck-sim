"""
Studio-Grade Kenyan Scania DC13/V8 Audio Generator (44.1 kHz, 16-bit PCM WAVs).
Outputs directly into KenyaStreetSim/Assets/KenyaStreetSim/Resources/Audio/:
  - Scania_Engine_Idle.wav      (Silky deep warm 650-RPM Scania diesel idle purr — zero harsh buzz!)
  - Scania_Engine_Load.wav      (Sweet throaty Scania DC13 / V8 acceleration roar!)
  - Scania_Turbo_Spool.wav      (Silky Garrett turbocharger spool whistle!)
  - Scania_Turbo_Flutter.wav    (Sweet wastegate gear-shift turbo blow-off 'pssh-tu-tu-tu'!)
  - Scania_AirBrake_Hiss.wav    (Authentic heavy-coach pneumatic 8-bar air-brake pressure release!)
  - Scania_Door_Pneumatic.wav   (Smooth pneumatic bus folding-door air puff + glide + soft latch!)
"""
import os
import math
import wave
import numpy as np

AUDIO_DIR = r"C:\Users\USER\.gemini\antigravity\scratch\kenya-truck-sim\KenyaStreetSim\Assets\KenyaStreetSim\Resources\Audio"
os.makedirs(AUDIO_DIR, exist_ok=True)
SR = 44100


def save_wav(path, samples):
    samples = np.asarray(samples, dtype=np.float64)
    peak = np.max(np.abs(samples))
    if peak > 1e-6:
        samples = samples / peak * 0.90
    pcm = np.clip(samples * 32767.0, -32767, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    print(f"[Audio] {os.path.basename(path)} ({len(samples)/SR:.2f}s, {os.path.getsize(path)/1024:.1f} KB)")


def fft_bandpass(x, lo_hz, hi_hz):
    n = len(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    spec = np.fft.rfft(x)
    mask = np.ones_like(freqs)
    if lo_hz > 0:
        lo_w = max(15.0, lo_hz * 0.25)
        mask *= np.clip((freqs - (lo_hz - lo_w)) / (2.0 * lo_w), 0.0, 1.0)
    if hi_hz < SR * 0.5:
        hi_w = max(40.0, hi_hz * 0.25)
        mask *= np.clip(((hi_hz + hi_w) - freqs) / (2.0 * hi_w), 0.0, 1.0)
    return np.fft.irfft(spec * mask, n=n)


def make_seamless_loop(sig, fade_sec=0.22):
    n_fade = int(SR * fade_sec)
    if n_fade * 2 >= len(sig):
        return sig
    body = sig[:-n_fade].copy()
    tail = sig[-n_fade:]
    t = np.linspace(0.0, 1.0, n_fade)
    w_in = np.sin(t * math.pi * 0.5) ** 2
    w_out = 1.0 - w_in
    body[:n_fade] = body[:n_fade] * w_in + tail * w_out
    return body


def build_scania_engine_idle():
    rng = np.random.default_rng(25401)
    dur = 3.8
    n = int(SR * dur)
    t = np.arange(n) / SR
    f0 = 32.0  # Warm 650-RPM 6-cyl/V8 firing pulse
    lope = 1.0 + 0.065 * np.sin(2.0 * math.pi * 2.0 * t) + 0.03 * np.sin(2.0 * math.pi * 4.0 * t + 0.9)
    sig = np.zeros(n)
    for mult, amp, ph in [
        (0.5, 0.34, 0.0), (1.0, 0.94, 0.2), (1.5, 0.44, 0.8),
        (2.0, 0.80, 1.4), (3.0, 0.48, 2.1), (4.0, 0.28, 0.5),
        (5.0, 0.14, 1.7), (6.0, 0.08, 2.8), (8.0, 0.04, 0.3),
    ]:
        sig += amp * np.sin(2.0 * math.pi * (f0 * mult) * t + ph) * lope
    comb_env = 0.55 + 0.45 * np.maximum(0.0, np.sin(2.0 * math.pi * f0 * t)) ** 2.2
    airflow = fft_bandpass(rng.standard_normal(n), 70.0, 340.0) * comb_env * 0.44
    injector = fft_bandpass(rng.standard_normal(n), 400.0, 780.0) * comb_env * 0.055
    out = fft_bandpass(sig + airflow + injector, 24.0, 860.0)
    out = make_seamless_loop(np.tanh(out * 0.60), 0.25)
    save_wav(os.path.join(AUDIO_DIR, "Scania_Engine_Idle.wav"), out)


def build_scania_engine_load():
    rng = np.random.default_rng(25402)
    dur = 3.6
    n = int(SR * dur)
    t = np.arange(n) / SR
    f0 = 68.0  # Sweet throaty Scania DC13 / V8 pull
    sig = np.zeros(n)
    for mult, amp, ph in [
        (0.5, 0.30, 0.1), (1.0, 0.96, 0.0), (1.5, 0.58, 0.7),
        (2.0, 0.84, 1.3), (2.5, 0.34, 2.0), (3.0, 0.50, 0.4),
        (4.0, 0.24, 1.9), (5.0, 0.12, 0.8), (6.0, 0.06, 2.5),
    ]:
        sig += amp * np.sin(2.0 * math.pi * (f0 * mult) * t + ph)
    pulse = 0.66 + 0.34 * np.sin(2.0 * math.pi * f0 * t)
    exhaust = fft_bandpass(rng.standard_normal(n), 90.0, 580.0) * pulse * 0.52
    intake = fft_bandpass(rng.standard_normal(n), 230.0, 860.0) * 0.14
    out = fft_bandpass(sig + exhaust + intake, 30.0, 1180.0)
    out = make_seamless_loop(np.tanh(out * 0.66), 0.25)
    save_wav(os.path.join(AUDIO_DIR, "Scania_Engine_Load.wav"), out)


def build_scania_turbo_spool():
    rng = np.random.default_rng(25403)
    dur = 2.8
    n = int(SR * dur)
    t = np.arange(n) / SR
    shimmer = 1.0 + 0.012 * np.sin(2.0 * math.pi * 6.0 * t) + 0.006 * np.sin(2.0 * math.pi * 11.0 * t)
    whistle = (
        0.78 * np.sin(2.0 * math.pi * 2250.0 * t) * shimmer
        + 0.20 * np.sin(2.0 * math.pi * 4500.0 * t + 0.5) * shimmer
        + 0.12 * np.sin(2.0 * math.pi * 1125.0 * t + 1.2)
    )
    air_rush = fft_bandpass(rng.standard_normal(n), 1700.0, 3400.0) * 0.26
    out = make_seamless_loop(fft_bandpass(whistle + air_rush, 900.0, 5200.0), 0.20)
    save_wav(os.path.join(AUDIO_DIR, "Scania_Turbo_Spool.wav"), out)


def build_scania_turbo_flutter():
    rng = np.random.default_rng(25404)
    dur = 0.72
    n = int(SR * dur)
    t = np.arange(n) / SR
    env_main = np.exp(-t * 5.0) * np.minimum(1.0, t / 0.018)
    flutter = 0.50 + 0.50 * np.maximum(0.0, np.cos(2.0 * math.pi * 12.5 * t)) ** 1.6
    phase = 2.0 * math.pi * (3400.0 * t - 1950.0 * (1.0 - np.exp(-t * 3.2)) / 3.2)
    whine = np.sin(phase) * 0.50 * env_main * flutter
    air = fft_bandpass(rng.standard_normal(n), 1300.0, 4600.0) * env_main * flutter * 0.85
    out = (whine + air) * np.clip((dur - t) / 0.06, 0.0, 1.0)
    save_wav(os.path.join(AUDIO_DIR, "Scania_Turbo_Flutter.wav"), out)


def build_scania_air_brake_hiss():
    rng = np.random.default_rng(25405)
    dur = 0.95
    n = int(SR * dur)
    t = np.arange(n) / SR
    valve_pop = np.exp(-((t - 0.016) / 0.008) ** 2) * np.sin(2.0 * math.pi * 240.0 * t) * 0.55
    env_hi = np.minimum(1.0, t / 0.012) * np.exp(-t * 3.9)
    env_lo = np.minimum(1.0, t / 0.025) * np.exp(-t * 2.6)
    hiss_mid = fft_bandpass(rng.standard_normal(n), 850.0, 3200.0) * env_lo * 0.92
    hiss_hi  = fft_bandpass(rng.standard_normal(n), 3000.0, 6800.0) * env_hi * 0.58
    hiss_lo  = fft_bandpass(rng.standard_normal(n), 220.0, 820.0) * env_lo * 0.42
    out = (valve_pop + hiss_mid + hiss_hi + hiss_lo) * np.clip((dur - t) / 0.08, 0.0, 1.0)
    save_wav(os.path.join(AUDIO_DIR, "Scania_AirBrake_Hiss.wav"), out)


def build_scania_door_pneumatic():
    rng = np.random.default_rng(25406)
    dur = 1.25
    n = int(SR * dur)
    t = np.arange(n) / SR
    puff_env = np.minimum(1.0, t / 0.018) * np.exp(-t * 6.2)
    puff = fft_bandpass(rng.standard_normal(n), 950.0, 3500.0) * puff_env * 0.80
    glide_env = np.clip((t - 0.12) / 0.14, 0.0, 1.0) * np.clip((0.98 - t) / 0.16, 0.0, 1.0)
    glide = (fft_bandpass(rng.standard_normal(n), 260.0, 900.0) * 0.24 + np.sin(2.0 * math.pi * (175.0 + 35.0 * t) * t) * 0.08) * glide_env
    thump_env = np.exp(-((t - 0.96) / 0.032) ** 2)
    thump = (np.sin(2.0 * math.pi * 92.0 * t) * 0.55 + np.sin(2.0 * math.pi * 165.0 * t) * 0.22) * thump_env
    chime_env = np.exp(-np.maximum(0.0, t - 0.05) * 9.5) * (t >= 0.05)
    chime = (np.sin(2.0 * math.pi * 880.0 * t) * 0.14 + np.sin(2.0 * math.pi * 1320.0 * t) * 0.07) * chime_env
    out = (puff + glide + thump + chime) * np.clip((dur - t) / 0.06, 0.0, 1.0)
    save_wav(os.path.join(AUDIO_DIR, "Scania_Door_Pneumatic.wav"), out)


if __name__ == "__main__":
    build_scania_engine_idle()
    build_scania_engine_load()
    build_scania_turbo_spool()
    build_scania_turbo_flutter()
    build_scania_air_brake_hiss()
    build_scania_door_pneumatic()
    print("=== ALL 6 STUDIO SCANIA AUDIO WAVS READY ===")
