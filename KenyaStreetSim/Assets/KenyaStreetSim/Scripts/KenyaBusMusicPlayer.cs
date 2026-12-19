using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace KenyaStreetSim
{
    /// <summary>
    /// Authentic Kenyan Coach Real-Songs Cabin Stereo (BUSSID / ETS2 Style!):
    /// - Plays genuine FULL-LENGTH real vocal & live-band songs bundled in Resources/Audio/Music/
    ///   (Real Roots & Gospel Reggae, Kenyan/East African grooves, Afrobeat/Bongo/Amapiano!).
    /// - ALSO automatically loads ANY real .mp3 / .ogg / .wav songs the player drops into the local
    ///   MyBusMusic/ folder (right beside the project & in persistentDataPath), so you can press
    ///   NEXT / PREV on the bus dashboard to cruise Kenya to all your own favorite real Kenyan,
    ///   Bongo Flava, or Reggae songs!
    /// - Crisp stereo inside Cockpit & Passenger Cabin, warm muffled exterior bus bass from outside.
    /// </summary>
    public class KenyaBusMusicPlayer : MonoBehaviour
    {
        public static KenyaBusMusicPlayer Instance { get; private set; }

        public enum MusicGenre
        {
            Off = 0,
            AllSongs = 1,
            Reggae = 2,
            Kenyan = 3,
            Bongo = 4,
            MySongs = 5
        }

        private struct TrackInfo
        {
            public string id;
            public string title;
            public MusicGenre genre;
            public AudioClip clip;
            public bool isCustomUserSong;
        }

        private readonly List<TrackInfo> library = new List<TrackInfo>();
        private AudioSource musicSrc;
        private AudioLowPassFilter muffleFilter;
        private int currentTrackIdx = -1;
        private MarcopoloBusController cachedG7Bus;
        private VolvoBusAudioDriver cachedAudioDrv;

        public MusicGenre CurrentGenre { get; private set; } = MusicGenre.Off;
        public bool IsPlaying => CurrentGenre != MusicGenre.Off && !IsPaused && musicSrc != null && musicSrc.isPlaying;
        public bool IsPaused { get; private set; }
        public float Volume01 { get; private set; } = 0.56f;
        public int TotalSongCount => library.Count;
        public int CustomSongCount { get; private set; }
        public string CustomMusicFolderPath { get; private set; }

        public string CurrentGenreLabel => CurrentGenre switch
        {
            MusicGenre.AllSongs => "ALL SONGS",
            MusicGenre.Reggae   => "REGGAE",
            MusicGenre.Kenyan   => "KENYAN",
            MusicGenre.Bongo    => "BONGO/AFRO",
            MusicGenre.MySongs  => "MY SONGS",
            _ => "OFF"
        };

        public string CurrentTrackTitle
        {
            get
            {
                if (CurrentGenre == MusicGenre.Off) return $"STEREO OFF ({library.Count} SONGS)";
                if (currentTrackIdx >= 0 && currentTrackIdx < library.Count)
                {
                    int pos = GetOrdinalInCurrentGenre(currentTrackIdx, out int countInGenre);
                    return $"{pos}/{countInGenre} {library[currentTrackIdx].title}";
                }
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

            LoadBundledRealSongs();
            PrepareAndScanCustomMusicFolders();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LoadBundledRealSongs()
        {
            library.Clear();

            // 1. Curated Full-Length Real Vocal & Live-Band Songs (Creative Commons Netlabels & FMA)
            TryAddBundled("Song_Kenya_JamboBwana",        "Sneaky Club - Jambo Bwana (Kenya)",     MusicGenre.Kenyan);
            TryAddBundled("Song_Kenya_AfricanBus14",      "Cyberdread - African Bus No.14",        MusicGenre.Kenyan);
            TryAddBundled("Song_Kenya_HiFiAfricanDrums",  "Cyberdread - Hi-Fi African Brass",      MusicGenre.Kenyan);
            TryAddBundled("Song_Kenya_PrideFest",         "Assoumou Herve - Pride Fest",           MusicGenre.Kenyan);
            TryAddBundled("Song_Kenya_EastAfrica",        "Sneaky Club - East Africa",             MusicGenre.Kenyan);

            TryAddBundled("Song_Bongo_HotAmapiano",       "Alex Morgan - Hot Amapiano",            MusicGenre.Bongo);
            TryAddBundled("Song_Bongo_Afrobeat",          "Alex Morgan - Afrobeat Groove",         MusicGenre.Bongo);
            TryAddBundled("Song_Bongo_SayMyName",         "Creepzz - Say My Name",                 MusicGenre.Bongo);
            TryAddBundled("Song_Bongo_SynchroSystemClub", "Cyberdread - Synchro System Club",      MusicGenre.Bongo);
            TryAddBundled("Song_Bongo_Manganga",          "Chico Correa - Manganga",               MusicGenre.Bongo);

            TryAddBundled("Song_Reggae_TwoEyes",          "JAH Roots - Two Eyes",                  MusicGenre.Reggae);
            TryAddBundled("Song_Reggae_Redemption",       "Sure Dread - Redemption",               MusicGenre.Reggae);
            TryAddBundled("Song_Reggae_JahLove",          "Sure Dread - Jah Love",                 MusicGenre.Reggae);
            TryAddBundled("Song_Reggae_CoolBreeze",       "Sure Dread - Cool Breeze",              MusicGenre.Reggae);
            TryAddBundled("Song_Reggae_FartherEast",      "Ras Amerlock - Farther East",           MusicGenre.Reggae);
            TryAddBundled("Song_Reggae_Prayer4Dreadlion", "Ras Amerlock - Prayer 4 Dreadlion",     MusicGenre.Reggae);
            TryAddBundled("Song_Reggae_HolySpirit",       "Holy Spirit (Gospel Reggae)",           MusicGenre.Reggae);

            // 2. Auto-discover any extra real song files added to Resources/Audio/Music/
            var allRes = Resources.LoadAll<AudioClip>("Audio/Music");
            for (int i = 0; i < allRes.Length; i++)
            {
                var c = allRes[i];
                if (c == null) continue;
                bool exists = false;
                for (int k = 0; k < library.Count; k++)
                    if (library[k].clip == c) { exists = true; break; }
                if (exists) continue;

                string nm = c.name;
                MusicGenre g = nm.IndexOf("Reggae", StringComparison.OrdinalIgnoreCase) >= 0 ? MusicGenre.Reggae
                             : nm.IndexOf("Bongo", StringComparison.OrdinalIgnoreCase) >= 0 || nm.IndexOf("Afro", StringComparison.OrdinalIgnoreCase) >= 0 ? MusicGenre.Bongo
                             : MusicGenre.Kenyan;
                library.Add(new TrackInfo
                {
                    id = nm,
                    title = nm.Replace("Song_", "").Replace("_", " "),
                    genre = g,
                    clip = c,
                    isCustomUserSong = false
                });
            }
        }

        private void TryAddBundled(string assetName, string displayTitle, MusicGenre genre)
        {
            var clip = Resources.Load<AudioClip>($"Audio/Music/{assetName}");
            if (clip == null) return;
            library.Add(new TrackInfo
            {
                id = assetName,
                title = displayTitle,
                genre = genre,
                clip = clip,
                isCustomUserSong = false
            });
        }

        private void PrepareAndScanCustomMusicFolders()
        {
            // Create easy-to-find MyBusMusic/ folder right next to the game project AND in persistentDataPath!
            var dirsToScan = new List<string>();
            try
            {
                string projParent = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string mainDir = Path.Combine(projParent, "MyBusMusic");
                Directory.CreateDirectory(mainDir);
                CustomMusicFolderPath = mainDir;
                EnsureReadmeFile(mainDir);
                dirsToScan.Add(mainDir);
            }
            catch { }

            try
            {
                string persDir = Path.Combine(Application.persistentDataPath, "MyBusMusic");
                Directory.CreateDirectory(persDir);
                if (string.IsNullOrEmpty(CustomMusicFolderPath)) CustomMusicFolderPath = persDir;
                EnsureReadmeFile(persDir);
                if (!dirsToScan.Contains(persDir)) dirsToScan.Add(persDir);
            }
            catch { }

            for (int i = 0; i < dirsToScan.Count; i++)
            {
                StartCoroutine(LoadUserAudioFilesInFolder(dirsToScan[i]));
            }
        }

        private static void EnsureReadmeFile(string folder)
        {
            string readme = Path.Combine(folder, "PUT_YOUR_REAL_MP3_SONGS_HERE.txt");
            if (!File.Exists(readme))
            {
                File.WriteAllText(readme,
                    "KENYA BUS SIMULATOR — YOUR REAL CABIN SONGS FOLDER\r\n" +
                    "==================================================\r\n" +
                    "Drop ANY of your favorite real Kenyan, Bongo Flava, Reggae, Benga, or Mugithi\r\n" +
                    ".mp3, .ogg, or .wav songs directly into this folder!\r\n\r\n" +
                    "In the game, press [F7] or use the Dashboard MUSIC / PREV / NEXT buttons\r\n" +
                    "to play and skip through all your real songs inside the bus!\r\n");
            }
        }

        private IEnumerator LoadUserAudioFilesInFolder(string folder)
        {
            if (!Directory.Exists(folder)) yield break;
            string[] files;
            try { files = Directory.GetFiles(folder); }
            catch { yield break; }
            Array.Sort(files);

            foreach (var f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                AudioType aType = ext switch
                {
                    ".mp3" => AudioType.MPEG,
                    ".ogg" => AudioType.OGGVORBIS,
                    ".wav" => AudioType.WAV,
                    _ => AudioType.UNKNOWN
                };
                if (aType == AudioType.UNKNOWN) continue;

                string uri = new Uri(f).AbsoluteUri;
                using var req = UnityWebRequestMultimedia.GetAudioClip(uri, aType);
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) continue;

                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length < 1f) continue;

                string cleanName = Path.GetFileNameWithoutExtension(f).Replace("_", " ");
                clip.name = cleanName;
                library.Add(new TrackInfo
                {
                    id = f,
                    title = cleanName,
                    genre = MusicGenre.MySongs,
                    clip = clip,
                    isCustomUserSong = true
                });
                CustomSongCount++;
            }
        }

        public void CycleGenre()
        {
            int maxModes = CustomSongCount > 0 ? 6 : 5;
            int next = ((int)CurrentGenre + 1) % maxModes;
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
                    StreetGameLoop.Instance?.hud?.ShowToast("CABIN STEREO: OFF");
                }
                return;
            }

            if (library.Count == 0) LoadBundledRealSongs();
            int firstIdx = FindStepTrackIndex(-1, +1, genre);
            if (firstIdx >= 0)
            {
                PlayTrackAtIndex(firstIdx, !silent);
            }
        }

        public void TogglePlayPause()
        {
            if (CurrentGenre == MusicGenre.Off)
            {
                SetGenre(MusicGenre.AllSongs);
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
                SetGenre(MusicGenre.AllSongs);
                return;
            }
            int nextIdx = FindStepTrackIndex(currentTrackIdx, +1, CurrentGenre);
            if (nextIdx >= 0)
            {
                IsPaused = false;
                PlayTrackAtIndex(nextIdx, showToast: true);
            }
        }

        public void PrevTrack()
        {
            if (CurrentGenre == MusicGenre.Off)
            {
                SetGenre(MusicGenre.AllSongs);
                return;
            }
            int prevIdx = FindStepTrackIndex(currentTrackIdx < 0 ? 0 : currentTrackIdx, -1, CurrentGenre);
            if (prevIdx >= 0)
            {
                IsPaused = false;
                PlayTrackAtIndex(prevIdx, showToast: true);
            }
        }

        public void SetVolumeDirect(float v) => Volume01 = Mathf.Clamp01(v);

        public void AdjustVolume(float delta)
        {
            Volume01 = Mathf.Clamp(Volume01 + delta, 0.15f, 1.0f);
            KenyaStreetAudio.Instance?.PlayUiClick();
            StreetGameLoop.Instance?.hud?.ShowToast($"CABIN STEREO VOLUME: {Mathf.RoundToInt(Volume01 * 100f)}%");
        }

        private bool MatchesGenre(TrackInfo t, MusicGenre genre)
        {
            if (genre == MusicGenre.AllSongs) return true;
            if (genre == MusicGenre.MySongs) return t.isCustomUserSong;
            return t.genre == genre;
        }

        private int FindStepTrackIndex(int fromIndex, int dir, MusicGenre genre)
        {
            if (library.Count == 0) return -1;
            int n = library.Count;
            for (int step = 1; step <= n; step++)
            {
                int idx = ((fromIndex + dir * step) % n + n) % n;
                if (MatchesGenre(library[idx], genre))
                    return idx;
            }
            return 0;
        }

        private int GetOrdinalInCurrentGenre(int targetIdx, out int totalInGenre)
        {
            totalInGenre = 0;
            int ordinal = 1;
            for (int i = 0; i < library.Count; i++)
            {
                if (!MatchesGenre(library[i], CurrentGenre)) continue;
                totalInGenre++;
                if (i == targetIdx) ordinal = totalInGenre;
            }
            if (totalInGenre <= 0) totalInGenre = Mathf.Max(1, library.Count);
            return ordinal;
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
                StreetGameLoop.Instance?.hud?.ShowToast($"NOW PLAYING [{CurrentGenreLabel}]: {CurrentTrackTitle}");
            }
        }

        private void Update()
        {
            if (musicSrc == null || CurrentGenre == MusicGenre.Off) return;

            var loop = StreetGameLoop.Instance;
            bool running = (loop != null && loop.State == StreetGameLoop.RunState.Running)
                        || RealWorld.KenyaRealWorldDriveController.IsDrivingActive
                        || EnaCoachKenyaMapBridge.IsActiveMapBridge
                        || NairobiHub.EnaCoachNairobiHubBridge.Instance != null;

            var g7Bus = EnaCoachKenyaMapBridge.Instance != null ? EnaCoachKenyaMapBridge.Instance.bus
                      : (NairobiHub.EnaCoachNairobiHubBridge.Instance != null ? NairobiHub.EnaCoachNairobiHubBridge.Instance.bus : null);
            if (g7Bus != cachedG7Bus)
            {
                cachedG7Bus = g7Bus;
                cachedAudioDrv = g7Bus != null ? g7Bus.GetComponent<VolvoBusAudioDriver>() : null;
            }
            bool busPowered = g7Bus == null || g7Bus.EngineRunning;
            bool startingUp = cachedAudioDrv != null && cachedAudioDrv.IsStartupAudioActive;
            if (!busPowered || startingUp)
            {
                musicSrc.volume = Mathf.Lerp(musicSrc.volume, 0f, Time.unscaledDeltaTime * 10f);
                return;
            }

            if (running && !IsPaused && !musicSrc.isPlaying && musicSrc.clip != null && library.Count > 0)
            {
                int nextIdx = FindStepTrackIndex(currentTrackIdx, +1, CurrentGenre);
                if (nextIdx >= 0) PlayTrackAtIndex(nextIdx, showToast: false);
            }

            bool insideBus = false;
            var rig = EnaCoachKenyaMapBridge.Instance != null ? EnaCoachKenyaMapBridge.Instance.rig
                    : (NairobiHub.EnaCoachNairobiHubBridge.Instance != null ? NairobiHub.EnaCoachNairobiHubBridge.Instance.rig : null);
            if (rig != null)
            {
                insideBus = (rig.cameraMode == 0 && !rig.IsBoardingCameraActive) || rig.cameraMode == 8;
            }
            else
            {
                var activeCam = loop != null ? loop.streetCamera : RealWorld.KenyaRealWorldDriveController.ActiveCameraStatic;
                if (running && activeCam != null)
                {
                    var mode = activeCam.CurrentMode;
                    bool walkOut = KenyaDriverWalkAround.Instance != null && KenyaDriverWalkAround.Instance.IsWalkingOutside;
                    insideBus = !walkOut && (mode == KenyaStreetCamera.CameraMode.CockpitRHD || mode == KenyaStreetCamera.CameraMode.PassengerCabin);
                }
            }

            // Balanced cabin mix: pleasant Capital FM stereo in the background while keeping the Scania DC13 diesel clearly audible!
            bool busParked = g7Bus != null && g7Bus.CurrentSpeedKmh < 3.5f;
            float targetVol = running && !IsPaused
                ? Volume01 * (insideBus ? (busParked ? 0.24f : 0.36f) : 0.14f)
                : 0f;
            float targetCutoff = insideBus ? 21500f : 1450f;

            musicSrc.volume = Mathf.Lerp(musicSrc.volume, targetVol, Time.unscaledDeltaTime * (targetVol > musicSrc.volume ? 2.2f : 6.0f));
            if (muffleFilter != null)
            {
                muffleFilter.cutoffFrequency = Mathf.Lerp(muffleFilter.cutoffFrequency, targetCutoff, Time.unscaledDeltaTime * 6f);
            }
        }
    }
}
