using System.Collections.Generic;
using UnityEngine;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan Coach Cabin Entertainment Stereo System:
    /// - Plays real Bongo, Reggae, and Kenyan Coast/Traveler music from Resources/Audio/Music/!
    /// - Controlled right from the Dashboard Controls or [F7] shortcut (Genre, Play/Pause, Next Track, Volume).
    /// - Sounds crisp & immersive inside the Cockpit & Passenger Cabin, and gently warm/muffled when viewed from outside!
    /// </summary>
    public class KenyaBusMusicPlayer : MonoBehaviour
    {
        public static KenyaBusMusicPlayer Instance { get; private set; }

        public enum MusicGenre
        {
            Off = 0,
            Bongo = 1,
            Reggae = 2,
            Kenyan = 3,
            AllMix = 4
        }

        private struct TrackInfo
        {
            public string resourcePath;
            public string title;
            public MusicGenre genre;
            public AudioClip clip;
        }

        private readonly List<TrackInfo> library = new List<TrackInfo>();
        private AudioSource musicSrc;
        private AudioLowPassFilter muffleFilter;
        private int currentTrackIdx = -1;

        public MusicGenre CurrentGenre { get; private set; } = MusicGenre.Off;
        public bool IsPlaying => CurrentGenre != MusicGenre.Off && !IsPaused && musicSrc != null && musicSrc.isPlaying;
        public bool IsPaused { get; private set; }
        public float Volume01 { get; private set; } = 0.62f;

        public string CurrentGenreLabel => CurrentGenre switch
        {
            MusicGenre.Bongo  => "BONGO",
            MusicGenre.Reggae => "REGGAE",
            MusicGenre.Kenyan => "KENYAN",
            MusicGenre.AllMix => "ALL MIX",
            _ => "OFF"
        };

        public string CurrentTrackTitle
        {
            get
            {
                if (CurrentGenre == MusicGenre.Off) return "CABIN STEREO OFF";
                if (currentTrackIdx >= 0 && currentTrackIdx < library.Count)
                    return library[currentTrackIdx].title;
                return CurrentGenreLabel;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            musicSrc = gameObject.AddComponent<AudioSource>();
            musicSrc.loop = false;
            musicSrc.playOnAwake = false;
            musicSrc.spatialBlend = 0f;
            musicSrc.priority = 110;
            musicSrc.volume = 0f;

            muffleFilter = gameObject.AddComponent<AudioLowPassFilter>();
            muffleFilter.cutoffFrequency = 22000f;

            LoadLibrary();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LoadLibrary()
        {
            library.Clear();
            TryAddTrack("Audio/Music/Music_Bongo_BassaGroove",   "Bongo — Bassa Coast Groove",  MusicGenre.Bongo);
            TryAddTrack("Audio/Music/Music_Kenya_ZanzibarCoast", "Kenyan — Zanzibar Coast",     MusicGenre.Kenyan);
            TryAddTrack("Audio/Music/Music_Kenya_CoastalVibe",   "Kenyan — Mombasa Shore Vibe", MusicGenre.Kenyan);
            TryAddTrack("Audio/Music/Music_Reggae_BeachRoots",   "Reggae — Beach Roots Riddim", MusicGenre.Reggae);
            TryAddTrack("Audio/Music/Music_Reggae_LoversGroove", "Reggae — Lovers Rock Groove", MusicGenre.Reggae);
        }

        private void TryAddTrack(string resPath, string title, MusicGenre genre)
        {
            var clip = Resources.Load<AudioClip>(resPath);
            if (clip == null) return;
            library.Add(new TrackInfo
            {
                resourcePath = resPath,
                title = title,
                genre = genre,
                clip = clip
            });
        }

        public void CycleGenre()
        {
            int next = ((int)CurrentGenre + 1) % 5;
            SetGenre((MusicGenre)next);
        }

        public void SetGenre(MusicGenre genre, bool silent = false)
        {
            CurrentGenre = genre;
            IsPaused = false;

            if (genre == MusicGenre.Off)
            {
                if (musicSrc != null) musicSrc.Stop();
                currentTrackIdx = -1;
                if (!silent)
                {
                    KenyaStreetAudio.Instance?.PlayUiClick();
                    StreetGameLoop.Instance?.hud?.ShowToast("CABIN MUSIC: OFF");
                }
                return;
            }

            if (library.Count == 0) LoadLibrary();
            int firstIdx = FindNextTrackIndex(-1, genre);
            if (firstIdx >= 0)
            {
                PlayTrackAtIndex(firstIdx, !silent);
            }
        }

        public void TogglePlayPause()
        {
            if (CurrentGenre == MusicGenre.Off)
            {
                SetGenre(MusicGenre.Kenyan);
                return;
            }
            IsPaused = !IsPaused;
            if (musicSrc != null)
            {
                if (IsPaused) musicSrc.Pause();
                else musicSrc.UnPause();
            }
            KenyaStreetAudio.Instance?.PlayUiClick();
            StreetGameLoop.Instance?.hud?.ShowToast(IsPaused ? "CABIN MUSIC PAUSED" : $"NOW PLAYING: {CurrentTrackTitle}");
        }

        public void NextTrack()
        {
            if (CurrentGenre == MusicGenre.Off)
            {
                SetGenre(MusicGenre.AllMix);
                return;
            }
            int nextIdx = FindNextTrackIndex(currentTrackIdx, CurrentGenre);
            if (nextIdx >= 0)
            {
                IsPaused = false;
                PlayTrackAtIndex(nextIdx, showToast: true);
            }
        }

        public void AdjustVolume(float delta)
        {
            Volume01 = Mathf.Clamp(Volume01 + delta, 0.15f, 1.0f);
            KenyaStreetAudio.Instance?.PlayUiClick();
            StreetGameLoop.Instance?.hud?.ShowToast($"CABIN STEREO VOLUME: {Mathf.RoundToInt(Volume01 * 100f)}%");
        }

        private int FindNextTrackIndex(int afterIndex, MusicGenre genre)
        {
            if (library.Count == 0) return -1;
            for (int step = 1; step <= library.Count; step++)
            {
                int idx = (afterIndex + step + library.Count) % library.Count;
                if (genre == MusicGenre.AllMix || library[idx].genre == genre)
                    return idx;
            }
            return 0;
        }

        private void PlayTrackAtIndex(int idx, bool showToast)
        {
            if (idx < 0 || idx >= library.Count || musicSrc == null) return;
            currentTrackIdx = idx;
            musicSrc.clip = library[idx].clip;
            musicSrc.time = 0f;
            musicSrc.Play();
            if (showToast)
            {
                KenyaStreetAudio.Instance?.PlayUiClick();
                StreetGameLoop.Instance?.hud?.ShowToast($"CABIN STEREO [{CurrentGenreLabel}]: {library[idx].title}");
            }
        }

        private void Update()
        {
            if (musicSrc == null || CurrentGenre == MusicGenre.Off) return;

            var loop = StreetGameLoop.Instance;
            bool running = loop != null && loop.State == StreetGameLoop.RunState.Running;

            // Auto-advance seamlessly to the next track in the chosen genre!
            if (running && !IsPaused && !musicSrc.isPlaying && musicSrc.clip != null && library.Count > 0)
            {
                int nextIdx = FindNextTrackIndex(currentTrackIdx, CurrentGenre);
                if (nextIdx >= 0) PlayTrackAtIndex(nextIdx, showToast: false);
            }

            // Crisp full-range stereo inside Cockpit / Cabin, warm muffled exterior bus bass when outside!
            bool insideBus = false;
            if (running && loop.streetCamera != null)
            {
                var mode = loop.streetCamera.CurrentMode;
                bool walkOut = KenyaDriverWalkAround.Instance != null && KenyaDriverWalkAround.Instance.IsWalkingOutside;
                insideBus = !walkOut && (mode == KenyaStreetCamera.CameraMode.CockpitRHD || mode == KenyaStreetCamera.CameraMode.PassengerCabin);
            }

            float targetVol = running && !IsPaused
                ? Volume01 * (insideBus ? 0.54f : 0.24f)
                : 0f;
            float targetCutoff = insideBus ? 21000f : 1350f;

            musicSrc.volume = Mathf.Lerp(musicSrc.volume, targetVol, Time.unscaledDeltaTime * 5f);
            if (muffleFilter != null)
            {
                muffleFilter.cutoffFrequency = Mathf.Lerp(muffleFilter.cutoffFrequency, targetCutoff, Time.unscaledDeltaTime * 6f);
            }
        }
    }
}
