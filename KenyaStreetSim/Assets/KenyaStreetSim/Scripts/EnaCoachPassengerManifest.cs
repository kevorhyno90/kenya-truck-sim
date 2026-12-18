using System;
using System.Collections.Generic;
using UnityEngine;

#pragma warning disable IDE0130
namespace KenyaStreetSim
#pragma warning restore IDE0130
{
    /// <summary>
    /// Authentic Multi-Stop ENA Coach Passenger Manifest &amp; Live Kenya Bank Ledger:
    /// - Generates individual named passengers (seat #, name, pickup town, drop-off town, fare) across
    ///   EVERY station on the active route (e.g. Migori half-full -> Kisii/Keroka -> fills by Bomet ->
    ///   Narok drop/pick -> Nairobi drop/pick -> Voi -> Mombasa!).
    /// - Every boarding/alighting stop immediately pays real passenger fares into the Bank Account.
    /// - Tracks a persistent itemized Bank Statement (fares, EPH parcels, job bonuses, meal stops,
    ///   salutes, garage repairs, fuel, and traffic/animal fines).
    /// </summary>
    public sealed class EnaCoachPassengerManifest : MonoBehaviour
    {
        public static EnaCoachPassengerManifest Instance { get; private set; }
        public static bool AnyModalOpenStatic => Instance != null && (Instance.IsManifestOpen || Instance.IsBankOpen);

        public enum PaxStatus { Booked, Onboard, Alighted }

        public sealed class PassengerTicket
        {
            public string seat;
            public string fullName;
            public int pickupHub;
            public int dropOffHub;
            public string pickupName;
            public string dropOffName;
            public int fareKes;
            public PaxStatus status;
        }

        [Serializable]
        public sealed class BankTransaction
        {
            public string clock;
            public string category;
            public string note;
            public int amountKes;
            public int balanceAfter;
        }

        [Serializable]
        private sealed class LedgerWrapper { public List<BankTransaction> items = new(); }

        private const string PrefLedger = "ENA_BankLedgerJson";
        public const int MaxSeats = 44;

        public readonly List<PassengerTicket> Tickets = new(96);
        public readonly List<BankTransaction> Ledger = new(40);
        public string ActiveTripLabel { get; private set; } = "NO ACTIVE ROUTE";
        public int[] ActiveStops { get; private set; } = Array.Empty<int>();

        public bool IsManifestOpen { get; private set; }
        public bool IsBankOpen { get; private set; }

        private Vector2 manifestScroll;
        private Vector2 bankScroll;

        private static readonly string[] FirstNames =
        {
            "Wanjiku", "Ochieng", "Kipchoge", "Amina", "Moraa", "Mutua", "Kamau", "Akinyi",
            "Mwangi", "Chebet", "Njoroge", "Otieno", "Nyambura", "Omondi", "Hassan", "Fatuma",
            "Barasa", "Wambui", "Kiprotich", "Achieng", "Nyakundi", "Bosibori", "Kariuki", "Zainab",
            "Ondieki", "Juma", "Mercy", "Brian", "Faith", "Kevin", "Esther", "Dennis",
            "Priya", "Rajesh", "Ananya", "Bilal", "Sarah", "David", "Hannah", "Lucas",
            "Caleb", "Grace", "Linet", "Collins", "Sharon", "Patrick", "Joyce", "Samuel"
        };

        private static readonly string[] LastNames =
        {
            "Wanjiru", "Odhiambo", "Korir", "Mohamed", "Mokaya", "Musyoka", "Githinji", "Onyango",
            "Karanja", "Ruto", "Kimani", "Owino", "Muthoni", "Okoth", "Bakari", "Ali",
            "Wekesa", "Njeri", "Tanui", "Adhiambo", "Ombati", "Kerubo", "Maina", "Salim",
            "Nyamweya", "Charo", "Chepngeno", "Kibet", "Makena", "Mbugua", "Simiyu", "Wafula",
            "Patel", "Shah", "Mehta", "Swaleh", "Evans", "Miller", "Clarke", "Weber",
            "Ogeto", "Moraa", "Ndungu", "Bett", "Ouma", "Kiplagat", "Mwenda", "Kilonzo"
        };

        private static readonly string[] SeatCols = { "A", "B", "C", "D" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            LoadLedger();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenManifest() { IsManifestOpen = true; IsBankOpen = false; }
        public void ToggleManifest() { IsManifestOpen = !IsManifestOpen; if (IsManifestOpen) IsBankOpen = false; }
        public void OpenBank() { IsBankOpen = true; IsManifestOpen = false; }
        public void ToggleBank() { IsBankOpen = !IsBankOpen; if (IsBankOpen) IsManifestOpen = false; }
        public void CloseAll() { IsManifestOpen = false; IsBankOpen = false; }

        public static string ShortHubName(int hubIdx)
        {
            if (hubIdx < 0 || hubIdx >= KenyaNetworkData.Hubs.Length) return $"STOP {hubIdx}";
            return KenyaNetworkData.Hubs[hubIdx].name
                .Replace(" City", "").Replace(" Town", "").Replace(" CBD", "").Replace(" / Sirare", "").Replace(" / Tsavo", "");
        }

        public int OnboardCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Tickets.Count; i++) if (Tickets[i].status == PaxStatus.Onboard) c++;
                return c;
            }
        }

        public int TotalAlightedCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Tickets.Count; i++) if (Tickets[i].status == PaxStatus.Alighted) c++;
                return c;
            }
        }

        public void ClearForCancellation()
        {
            Tickets.Clear();
            ActiveStops = Array.Empty<int>();
            ActiveTripLabel = "NO ACTIVE ROUTE";
            CloseAll();
        }

        public void GetStopCounts(int hubIdx, out int toAlight, out int toBoard)
        {
            toAlight = 0;
            toBoard = 0;
            for (int i = 0; i < Tickets.Count; i++)
            {
                var t = Tickets[i];
                if (t.status == PaxStatus.Onboard && t.dropOffHub == hubIdx) toAlight++;
                else if (t.status == PaxStatus.Booked && t.pickupHub == hubIdx) toBoard++;
            }
        }

        /// <summary>
        /// Builds a realistic multi-stop passenger manifest matching Kenyan long-distance coach demand:
        /// ~48% full at origin on long corridors, picking up along early towns until full, with passengers
        /// alighting at intermediate hubs (e.g. Narok, Nairobi, Voi) and new riders boarding to refill seats!
        /// </summary>
        public void GenerateForRoute(int[] stopHubs, string tripLabel)
        {
            Tickets.Clear();
            ActiveTripLabel = string.IsNullOrEmpty(tripLabel) ? "ENA COACH ROUTE" : tripLabel;
            if (stopHubs == null || stopHubs.Length < 2)
            {
                ActiveStops = Array.Empty<int>();
                return;
            }
            ActiveStops = (int[])stopHubs.Clone();

            int seed = (stopHubs[0] * 131 + stopHubs[stopHubs.Length - 1] * 977 + Time.frameCount) & 0x7FFFFFFF;
            var rng = new System.Random(seed);
            int nStops = stopHubs.Length;

            // Track seat occupancy along each stop segment s -> s+1 so no two passengers ever share a seat!
            bool[,] seatUsed = new bool[MaxSeats, nStops];

            int FindFreeSeat(int fromS, int toS)
            {
                int start = rng.Next(MaxSeats);
                for (int k = 0; k < MaxSeats; k++)
                {
                    int seat = (start + k) % MaxSeats;
                    bool ok = true;
                    for (int s = fromS; s < toS; s++)
                        if (seatUsed[seat, s]) { ok = false; break; }
                    if (ok) return seat;
                }
                return -1;
            }

            void Reserve(int seat, int fromS, int toS)
            {
                for (int s = fromS; s < toS; s++) seatUsed[seat, s] = true;
                int hubA = stopHubs[fromS];
                int hubB = stopHubs[toS];
                float km = Mathf.Max(2f, Vector2.Distance(KenyaNetworkData.Hubs[hubA].xz, KenyaNetworkData.Hubs[hubB].xz) / 85f);
                int fare = Mathf.RoundToInt(Mathf.Clamp(180f + km * 22f, 200f, 1800f) / 50f) * 50;
                // 75% Kenyan names, 25% diverse coastal/Asian/international travelers
                bool diverse = rng.NextDouble() < 0.22;
                int fnIdx = diverse ? 32 + rng.Next(8) : rng.Next(32);
                int lnIdx = diverse ? 32 + rng.Next(8) : rng.Next(32);
                Tickets.Add(new PassengerTicket
                {
                    seat = $"{(seat / 4) + 1}{SeatCols[seat % 4]}",
                    fullName = $"{FirstNames[fnIdx]} {LastNames[lnIdx]}",
                    pickupHub = hubA,
                    dropOffHub = hubB,
                    pickupName = ShortHubName(hubA),
                    dropOffName = ShortHubName(hubB),
                    fareKes = fare,
                    status = PaxStatus.Booked
                });
            }

            // Target total onboard count leaving each stop s (0 .. nStops - 2)
            for (int s = 0; s < nStops - 1; s++)
            {
                int curOn = 0;
                for (int seat = 0; seat < MaxSeats; seat++) if (seatUsed[seat, s]) curOn++;
                int hub = stopHubs[s];
                bool isMajor = hub == 0 || hub == 38 || hub == 9 || hub == 23 || hub == 3 || hub == 32 || hub == 35;
                int target;
                if (nStops <= 3)
                    target = s == 0 ? rng.Next(32, 41) : 42;
                else if (s == 0)
                    target = rng.Next(19, 25); // Start ~half full (~20-24/44) so you pick up along the corridor!
                else if (s == nStops - 2)
                    target = Mathf.Min(MaxSeats, Mathf.Max(curOn + rng.Next(4, 10), 38)); // Top up approaching destination!
                else
                    target = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(26f, 44f, s / (float)Mathf.Max(1, nStops - 3))) + (isMajor ? 4 : 0), curOn, MaxSeats);

                int wantAdd = Mathf.Max(0, target - curOn);
                for (int a = 0; a < wantAdd; a++)
                {
                    // Choose realistic drop-off hub: ~45% go to final destination, ~30% to a major hub ahead (e.g. Nairobi/Narok/Voi), ~25% intermediate
                    int destS = nStops - 1;
                    double roll = rng.NextDouble();
                    if (s < nStops - 2 && roll > 0.45)
                    {
                        var majors = new List<int>(4);
                        for (int k = s + 1; k < nStops; k++)
                        {
                            int kh = stopHubs[k];
                            if (kh == 0 || kh == 38 || kh == 3 || kh == 9 || kh == 23 || kh == 37 || kh == 32)
                                majors.Add(k);
                        }
                        if (majors.Count > 0 && roll < 0.78)
                            destS = majors[rng.Next(majors.Count)];
                        else
                            destS = rng.Next(s + 1, nStops);
                    }
                    int seat = FindFreeSeat(s, destS);
                    if (seat >= 0) Reserve(seat, s, destS);
                }
            }

            Tickets.Sort((a, b) =>
            {
                int ia = Array.IndexOf(ActiveStops, a.pickupHub);
                int ib = Array.IndexOf(ActiveStops, b.pickupHub);
                if (ia != ib) return ia.CompareTo(ib);
                return string.Compare(a.seat, b.seat, StringComparison.Ordinal);
            });
        }

        /// <summary>Commits alighting &amp; boarding for a hub stop and pays fares directly into the Bank Account!</summary>
        public int CommitStopExchange(int hubIdx, out int alighted, out int boarded)
        {
            alighted = 0;
            boarded = 0;
            int fareCollected = 0;
            bool isFinal = ActiveStops.Length > 0 && ActiveStops[ActiveStops.Length - 1] == hubIdx;
            for (int i = 0; i < Tickets.Count; i++)
            {
                var t = Tickets[i];
                if (t.status == PaxStatus.Onboard && (t.dropOffHub == hubIdx || isFinal))
                {
                    t.status = PaxStatus.Alighted;
                    alighted++;
                }
                else if (t.status == PaxStatus.Booked && t.pickupHub == hubIdx && !isFinal)
                {
                    t.status = PaxStatus.Onboard;
                    boarded++;
                    fareCollected += t.fareKes;
                }
            }
            if (fareCollected > 0)
            {
                string town = ShortHubName(hubIdx);
                StreetGameLoop.Instance?.AwardBonusKes(fareCollected, $"PAX FARES ({town})");
                RecordBankTransaction("PAX FARE", $"{boarded} pax boarded at {town}", fareCollected);
            }
            SyncVisualCabinOccupancy();
            return fareCollected;
        }

        public void SyncVisualCabinOccupancy()
        {
            var crew = EnaCoachPassengerCrew.Instance;
            if (crew == null || crew.MaxVisualPassengers <= 0) return;
            int vis = Mathf.Clamp(Mathf.RoundToInt((OnboardCount / (float)MaxSeats) * crew.MaxVisualPassengers), 0, crew.MaxVisualPassengers);
            crew.SetVisiblePassengerCount(vis);
        }

        public static void RecordBankTransaction(string category, string note, int signedAmountKes)
        {
            if (Instance == null || signedAmountKes == 0) return;
            int bal = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.TotalKesEarned : 0;
            string clk = KenyaTimeOfDay.Instance != null ? KenyaTimeOfDay.Instance.FormattedClock24 : DateTime.Now.ToString("HH:mm");
            Instance.Ledger.Insert(0, new BankTransaction
            {
                clock = clk,
                category = category,
                note = note,
                amountKes = signedAmountKes,
                balanceAfter = bal
            });
            while (Instance.Ledger.Count > 30) Instance.Ledger.RemoveAt(Instance.Ledger.Count - 1);
            Instance.SaveLedger();
        }

        private void SaveLedger()
        {
            try
            {
                var w = new LedgerWrapper { items = Ledger };
                PlayerPrefs.SetString(PrefLedger, JsonUtility.ToJson(w));
            }
            catch { }
        }

        private void LoadLedger()
        {
            Ledger.Clear();
            string raw = PlayerPrefs.GetString(PrefLedger, "");
            if (string.IsNullOrEmpty(raw)) return;
            try
            {
                var w = JsonUtility.FromJson<LedgerWrapper>(raw);
                if (w != null && w.items != null) Ledger.AddRange(w.items);
            }
            catch { }
        }

        public void DrawModals(GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnAmber, GUIStyle btnWarn)
        {
            if (IsManifestOpen) DrawManifestModal(panel, btnWarn);
            else if (IsBankOpen) DrawBankModal(panel, btnOff, btnOn, btnWarn);
        }

        private void DrawManifestModal(GUIStyle panel, GUIStyle btnWarn)
        {
            float mw = Mathf.Min(Screen.width - 48f, 820f);
            float mh = Mathf.Min(Screen.height - 72f, 540f);
            Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            GUI.Box(r, "", panel);

            int curHub = (StreetGameLoop.Instance != null && StreetGameLoop.Instance.CurrentStageIndex >= 0) ? StreetGameLoop.Instance.CurrentStageIndex : -1;
            int al = 0, bd = 0;
            if (curHub >= 0) GetStopCounts(curHub, out al, out bd);
            string nextStr = curHub >= 0 ? $"  •  Next ({ShortHubName(curHub)}): <b>-{al} off / +{bd} on</b>" : "";
            var pMan = EnaCoachUpgradeAndEconomy.Instance?.CurrentManifest;
            string cargoLine = "";
            if (pMan != null && pMan.totalItems > 0)
            {
                string destNm = !string.IsNullOrEmpty(pMan.destinationName) ? pMan.destinationName : KenyaEts2JobBoard.CurrentDestinationName;
                string cState = pMan.delivered ? "<color=#42FF7A>DELIVERED & PAID</color>"
                    : (pMan.loadedOnBus ? $"<color=#42D8FF>LOADED -> {destNm} (KES {pMan.totalFeeKes:N0} ON DELIVERY)</color>"
                    : $"<color=#FFD24A>AWAITING BAY [Y] LOAD AT {pMan.originName.ToUpperInvariant()}</color>");
                cargoLine = $"  •  EPH: <b>{pMan.totalItems}</b> [{cState}]";
            }
            GUI.Label(new Rect(r.x + 16f, r.y + 10f, mw - 140f, 40f),
                $"<size=16><color=#FFD24A><b>PASSENGER & EPH MANIFEST — {ActiveTripLabel}</b></color></size>\n" +
                $"<size=10><color=#B8D4EE>Onboard: <b>{OnboardCount} / {MaxSeats}</b>  •  Tickets: <b>{Tickets.Count}</b>{nextStr}{cargoLine}</color></size>", panel);
            if (GUI.Button(new Rect(r.x + mw - 110f, r.y + 14f, 94f, 28f), "CLOSE [ESC]", btnWarn)) IsManifestOpen = false;

            // Route stop strip
            if (ActiveStops.Length > 0)
            {
                string strip = "";
                for (int i = 0; i < ActiveStops.Length; i++)
                {
                    if (i > 0) strip += " → ";
                    string nm = ShortHubName(ActiveStops[i]);
                    strip += (ActiveStops[i] == curHub) ? $"<color=#42FF7A><b>[{nm}]</b></color>" : nm;
                }
                GUI.Box(new Rect(r.x + 16f, r.y + 54f, mw - 32f, 26f), $"<size=10>{strip}</size>", panel);
            }

            Rect view = new(r.x + 16f, r.y + 86f, mw - 32f, mh - 102f);
            float rowH = 26f;
            Rect cont = new(0f, 0f, view.width - 18f, Mathf.Max(view.height, Tickets.Count * rowH + 6f));
            manifestScroll = GUI.BeginScrollView(view, manifestScroll, cont);
            for (int i = 0; i < Tickets.Count; i++)
            {
                var t = Tickets[i];
                string stCol = t.status == PaxStatus.Onboard ? "#42FF7A" : (t.status == PaxStatus.Booked ? "#FFD24A" : "#7C8A98");
                string line = $"<size=11><b>{t.seat,-4}</b>  {t.fullName,-20}  {t.pickupName,-13} → {t.dropOffName,-13}  <b>KES {t.fareKes,5:N0}</b>   <color={stCol}><b>{t.status}</b></color></size>";
                GUI.Box(new Rect(0f, i * rowH, cont.width, rowH - 2f), line, panel);
            }
            GUI.EndScrollView();
        }

        private void DrawBankModal(GUIStyle panel, GUIStyle btnOff, GUIStyle btnOn, GUIStyle btnWarn)
        {
            float mw = Mathf.Min(Screen.width - 48f, 760f);
            float mh = Mathf.Min(Screen.height - 72f, 520f);
            Rect r = new((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
            GUI.Box(r, "", panel);

            int busBal = StreetGameLoop.Instance != null ? StreetGameLoop.Instance.TotalKesEarned : 0;
            int ephBal = EnaCoachUpgradeAndEconomy.Instance != null ? EnaCoachUpgradeAndEconomy.Instance.ParcelAccountKes : 0;
            GUI.Label(new Rect(r.x + 16f, r.y + 10f, mw - 140f, 40f),
                $"<size=16><color=#42FF7A><b>ENA COACH BANK & EPH PARCEL ACCOUNT</b></color></size>\n" +
                $"<size=11><color=#B8D4EE>Live Kenya Bank Statement — Passenger fares, EPH parcels, jobs, fuel, repairs & fines</color></size>", panel);
            if (GUI.Button(new Rect(r.x + mw - 110f, r.y + 14f, 94f, 28f), "CLOSE [ESC]", btnWarn)) IsBankOpen = false;

            GUI.Box(new Rect(r.x + 16f, r.y + 56f, 250f, 46f), $"<size=10><color=#B8D4EE>MAIN BUS BANK A/C</color></size>\n<size=16><color=#42FF7A><b>KES {busBal:N0}</b></color></size>", panel);
            GUI.Box(new Rect(r.x + 274f, r.y + 56f, 250f, 46f), $"<size=10><color=#B8D4EE>EPH PARCEL A/C</color></size>\n<size=16><color=#42D8FF><b>KES {ephBal:N0}</b></color></size>", panel);
            if (GUI.Button(new Rect(r.x + 532f, r.y + 62f, mw - 548f, 34f), ephBal > 0 ? "TRANSFER EPH -> BANK" : "EPH A/C EMPTY", ephBal > 0 ? btnOn : btnOff))
                EnaCoachUpgradeAndEconomy.Instance?.TransferAllParcelsToBusAccount();

            Rect view = new(r.x + 16f, r.y + 112f, mw - 32f, mh - 128f);
            float rowH = 26f;
            Rect cont = new(0f, 0f, view.width - 18f, Mathf.Max(view.height, Ledger.Count * rowH + 6f));
            bankScroll = GUI.BeginScrollView(view, bankScroll, cont);
            if (Ledger.Count == 0)
                GUI.Box(new Rect(0f, 0f, cont.width, 36f), "<size=11><color=#9AB0C4>No transactions yet — board passengers, load EPH parcels, or complete a job!</color></size>", panel);
            for (int i = 0; i < Ledger.Count; i++)
            {
                var tx = Ledger[i];
                bool credit = tx.amountKes >= 0;
                string col = credit ? "#42FF7A" : "#FF5544";
                string sign = credit ? "+" : "";
                string line = $"<size=11>{tx.clock}  <b>[{tx.category,-10}]</b>  {tx.note,-34}  <color={col}><b>{sign}KES {tx.amountKes:N0}</b></color>   <color=#9AB0C4>(Bal {tx.balanceAfter:N0})</color></size>";
                GUI.Box(new Rect(0f, i * rowH, cont.width, rowH - 2f), line, panel);
            }
            GUI.EndScrollView();
        }
    }
}
