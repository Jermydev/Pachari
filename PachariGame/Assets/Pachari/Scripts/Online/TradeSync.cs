using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Online
{
    public enum TradeStage
    {
        None,
        /// <summary>The player asked someone to trade and is waiting for the answer.</summary>
        Asking,
        /// <summary>Someone asked the player to trade.</summary>
        Asked,
        /// <summary>Both are in the offer window.</summary>
        Open,
    }

    /// <summary>
    /// Trading between two campmates, over the lobby's text messages ("trade:verb|field|field").
    ///
    /// The camp host is the referee for every trade in the camp, and the only one anyone listens to: guests talk to the
    /// host, the host passes things on. Each side puts items and gold into its own offer (they move into the
    /// <see cref="TradeVault"/> at once, so they cannot be used twice). Every change to an offer bumps its revision, which
    /// cancels both acceptances. A player accepts one exact pair of revisions, and the fee is set aside then. When the host
    /// has both acceptances for the current revisions it sends "commit" to both, once, and each side finishes on its own and saves.
    ///
    /// One rule keeps both sides equal: a player who has accepted stays bound, with the goods held and saved, until the host
    /// says that this very acceptance is off ("open", "stale", a newer "offered") or how the trade ended. Every acceptance has
    /// a number, so an answer to an older one changes nothing. Every trade id names the host's profile, so only that profile
    /// says "it did not finish"; any other answers "I do not know", which changes nothing either. A player who was cut off asks
    /// again until they know. Only after <see cref="HeldWait.Days"/> days of play without an answer do the goods go back.
    ///
    /// A short break of the line can swallow a message while everyone stays in the camp. So a player's game says its last word
    /// again now and then until something new happens, and the host passes it on again. Hearing anything twice changes nothing.
    /// </summary>
    public sealed class TradeSync : IDisposable
    {
        public const float AskSeconds = 60f, SayAgainSeconds = 8f, AskedWaitsLonger = 5f;
        private const string Prefix = "trade:";

        private sealed class Hub
        {
            public string Tid;
            public ulong A, B;
            /// <summary>Each side's level in Alchemy when the trade began. It counts for the whole trade, so both games judge it alike.</summary>
            public int BrewsA = 1, BrewsB = 1;
            public bool Started;
            /// <summary>The other player has another request to answer first. This one waits in line, and they do not know of it yet.</summary>
            public bool Waiting;
            public int Place;
            public int RevA, RevB;
            public bool AccA, AccB;
            /// <summary>The number of each side's last acceptance, so an older one or its answer is never taken for it.</summary>
            public int NumA, NumB;
            public bool EmptyA = true, EmptyB = true;
            public ulong Other(ulong id) => id == A ? B : A;
            public bool Has(ulong id) => id == A || id == B;
        }

        private ILobbyService lobby;
        private GameSession session;
        private SkillDatabase database;
        private readonly Queue<string> localMail = new();
        private bool pumping;

        // The referee's books, only used while this player is the host.
        private readonly Dictionary<string, Hub> hub = new();
        // Who may not ask whom again yet, and until when on this game's own clock.
        private readonly Dictionary<(ulong asker, ulong asked), float> quietUntil = new();
        private float clock;

        // This player's own view of their trade.
        public TradeStage Stage { get; private set; }
        public string Tid { get; private set; } = "";
        public ulong PartnerId { get; private set; }
        public string PartnerName { get; private set; } = "";
        public TradeOffer Mine { get; private set; } = new();
        public TradeOffer Theirs { get; private set; } = new();
        public bool MyAccepted { get; private set; }
        public bool TheirAccepted { get; private set; }
        /// <summary>The other side's offer could not be read, or has an item that does not exist. It cannot be accepted.</summary>
        public bool TheirOfferBad { get; private set; }
        public long Fee { get; private set; }
        /// <summary>The level in Alchemy of both sides when the trade began: who cannot brew a strong potion has to pay for it.</summary>
        public int MyAlchemy { get; private set; } = 1;
        public int TheirAlchemy { get; private set; } = 1;
        private int myRev, theirRev, acceptance;
        private float askAge, takeBackAge = float.MaxValue;
        private string lastTid = ""; // the trade or request before this one
        private string lastWord = ""; // what the host was told last
        private float lastWordAge;

        /// <summary>Says whether this player has muted someone: their requests are turned down without a word.</summary>
        public Func<ulong, bool> IsMuted;
        /// <summary>The player's own date. Tests put their own in.</summary>
        public Func<DateTime> Now = () => DateTime.Now;

        /// <summary>Raised whenever anything the trade window shows changes.</summary>
        public event Action Changed;
        /// <summary>A short plain sentence for the player.</summary>
        public event Action<string> Notice;
        /// <summary>A trade just finished: save the profile now.</summary>
        public event Action Completed;
        /// <summary>The profile must be saved now: a trade was accepted, or (as host) decided, and a crash right after must not lose or double anything.</summary>
        public event Action SaveRequested;
        /// <summary>Saves and says whether that worked. Nothing is accepted or decided that could not be written down first.</summary>
        public Func<bool> SaveNow;
        /// <summary>Says why trading is closed for this camp; empty while it is open.</summary>
        public Func<string> WhyClosed;

        private bool SaveFirst()
        {
            if (SaveNow != null) return SaveNow();
            SaveRequested?.Invoke();
            return true;
        }

        private string ClosedReason => WhyClosed?.Invoke() ?? "";

        public TradeSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Unbind();
            lobby = service;
            if (lobby == null) return;
            lobby.Changed += OnLobbyChanged;
            lobby.MessageReceived += OnMessage;
            OnLobbyChanged();
        }

        public void Dispose()
        {
            SetSession(null, null);
            Unbind();
        }

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            DropEverything("The camp closed.");
            lobby = null;
        }

        /// <summary>Call before leaving the camp: the host tells everyone that the trades still open are off, so nobody's goods wait for it.</summary>
        public void BeforeLeaving()
        {
            if (InCamp && lobby.IsHost) DropEverything("The camp closed.");
        }

        /// <summary>The open profile and its database; null when none is open (any trade ends, giving things back).</summary>
        public void SetSession(GameSession value, SkillDatabase db)
        {
            if (session == value) return;
            DropEverything("The profile was closed.");
            session = value;
            database = db;
        }

        // ---- Who is here ----

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;
        private ulong LocalId { get { foreach (var m in lobby.Members) if (m.IsLocal) return m.Id; return 0; } }
        private ulong HostId { get { foreach (var m in lobby.Members) if (m.IsHost) return m.Id; return 0; } }
        private bool IsMember(ulong id) { if (lobby == null) return false; foreach (var m in lobby.Members) if (m.Id == id) return true; return false; }
        private string NameOf(ulong id) { if (lobby != null) foreach (var m in lobby.Members) if (m.Id == id) return m.Name; return "Someone"; }

        /// <summary>The campmates this player could trade with now.</summary>
        public List<LobbyMember> Campmates()
        {
            var list = new List<LobbyMember>();
            if (InCamp) foreach (var m in lobby.Members) if (!m.IsLocal) list.Add(m);
            return list;
        }

        public bool CanTrade => InCamp && session != null && Stage == TradeStage.None && session.Trade.HasRoomForTrade && ClosedReason.Length == 0 && !session.Raids.IsFighting;

        // ---- Sending ----

        private void SendHost(string text)
        {
            if (lobby.IsHost) localMail.Enqueue("h" + LocalId + "|" + text);
            else lobby.SendTo(HostId, Prefix + text);
        }

        // The same, and again every few seconds until the trade has moved on.
        private void Tell(string text)
        {
            lastWord = text;
            lastWordAge = 0f;
            SendHost(text);
        }

        private string MyOffer => $"offer|{Tid}|{myRev}|{Mine}";

        private void SendMember(ulong id, string text)
        {
            if (!lobby.IsHost) return; // only the host talks to members
            if (id == LocalId) localMail.Enqueue("c|" + text);
            else lobby.SendTo(id, Prefix + text);
        }

        // Local messages (the host talking to itself) are handled one at a time after the current action, never inside it.
        private void Pump()
        {
            if (pumping) return;
            pumping = true;
            try
            {
                while (true)
                {
                    if (localMail.Count == 0) MoveLine(); // what just happened may have made room for the next request
                    if (localMail.Count == 0) break;
                    string mail = localMail.Dequeue();
                    if (mail[0] == 'c') ClientReceive(mail.Substring(2));
                    else
                    {
                        int bar = mail.IndexOf('|');
                        HubReceive(ulong.Parse(mail.Substring(1, bar - 1)), mail.Substring(bar + 1));
                    }
                }
            }
            finally { pumping = false; }
        }

        private void OnMessage(ulong from, string text)
        {
            if (text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) || session == null || !InCamp) return;
            string body = text.Substring(Prefix.Length);
            // Asking how a trade ended, and the answer, go between any two members: the one who decided it may not be the camp's host now.
            if (body.StartsWith("status|", StringComparison.Ordinal)) { if (IsMember(from)) AnswerStatus(from, body.Substring(7)); }
            else if (body.StartsWith("settled|", StringComparison.Ordinal)) Settled(from, body.Substring(8));
            else if (lobby.IsHost) HubReceive(from, body);
            else if (from == HostId) ClientReceive(body); // only the host is believed
            Pump();
        }

        private static string[] Split(string text, int count) => text.Split(new[] { '|' }, count);

        // ================================ The host: referee ================================

        private void HubReceive(ulong from, string text)
        {
            if (!InCamp || !IsMember(from)) return;
            var f = Split(text, 5);
            // Someone still bound to a trade that is over here: they missed how it ended, so they are told again.
            if ((f[0] == "offer" || f[0] == "accept" || f[0] == "unaccept" || f[0] == "cancel") && f.Length >= 2 && !hub.ContainsKey(f[1])) { AnswerStatus(from, f[1]); return; }
            switch (f[0])
            {
                case "ask": HubAsk(from, f); break;
                case "yes":
                    if (!HubFind(f, from, out var yes) || from != yes.B) break;
                    if (!yes.Started) { yes.BrewsB = LevelIn(f, 2); HubStart(yes); }
                    else if (yes.RevB == 0) SendMember(from, Started(yes, from)); // they did not hear it
                    break;
                case "no":
                    if (HubFind(f, from, out var no) && from == no.B)
                        HubEnd(no, NameOf(from) + (no.Started ? " is no longer in the trade." : " cannot trade just now. Try again a little later."));
                    break;
                case "busy": if (HubFind(f, from, out var busy) && !busy.Started && from == busy.B) HubEnd(busy, NameOf(from) + (f.Length > 2 && f[2] == "fight" ? " is in a fight. Ask again later." : " cannot trade right now.")); break;
                case "offer": HubOffer(from, f); break;
                case "accept": HubAccept(from, f); break;
                case "unaccept": HubUnaccept(from, f); break;
                case "cancel": if (HubFind(f, from, out var cancel)) HubEnd(cancel, NameOf(from) + " cancelled the trade.", from); break;
            }
        }

        private bool HubFind(string[] f, ulong from, out Hub trade)
        {
            trade = null;
            return f.Length >= 2 && hub.TryGetValue(f[1], out trade) && trade.Has(from);
        }

        private void HubStart(Hub trade)
        {
            trade.Started = true;
            SendMember(trade.A, Started(trade, trade.A));
            SendMember(trade.B, Started(trade, trade.B));
        }

        // started|tid|partner|their level in Alchemy|yours
        private static string Started(Hub trade, ulong to) =>
            to == trade.A ? $"started|{trade.Tid}|{trade.B}|{trade.BrewsB}|{trade.BrewsA}" : $"started|{trade.Tid}|{trade.A}|{trade.BrewsA}|{trade.BrewsB}";

        private static int LevelIn(string[] f, int place) => f.Length > place && int.TryParse(f[place], out int level) ? Math.Clamp(level, 1, 99) : 1;

        private bool Busy(ulong id) { foreach (var t in hub.Values) if (t.Has(id)) return true; return false; }

        private void HubAsk(ulong from, string[] f)
        {
            if (f.Length < 2 || !ulong.TryParse(f[1], out ulong partner) || partner == from || !IsMember(partner))
            { SendMember(from, "refused|That player is not in the camp."); return; }
            if (ClosedReason.Length > 0) { SendMember(from, "refused|" + ClosedReason); return; }
            foreach (var old in new List<Hub>(hub.Values))
            {
                // Both asked each other in the same moment: that is a yes.
                if (!old.Started && !old.Waiting && old.A == partner && old.B == from)
                {
                    old.BrewsB = LevelIn(f, 2);
                    SendMember(from, $"asking|{old.Tid}|{partner}");
                    HubStart(old);
                    return;
                }
                // The same request again, because an answer may have been lost.
                if (old.A == from && old.B == partner && (!old.Started || old.RevA == 0))
                {
                    SendMember(from, $"asking|{old.Tid}|{partner}");
                    if (old.Started) SendMember(from, Started(old, from));
                    else if (!old.Waiting) SendMember(partner, $"asked|{old.Tid}|{from}");
                    return;
                }
                // Who asks has no trade in their own game. One that still stands here is from before that game died and came
                // back, sooner than anyone saw it go.
                if (old.Started ? old.Has(from) : old.A == from) HubEnd(old, NameOf(from) + " is no longer in the trade.");
            }
            // Only asked, nothing begun: this one waits in line. Someone in a trade is busy.
            if (Busy(from) || Trading(partner))
            { SendMember(from, "refused|" + (Trading(partner) ? NameOf(partner) + " is busy with another trade." : "You are already in a trade.")); return; }
            if (quietUntil.TryGetValue((from, partner), out float until) && clock < until)
            { SendMember(from, $"refused|You have just asked {NameOf(partner)}. Wait a little before asking again."); return; }
            var trade = new Hub { Tid = session.Trade.NewTradeId(), A = from, B = partner, BrewsA = LevelIn(f, 2), Waiting = Busy(partner), Place = ++lastPlace };
            hub[trade.Tid] = trade;
            SendMember(from, $"asking|{trade.Tid}|{partner}");
            if (!trade.Waiting) SendMember(partner, $"asked|{trade.Tid}|{from}");
        }

        private int lastPlace;
        private bool Trading(ulong id) { foreach (var t in hub.Values) if (t.Started && t.Has(id)) return true; return false; }

        // Requests that had to wait: the next one is asked when the one before came to nothing, and turned down when it became a trade.
        private void MoveLine()
        {
            if (hub.Count == 0 || !InCamp || !lobby.IsHost) return;
            List<Hub> line = null;
            foreach (var trade in hub.Values) if (trade.Waiting) (line ??= new List<Hub>()).Add(trade);
            if (line == null) return;
            line.Sort((a, b) => a.Place.CompareTo(b.Place));
            foreach (var next in line)
            {
                if (!hub.ContainsKey(next.Tid)) continue;
                if (Trading(next.B)) { HubEnd(next, NameOf(next.B) + " is busy with another trade."); continue; }
                bool first = true;
                foreach (var other in hub.Values) if (other != next && !other.Waiting && other.Has(next.B)) first = false;
                if (!first) continue;
                next.Waiting = false;
                SendMember(next.B, $"asked|{next.Tid}|{next.A}");
            }
        }

        private void HubOffer(ulong from, string[] f)
        {
            // offer|tid|rev|gold|items
            if (f.Length < 5 || !HubFind(f, from, out var trade) || !trade.Started || !int.TryParse(f[2], out int rev)) return;
            if (!TradeRules.TryParse(f[3] + "|" + f[4], out var offer)) return;
            bool isA = from == trade.A;
            if (rev < (isA ? trade.RevA : trade.RevB)) return; // an old message, arriving late
            if (rev == (isA ? trade.RevA : trade.RevB))
            {
                // Said again: the other one may have missed it, or that it is no longer accepted.
                SendMember(trade.Other(from), $"offered|{trade.Tid}|{from}|{rev}|{f[3]}|{f[4]}");
                if (!(isA ? trade.AccA : trade.AccB)) SendMember(trade.Other(from), $"unaccepted|{trade.Tid}|{from}");
                return;
            }
            bool wasAccepted = isA ? trade.AccA : trade.AccB;
            if (isA) { trade.RevA = rev; trade.EmptyA = offer.IsEmpty; } else { trade.RevB = rev; trade.EmptyB = offer.IsEmpty; }
            trade.AccA = trade.AccB = false;
            SendMember(trade.Other(from), $"offered|{trade.Tid}|{from}|{rev}|{f[3]}|{f[4]}");
            if (wasAccepted) SendMember(from, $"open|{trade.Tid}|{(isA ? trade.NumA : trade.NumB)}");
        }

        private void HubAccept(ulong from, string[] f)
        {
            // accept|tid|my revision|their revision|number
            if (f.Length < 5 || !HubFind(f, from, out var trade) || !trade.Started || !int.TryParse(f[4], out int number)) return;
            bool isA = from == trade.A;
            if (number < (isA ? trade.NumA : trade.NumB)) return;
            if (number == (isA ? trade.NumA : trade.NumB))
            {
                // The same one again: it counts already, or it is off and they have not heard that.
                if (isA ? trade.AccA : trade.AccB) SendMember(trade.Other(from), $"accepted|{trade.Tid}|{from}");
                else SendMember(from, $"open|{trade.Tid}|{number}");
                return;
            }
            if (isA) trade.NumA = number; else trade.NumB = number;
            int mine = 0, theirs = 0;
            bool numbers = int.TryParse(f[2], out mine) && int.TryParse(f[3], out theirs);
            if (!numbers || mine != (isA ? trade.RevA : trade.RevB) || theirs != (isA ? trade.RevB : trade.RevA) || (trade.EmptyA && trade.EmptyB))
            { SendMember(from, $"stale|{trade.Tid}|{number}"); return; }
            if (isA) trade.AccA = true; else trade.AccB = true;
            SendMember(trade.Other(from), $"accepted|{trade.Tid}|{from}");
            if (!(trade.AccA && trade.AccB)) return;
            // Both have accepted these exact offers: the one decision, sent to both, and the trade is closed.
            // Written down and saved first: a player cut off before hearing "commit" asks this player how it ended.
            session.Trade.MarkFinished(trade.Tid);
            if (!SaveFirst())
            {
                session.Trade.UnmarkFinished(trade.Tid);
                HubEnd(trade, "The host's game could not be saved, so the trade is off. Your things are back in your bank.");
                return;
            }
            hub.Remove(trade.Tid);
            SendMember(trade.A, $"commit|{trade.Tid}");
            SendMember(trade.B, $"commit|{trade.Tid}");
        }

        private void HubUnaccept(ulong from, string[] f)
        {
            // unaccept|tid|number
            if (f.Length < 3 || !HubFind(f, from, out var trade) || !trade.Started || !int.TryParse(f[2], out int number)) return;
            bool isA = from == trade.A;
            if (number < (isA ? trade.NumA : trade.NumB)) return; // about an older acceptance, which is off already
            // Higher than any seen: that acceptance never arrived, and must not count if it still does.
            if (isA) (trade.NumA, trade.AccA) = (number, false); else (trade.NumB, trade.AccB) = (number, false);
            SendMember(from, $"open|{trade.Tid}|{number}");
            SendMember(trade.Other(from), $"unaccepted|{trade.Tid}|{from}");
        }

        private const float AskAgainSeconds = 30f;

        // Ends a trade for both. The player who cancelled it is told so in the second person.
        private void HubEnd(Hub trade, string why, ulong canceller = 0)
        {
            hub.Remove(trade.Tid);
            // A request that came to nothing, whoever ended it: the same player is left in peace for a while.
            if (!trade.Started && !trade.Waiting) quietUntil[(trade.A, trade.B)] = clock + AskAgainSeconds;
            foreach (ulong id in new[] { trade.A, trade.B })
                if (IsMember(id)) SendMember(id, $"ended|{trade.Tid}|{(id == canceller ? "You cancelled the trade. Your things are back in your bank." : why)}");
        }

        // ================================ This player ================================

        private void ClientReceive(string text)
        {
            if (session == null) return;
            var f = Split(text, 6);
            string verb = f[0];
            if (verb == "refused") { if (Stage == TradeStage.Asking) { Reset(); Say(f.Length > 1 ? f[1] : "The trade could not start."); } return; }
            if (f.Length < 2) return;
            string tid = f[1];
            if ((verb == "offered" || verb == "accepted") && tid != Tid)
            {
                // This game died and came back before anyone saw it go: the other one still sits in front of the window.
                if (session.Trade.PendingId != tid && !IsAside(tid)) SendHost("cancel|" + tid);
                return;
            }
            switch (verb)
            {
                case "asking":
                    if (Stage == TradeStage.Asking && f.Length >= 3 && ulong.TryParse(f[2], out ulong asked) && asked == PartnerId) Tid = tid;
                    else if (tid != Tid) SendHost("cancel|" + tid); // asked, then changed their mind before the host answered
                    break;
                case "asked":
                    if (f.Length < 3 || !ulong.TryParse(f[2], out ulong from) || tid == Tid) return;
                    if (tid == lastTid || IsMuted?.Invoke(from) == true) { SendHost("no|" + tid); return; } // turned down before
                    if (Stage != TradeStage.None || !session.Trade.HasRoomForTrade || ClosedReason.Length > 0) { SendHost("busy|" + tid); return; }
                    if (session.Raids.IsFighting)
                    {
                        // Nothing opens over a raid: just a line, and the other player is told why.
                        SendHost($"busy|{tid}|fight");
                        Say($"{NameOf(from)} would like to trade with you after the fight.");
                        return;
                    }
                    session.Trade.SetAside(); // before anything here could give its goods back
                    Stage = TradeStage.Asked; Tid = tid; PartnerId = from; PartnerName = NameOf(from); askAge = 0f;
                    Say($"{PartnerName} wants to trade with you.");
                    Changed?.Invoke();
                    break;
                case "started":
                    if (tid == Tid && Stage == TradeStage.Open) return;
                    if (tid != Tid || (Stage != TradeStage.Asking && Stage != TradeStage.Asked)) { SendHost("cancel|" + tid); return; }
                    Stage = TradeStage.Open;
                    Mine = new TradeOffer(); Theirs = new TradeOffer(); myRev = theirRev = acceptance = 0;
                    (TheirAlchemy, MyAlchemy) = (LevelIn(f, 3), LevelIn(f, 4));
                    MyAccepted = TheirAccepted = TheirOfferBad = false;
                    lastWord = MyOffer;
                    lastWordAge = 0f;
                    Changed?.Invoke();
                    break;
                case "offered": ClientOffered(f); break;
                case "open": if (IsMyAcceptance(f)) OpenAgain(); break;
                case "accepted": if (Stage == TradeStage.Open && !TheirAccepted) { TheirAccepted = true; Changed?.Invoke(); } break;
                case "unaccepted": if (tid == Tid && Stage == TradeStage.Open && TheirAccepted) { TheirAccepted = false; Changed?.Invoke(); } break;
                case "stale": if (IsMyAcceptance(f)) { OpenAgain(); Say("The offer changed. Have another look."); } break;
                case "commit": if (tid == Tid && Stage == TradeStage.Open && MyAccepted) Finish(); break;
                case "ended": if (tid == Tid && Stage != TradeStage.None) { Reset(); Say(f.Length > 2 ? f[2] : "The trade ended."); } break;
            }
        }

        private void ClientOffered(string[] f)
        {
            // offered|tid|from|rev|gold|items
            if (f.Length < 6 || f[1] != Tid || Stage != TradeStage.Open || !ulong.TryParse(f[2], out ulong from) || from != PartnerId || !int.TryParse(f[3], out int rev)) return;
            if (rev <= theirRev) return;
            theirRev = rev;
            TheirOfferBad = !(TradeRules.TryParse(f[4] + "|" + f[5], out var offer) && TradeRules.AllItemsExist(offer, database));
            Theirs = TheirOfferBad ? new TradeOffer() : offer;
            TheirAccepted = false;
            // Anything I accepted was for the offer that has just gone.
            if (MyAccepted) OpenAgain(); else Changed?.Invoke();
        }

        // open|tid|number, stale|tid|number: only about the acceptance that stands now.
        private bool IsMyAcceptance(string[] f) =>
            Stage == TradeStage.Open && f[1] == Tid && MyAccepted && f.Length >= 3 && int.TryParse(f[2], out int number) && number == acceptance;

        private void OpenAgain()
        {
            MyAccepted = false;
            lastWord = MyOffer;
            ReleaseFee();
            Changed?.Invoke();
        }

        private void ReleaseFee()
        {
            if (session == null) return;
            session.Trade.SetFee(0);
            session.Trade.ClearPending();
            Fee = 0;
        }

        private void Finish()
        {
            string partner = PartnerName;
            var theirs = Theirs;
            long paid = session.Trade.Complete(theirs);
            Reset(false);
            Say(theirs.IsEmpty ? $"Trade with {partner} finished." : $"Trade with {partner} finished. The fee was {paid:N0} gold.");
            Completed?.Invoke();
        }

        /// <summary>Back to no trade; the vault's things go back unless the trade just finished.</summary>
        private void Reset(bool giveBack = true)
        {
            if (giveBack && session != null) session.Trade.ReturnAll();
            Stage = TradeStage.None;
            if (Tid.Length > 0) lastTid = Tid;
            Tid = ""; PartnerId = 0; PartnerName = "";
            Mine = new TradeOffer(); Theirs = new TradeOffer();
            MyAccepted = TheirAccepted = TheirOfferBad = false;
            Fee = 0; myRev = theirRev = acceptance = 0; askAge = 0f;
            lastWord = "";
            Changed?.Invoke();
        }

        private void Say(string text) => Notice?.Invoke(text);

        private void DropEverything(string why)
        {
            bool inTrade = Stage != TradeStage.None;
            bool decidedHere = inTrade && hub.ContainsKey(Tid);
            // As the host: none of these can finish any more. Whoever is still there need not wait to find out.
            if (InCamp && lobby.IsHost)
                foreach (var trade in hub.Values)
                    foreach (ulong id in new[] { trade.A, trade.B })
                        if (id != LocalId && IsMember(id)) lobby.SendTo(id, Prefix + $"ended|{trade.Tid}|The host closed the camp, so the trade is off. Your things are back in your bank.");
            hub.Clear();
            quietUntil.Clear();
            localMail.Clear();
            if (inTrade) Leave(why, decidedHere);
        }
        /// <summary>
        /// The trade cannot go on (the camp closed, the partner left, the profile closed). Before accepting, everything goes back.
        /// After accepting, the host may already have decided it finished, so the goods stay held until the one who decided says so.
        /// </summary>
        private void Leave(string why) => Leave(why, hub.ContainsKey(Tid));

        // When this player is the one who decides (the trade is in their own books, so it has not been committed), nothing more can happen to it.
        private void Leave(string why, bool decidedHere)
        {
            if (!decidedHere && Stage == TradeStage.Open && MyAccepted && session != null && session.Trade.HasPending)
            {
                Reset(false);
                Say(why + " What you offered is held until the host says whether the trade finished.");
                return;
            }
            Reset();
            Say(why + " Your things are back in your bank.");
        }
        
        private void OnLobbyChanged()
        {
            if (!InCamp) { DropEverything("The camp closed."); return; }
            if (Stage != TradeStage.None && !IsMember(PartnerId)) Leave($"{PartnerName} left the camp.");
            if (lobby.IsHost)
                foreach (var trade in new List<Hub>(hub.Values))
                    // No name: whoever is gone has none here any more.
                    if (!IsMember(trade.A) || !IsMember(trade.B)) HubEnd(trade, "The other player left the camp, so the trade is off.");
            AskHowItEnded();
            Pump();
        }

        /// <summary>Time passes: held goods, and a question nobody answered.</summary>
        public void Tick(float deltaSeconds)
        {
            clock += deltaSeconds;
            takeBackAge += deltaSeconds;
            TickPending(deltaSeconds);
            TickAside(deltaSeconds);
            if (lastWord.Length > 0 && (lastWordAge += deltaSeconds) >= SayAgainSeconds && InCamp)
            {
                lastWordAge = 0f;
                SendHost(lastWord);
                Pump();
            }
            if (Stage != TradeStage.Asking && Stage != TradeStage.Asked) return;
            askAge += deltaSeconds;
            // Who was asked waits a little longer, so the one who asked ends it and knows why.
            if (askAge < AskSeconds + (Stage == TradeStage.Asked ? AskedWaitsLonger : 0f)) return;
            string silent = Stage == TradeStage.Asking ? PartnerName : "";
            Cancel();
            // They may never have seen it: a request waits in line behind another one they have to answer.
            if (silent.Length > 0) Say($"No answer from {silent}. They may be busy.");
        }

        // ---- A trade accepted, then the game quit ----

        private const float PendingAskSeconds = 10f;
        private float pendingAge = PendingAskSeconds;

        private bool IsAside(string tid)
        {
            foreach (var held in session.Trade.Aside) if (held.id == tid) return true;
            return false;
        }

        // The same for trades that were set aside for newer ones. These are settled at any time, also during another trade.
        private float asideAge = PendingAskSeconds;
        private void TickAside(float deltaSeconds)
        {
            if (session == null || session.Trade.Aside.Count == 0) return;
            asideAge += deltaSeconds;
            bool ask = asideAge >= PendingAskSeconds;
            if (ask) asideAge = 0f;
            foreach (var held in new List<HeldTrade>(session.Trade.Aside))
            {
                if (session.Trade.DecidedHere(held.id) && !hub.ContainsKey(held.id) && session.Trade.OutcomeOf(held.id) is var own && own != TradeOutcome.Unknown)
                {
                    ResolveAside(held, own == TradeOutcome.Finished);
                    continue;
                }
                if (held.wait.Tick(deltaSeconds, Now())) Changed?.Invoke();
                if (held.wait.IsOver)
                {
                    session.Trade.ResolveAside(held.id, false);
                    Say(NeverSaid(held.hostName));
                    SaveRequested?.Invoke();
                    Changed?.Invoke();
                }
                else if (ask && InCamp && ClosedReason.Length == 0 && ulong.TryParse(held.host, out ulong id) && id != LocalId && IsMember(id))
                    lobby.SendTo(id, Prefix + "status|" + held.id);
            }
        }

        private void ResolveAside(HeldTrade held, bool happened)
        {
            if (!session.Trade.ResolveAside(held.id, happened)) return;
            string with = string.IsNullOrEmpty(held.partner) ? "An earlier trade" : $"Your earlier trade with {held.partner}";
            Say(happened ? with + " did finish. You have what you were given." : with + " did not finish. Your things are back in your bank.");
            if (happened) Completed?.Invoke(); else SaveRequested?.Invoke();
            Changed?.Invoke();
        }

        private static string NeverSaid(string host) =>
            $"{(string.IsNullOrEmpty(host) ? "The host" : host)} never said how your trade ended, so your things are back in your bank.";

        private void TickPending(float deltaSeconds)
        {
            if (session == null || Stage != TradeStage.None || !session.Trade.HasPending || SettleOwn()) return;
            if (session.Trade.PendingWait.Tick(deltaSeconds, Now())) Changed?.Invoke();
            if (session.Trade.PendingWait.IsOver)
            {
                string host = session.Trade.PendingHostName;
                session.Trade.ResolvePending(false);
                Say(NeverSaid(host));
                SaveRequested?.Invoke();
                Changed?.Invoke();
                return;
            }
            pendingAge += deltaSeconds;
            if (pendingAge >= PendingAskSeconds) AskHowItEnded();
        }

        /// <summary>A held trade this player decided themselves is settled from their own list, also when they are alone.</summary>
        private bool SettleOwn()
        {
            string tid = session.Trade.PendingId;
            if (!session.Trade.DecidedHere(tid) || hub.ContainsKey(tid)) return false;
            var outcome = session.Trade.OutcomeOf(tid);
            if (outcome == TradeOutcome.Unknown) return false;
            Resolve(tid, outcome == TradeOutcome.Finished);
            return true;
        }

        /// <summary>What is held since a trade whose end the player has not heard, for whom and for how long; empty when nothing is.</summary>
        public string HeldText
        {
            get
            {
                if (session == null) return "";
                var vault = session.Trade;
                var lines = new List<string>();
                if (Stage == TradeStage.None && vault.HasPending)
                    lines.Add(HeldLine(vault.OfferedItems, vault.OfferedGold + vault.FeeGold, vault.PendingHostName, vault.PendingPartner, vault.PendingWait.DaysLeft));
                foreach (var h in vault.Aside)
                {
                    var items = new Dictionary<string, long>();
                    foreach (var item in h.items) items[item.id] = item.count;
                    lines.Add(HeldLine(items, h.gold + h.fee, h.hostName, h.partner, h.wait.DaysLeft));
                }
                if (Stage == TradeStage.None && !vault.HasRoomForTrade) lines.Add("Too many of your trades were cut off. You cannot start another one until one of them is settled.");
                return string.Join("\n", lines);
            }
        }

        private string HeldLine(IReadOnlyDictionary<string, long> items, long gold, string host, string partner, int days)
        {
            var held = new List<string>();
            foreach (var pair in items) held.Add($"{pair.Value:N0} {database?.FindItem(pair.Key)?.DisplayName ?? pair.Key}");
            if (gold > 0) held.Add($"{gold:N0} gold");
            if (string.IsNullOrEmpty(host)) host = "the host";
            return $"Held from your trade{(string.IsNullOrEmpty(partner) ? "" : " with " + partner)}: {(held.Count == 0 ? "nothing of yours" : string.Join(", ", held))}. " +
                $"It was cut off, and only {host} knows if it finished. Meet {host} in a camp again, on the profile they had then, to settle it. " +
                $"Otherwise your things come back after {days} more day{(days == 1 ? "" : "s")} of play.";
        }

        /// <summary>Asks the player who decided the held trade (not necessarily the host now) how it ended, once they are in the camp.</summary>
        private void AskHowItEnded()
        {
            if (session == null || Stage != TradeStage.None || !session.Trade.HasPending || !InCamp) return;
            if (SettleOwn()) return;
            if (ClosedReason.Length > 0) return; // an older game may answer "no" where it should say it does not know
            pendingAge = 0f;
            if (ulong.TryParse(session.Trade.PendingHost, out ulong id) && id != LocalId && IsMember(id)) lobby.SendTo(id, Prefix + "status|" + session.Trade.PendingId);
        }

        // Someone asks how a trade ended. Finished is only what this player wrote down when they decided it; a trade still
        // open here is ended first, so it can never finish after the answer "no". A trade of another profile, or too old to
        // remember, gets a "?", and the other keeps waiting.
        private void AnswerStatus(ulong from, string tid)
        {
            if (session == null || (from != LocalId && ClosedReason.Length > 0)) return; // they ask again
            if (hub.TryGetValue(tid, out var open))
            {
                if (!open.Has(from)) return;
                HubEnd(open, "The trade could not be confirmed.");
            }
            string word = session.Trade.OutcomeOf(tid) switch { TradeOutcome.Finished => "1", TradeOutcome.DidNotFinish => "0", _ => "?" };
            if (from == LocalId) Settled(from, $"{tid}|{word}");
            else lobby.SendTo(from, Prefix + $"settled|{tid}|{word}");
            Pump();
        }

        private void Settled(ulong from, string text)
        {
            var f = text.Split('|');
            if (f.Length < 2 || session == null) return;
            foreach (var held in session.Trade.Aside)
                if (held.id == f[0])
                {
                    if (from.ToString() == held.host && (f[1] == "1" || f[1] == "0")) ResolveAside(held, f[1] == "1");
                    return;
                }
            if (!session.Trade.HasPending && Stage == TradeStage.Open && Tid == f[0] && from == HostId && f[1] != "1")
            {
                // Over, and the word of it got lost. Nothing was accepted here, so everything goes back.
                Reset();
                Say("The trade is off. Your things are back in your bank.");
                return;
            }
            if (!session.Trade.HasPending || session.Trade.PendingId != f[0]) return;
            if (from.ToString() != session.Trade.PendingHost || (f[1] != "1" && f[1] != "0")) return; // only the one who decided it, and only if they know
            bool happened = f[1] == "1";
            if (Stage == TradeStage.None) Resolve(f[0], happened);
            else if (Tid != f[0]) return;
            else if (happened) Finish(); // still in the window: the "commit" got lost
            else { Reset(); Say("The trade is off. Your things are back in your bank."); }
        }

        private void Resolve(string tid, bool happened)
        {
            if (session == null || !session.Trade.HasPending || session.Trade.PendingId != tid) return;
            session.Trade.ResolvePending(happened);
            Say(happened ? "Your trade finished while you were away. You have what you were given." : "Your trade did not finish. Your things are back in your bank.");
            if (happened) Completed?.Invoke(); else SaveRequested?.Invoke();
            Changed?.Invoke();
        }

        // ---- What the player does ----

        /// <summary>Asks a campmate to trade.</summary>
        public bool Ask(ulong partnerId)
        {
            if (!CanTrade || !IsMember(partnerId) || partnerId == LocalId || !session.Trade.SetAside()) return false;
            Stage = TradeStage.Asking; PartnerId = partnerId; PartnerName = NameOf(partnerId); Tid = ""; askAge = 0f;
            Changed?.Invoke();
            Tell($"ask|{partnerId}|{session.Skills.GetLevel(Cauldrons.SkillId)}");
            Pump();
            return true;
        }

        /// <summary>Answers a request to trade.</summary>
        public void Reply(bool yes)
        {
            if (Stage != TradeStage.Asked) return;
            if (yes) Tell($"yes|{Tid}|{session.Skills.GetLevel(Cauldrons.SkillId)}"); else SendHost("no|" + Tid);
            if (!yes) Reset();
            Pump();
        }

        /// <summary>
        /// Puts exactly this many of an item in the offer (0 takes it out). False, with a plain reason through
        /// <see cref="Notice"/>, if it cannot be done.
        /// </summary>
        public bool SetItem(string itemId, long count)
        {
            if (!CanEdit()) return false;
            var item = database?.FindItem(itemId);
            if (item == null || count < 0) return false;
            if (count > TradeRules.MaxCount) { Say("That is too many to put in one trade."); return false; }
            if (count > 0 && TradeRules.IsItemLocked(session, itemId)) { Say(TradeRules.LockedMessage(item.DisplayName)); return false; }
            if (count > 0 && !Mine.Items.ContainsKey(itemId) && Mine.Items.Count >= TradeRules.MaxStacks) { Say($"A trade holds up to {TradeRules.MaxStacks} different items."); return false; }
            if (count > session.Trade.OfferedCount(itemId) + session.Inventory.Count(itemId)) { Say($"You do not have that many {item.DisplayName}."); return false; }
            if (!session.Trade.SetItem(itemId, count)) return false;
            if (count == 0) Mine.Items.Remove(itemId); else Mine.Items[itemId] = count;
            OfferChanged();
            return true;
        }

        /// <summary>Puts exactly this much gold in the offer.</summary>
        public bool SetGold(long gold)
        {
            if (!CanEdit() || gold < 0) return false;
            if (gold > TradeRules.MaxGold || gold > session.Trade.OfferedGold + session.Gold) { Say("You do not have that much gold."); return false; }
            if (!session.Trade.SetGold(gold)) return false;
            Mine.Gold = gold;
            OfferChanged();
            return true;
        }

        private bool CanEdit()
        {
            if (Stage != TradeStage.Open || session == null || !InCamp) return false;
            if (MyAccepted) { Say("Take back your acceptance before changing the offer."); return false; }
            return true;
        }

        private void OfferChanged()
        {
            myRev++;
            TheirAccepted = false;
            Changed?.Invoke();
            Tell(MyOffer);
            Pump();
        }

        /// <summary>What accepting would need, in plain words, or null when the player can accept.</summary>
        public string WhyNotAccept()
        {
            if (Stage != TradeStage.Open || session == null) return "There is no trade.";
            if (MyAccepted) return "You have already accepted.";
            if (TheirOfferBad) return "Something in their offer cannot be read. Ask them to change it.";
            if (Mine.IsEmpty && Theirs.IsEmpty) return "Put something in the offer first.";
            if (MissingGold > 0) return $"You cannot brew {TradeRules.BrewersPotions(Theirs, MyAlchemy, database)} yet, so {PartnerName} cannot give them away. Pay at least {Mine.Gold + MissingGold:N0} gold for them.";
            if (TheirMissingGold > 0) return $"{PartnerName} cannot brew {TradeRules.BrewersPotions(Mine, TheirAlchemy, database)} yet and pays you at least {Theirs.Gold + TheirMissingGold:N0} gold for them.";
            long fee = TradeRules.Fee(Theirs.Items, database);
            long free = Math.Max(0, session.Inventory.Capacity - session.Inventory.UsedSlots);
            int fresh = 0;
            foreach (var id in Theirs.Items.Keys) if (session.Inventory.Count(id) == 0 && session.Trade.WaitingCount(id) == 0) fresh++;
            if (fresh > free) return $"Your bank is full. Make room for {fresh - free} more kind{(fresh - free == 1 ? "" : "s")} of item first.";
            if (fee > session.Gold) return $"You need {fee:N0} gold for the trading fee. You have {session.Gold:N0}.";
            return null;
        }

        /// <summary>The gold this player still has to add for strong potions they could not brew; 0 when nothing is missing.</summary>
        public long MissingGold => Stage != TradeStage.Open || database == null ? 0 : TradeRules.MissingGold(Mine, MyAlchemy, Theirs, TheirAlchemy, database);
        private long TheirMissingGold => Stage != TradeStage.Open || database == null ? 0 : TradeRules.MissingGold(Theirs, TheirAlchemy, Mine, MyAlchemy, database);

        /// <summary>Puts the least gold for the strong potions into this player's offer.</summary>
        public bool PayLeast() => MissingGold is > 0 and var missing && SetGold(Mine.Gold + missing);

        /// <summary>Accepts the offers as they are now. The fee is set aside until the trade ends one way or the other.</summary>
        public bool Accept()
        {
            string why = WhyNotAccept();
            if (why != null) { if (Stage == TradeStage.Open && !MyAccepted) Say(why); return false; }
            long fee = TradeRules.Fee(Theirs.Items, database);
            if (!session.Trade.SetFee(fee)) { Say($"You need {fee:N0} gold for the trading fee."); return false; }
            Fee = fee;
            MyAccepted = true;
            // From here, quitting must not hand the goods back: the other side may be given them in the next moment.
            session.Trade.SetPending(Tid, HostId.ToString(), Theirs.ToString(), NameOf(HostId), PartnerName);
            acceptance++;
            takeBackAge = float.MaxValue;
            if (!SaveFirst())
            {
                // Not on the disk as held: if the game died now, the goods would be back here and with the other player too.
                OpenAgain();
                Say("Your game could not be saved, so nothing was accepted. Check that your disk is not full.");
                return false;
            }
            Changed?.Invoke();
            Tell($"accept|{Tid}|{myRev}|{theirRev}|{acceptance}");
            Pump();
            return true;
        }

        /// <summary>Asks to change the offer again. It takes effect when the host says so.</summary>
        public void Unaccept()
        {
            if (Stage != TradeStage.Open || !MyAccepted || takeBackAge < TakeBackAgainSeconds) return;
            takeBackAge = 0f;
            Tell($"unaccept|{Tid}|{acceptance}");
            Pump();
        }

        private const float TakeBackAgainSeconds = 5f; // one is enough, unless it got lost

        /// <summary>Leaves the trade. Before accepting that is at once; after, when the host has answered.</summary>
        public void Cancel()
        {
            switch (Stage)
            {
                case TradeStage.Asking:
                    if (Tid.Length > 0) SendHost("cancel|" + Tid);
                    Reset();
                    break;
                case TradeStage.Asked:
                    SendHost("no|" + Tid);
                    Reset();
                    break;
                case TradeStage.Open:
                    Tell("cancel|" + Tid);
                    if (!MyAccepted) { Reset(); Say("You cancelled the trade. Your things are back in your bank."); }
                    break;
            }
            Pump();
        }

        /// <summary>True while the host has not yet answered a change from a player who accepted: nothing can be edited.</summary>
        public bool Locked => Stage == TradeStage.Open && MyAccepted;

        /// <summary>The gold the trade fee will take, shown before accepting.</summary>
        public long FeePreview => database == null ? 0 : TradeRules.Fee(Theirs.Items, database);
        /// <summary>The fee the other player would pay for what this one gives.</summary>
        public long TheirFeePreview => database == null ? 0 : TradeRules.Fee(Mine.Items, database);
    }
}
