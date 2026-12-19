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
    /// Until the host answers, a player who has accepted cannot change anything (they ask the host to reopen the offer first),
    /// so a trade is either finished on both sides or on neither. If anyone leaves the camp, or the camp closes, every open
    /// trade is cancelled and everything goes back.
    ///
    /// What this cannot cover: someone leaving in the instant between the host deciding and the other side
    /// hearing it. That needs real Steam to try.
    /// </summary>
    public sealed class TradeSync : IDisposable
    {
        public const float AskSeconds = 60f;
        private const string Prefix = "trade:";

        private sealed class Hub
        {
            public string Tid;
            public ulong A, B;
            public bool Started;
            public int RevA, RevB;
            public bool AccA, AccB;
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
        private int counter;
        // Makes ids differ between runs of the game, so an old finished trade's id is never reused.
        private readonly string stamp = (DateTime.UtcNow.Ticks / 10000 % 100000000).ToString("x");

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
        private int myRev, theirRev;
        private float askAge;

        /// <summary>Raised whenever anything the trade window shows changes.</summary>
        public event Action Changed;
        /// <summary>A short plain sentence for the player.</summary>
        public event Action<string> Notice;
        /// <summary>A trade just finished: save the profile now.</summary>
        public event Action Completed;
        /// <summary>The profile must be saved now: a trade was accepted, or (as host) decided, and a crash right after must not lose or double anything.</summary>
        public event Action SaveRequested;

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
            lobby = null;
            DropEverything("The camp closed.");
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

        public bool CanTrade => InCamp && session != null && Stage == TradeStage.None && !session.Trade.HasPending;

        // ---- Sending ----

        private void SendHost(string text)
        {
            if (lobby.IsHost) localMail.Enqueue("h" + LocalId + "|" + text);
            else lobby.SendTo(HostId, Prefix + text);
        }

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
                while (localMail.Count > 0)
                {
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
            switch (f[0])
            {
                case "ask": HubAsk(from, f); break;
                case "yes": if (HubFind(f, from, out var yes) && !yes.Started && from == yes.B) { yes.Started = true; SendMember(yes.A, $"started|{yes.Tid}|{yes.B}"); SendMember(yes.B, $"started|{yes.Tid}|{yes.A}"); } break;
                case "no": if (HubFind(f, from, out var no) && !no.Started && from == no.B) HubEnd(no, NameOf(from) + " said no."); break;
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

        private bool Busy(ulong id) { foreach (var t in hub.Values) if (t.Has(id)) return true; return false; }

        private void HubAsk(ulong from, string[] f)
        {
            if (f.Length < 2 || !ulong.TryParse(f[1], out ulong partner) || partner == from || !IsMember(partner))
            { SendMember(from, "refused|That player is not in the camp."); return; }
            if (Busy(from) || Busy(partner))
            { SendMember(from, "refused|" + (Busy(partner) ? NameOf(partner) + " is busy with another trade." : "You are already in a trade.")); return; }
            var trade = new Hub { Tid = $"{from}-{stamp}-{++counter}", A = from, B = partner };
            hub[trade.Tid] = trade;
            SendMember(from, $"asking|{trade.Tid}|{partner}");
            SendMember(partner, $"asked|{trade.Tid}|{from}");
        }

        private void HubOffer(ulong from, string[] f)
        {
            // offer|tid|rev|gold|items
            if (f.Length < 5 || !HubFind(f, from, out var trade) || !trade.Started || !int.TryParse(f[2], out int rev)) return;
            if (!TradeRules.TryParse(f[3] + "|" + f[4], out var offer)) return;
            bool isA = from == trade.A;
            if (rev <= (isA ? trade.RevA : trade.RevB)) return; // an old message, arriving late
            bool wasAccepted = isA ? trade.AccA : trade.AccB;
            if (isA) { trade.RevA = rev; trade.EmptyA = offer.IsEmpty; } else { trade.RevB = rev; trade.EmptyB = offer.IsEmpty; }
            trade.AccA = trade.AccB = false;
            SendMember(trade.Other(from), $"offered|{trade.Tid}|{from}|{rev}|{f[3]}|{f[4]}");
            if (wasAccepted) SendMember(from, $"open|{trade.Tid}");
        }

        private void HubAccept(ulong from, string[] f)
        {
            if (f.Length < 4 || !HubFind(f, from, out var trade) || !trade.Started) return;
            bool isA = from == trade.A;
            int mine = 0, theirs = 0;
            bool numbers = int.TryParse(f[2], out mine) && int.TryParse(f[3], out theirs);
            if (!numbers || mine != (isA ? trade.RevA : trade.RevB) || theirs != (isA ? trade.RevB : trade.RevA) || (trade.EmptyA && trade.EmptyB))
            { SendMember(from, $"stale|{trade.Tid}"); return; }
            if (isA) trade.AccA = true; else trade.AccB = true;
            SendMember(trade.Other(from), $"accepted|{trade.Tid}|{from}");
            if (!(trade.AccA && trade.AccB)) return;
            // Both have accepted these exact offers: the one decision, sent to both, and the trade is closed.
            hub.Remove(trade.Tid);
            // Written down and saved first: a player cut off before hearing "commit" asks this player how it ended.
            session.Trade.MarkFinished(trade.Tid);
            SaveRequested?.Invoke();
            SendMember(trade.A, $"commit|{trade.Tid}");
            SendMember(trade.B, $"commit|{trade.Tid}");
        }

        private void HubUnaccept(ulong from, string[] f)
        {
            if (!HubFind(f, from, out var trade) || !trade.Started) return;
            if (from == trade.A) trade.AccA = false; else trade.AccB = false;
            SendMember(from, $"open|{trade.Tid}");
            SendMember(trade.Other(from), $"unaccepted|{trade.Tid}|{from}");
        }

        // Ends a trade for both. The player who cancelled it is told so in the second person.
        private void HubEnd(Hub trade, string why, ulong canceller = 0)
        {
            hub.Remove(trade.Tid);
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
            switch (verb)
            {
                case "asking":
                    if (Stage == TradeStage.Asking && f.Length >= 3 && ulong.TryParse(f[2], out ulong asked) && asked == PartnerId) Tid = tid;
                    else SendHost("cancel|" + tid); // asked, then changed their mind before the host answered
                    break;
                case "asked":
                    if (f.Length < 3 || !ulong.TryParse(f[2], out ulong from)) return;
                    if (Stage != TradeStage.None || session == null || session.Trade.HasPending) { SendHost("no|" + tid); return; }
                    Stage = TradeStage.Asked; Tid = tid; PartnerId = from; PartnerName = NameOf(from); askAge = 0f;
                    Say($"{PartnerName} wants to trade with you.");
                    Changed?.Invoke();
                    break;
                case "started":
                    if (tid != Tid || (Stage != TradeStage.Asking && Stage != TradeStage.Asked)) { SendHost("cancel|" + tid); return; }
                    Stage = TradeStage.Open;
                    Mine = new TradeOffer(); Theirs = new TradeOffer(); myRev = theirRev = 0;
                    MyAccepted = TheirAccepted = TheirOfferBad = false;
                    Changed?.Invoke();
                    break;
                case "offered": ClientOffered(f); break;
                case "open": if (tid == Tid && Stage == TradeStage.Open) { OpenAgain(); } break;
                case "accepted": if (tid == Tid && Stage == TradeStage.Open) { TheirAccepted = true; Changed?.Invoke(); } break;
                case "unaccepted": if (tid == Tid && Stage == TradeStage.Open) { TheirAccepted = false; Changed?.Invoke(); } break;
                case "stale": if (tid == Tid && Stage == TradeStage.Open) { OpenAgain(); Say("The offer changed. Have another look."); } break;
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
            if (MyAccepted) { MyAccepted = false; ReleaseFee(); }
            Changed?.Invoke();
        }

        private void OpenAgain()
        {
            MyAccepted = false;
            TheirAccepted = false;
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
            Tid = ""; PartnerId = 0; PartnerName = "";
            Mine = new TradeOffer(); Theirs = new TradeOffer();
            MyAccepted = TheirAccepted = TheirOfferBad = false;
            Fee = 0; myRev = theirRev = 0; askAge = 0f;
            Changed?.Invoke();
        }

        private void Say(string text) => Notice?.Invoke(text);

        private void DropEverything(string why)
        {
            bool inTrade = Stage != TradeStage.None;
            bool decidedHere = inTrade && hub.ContainsKey(Tid);
            hub.Clear();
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
                    if (!IsMember(trade.A) || !IsMember(trade.B)) HubEnd(trade, NameOf(!IsMember(trade.A) ? trade.B : trade.A) + " is no longer in the trade.");
            AskHowItEnded();
            Pump();
        }

        /// <summary>Asks to hear no more of an old question.</summary>
        public void Tick(float deltaSeconds)
        {
            TickPending(deltaSeconds);
            if (Stage != TradeStage.Asking && Stage != TradeStage.Asked) return;
            askAge += deltaSeconds;
            if (askAge >= AskSeconds) Cancel();
        }

        // ---- A trade accepted, then the game quit ----

        /// <summary>How long a held trade waits for its host to say how it ended before everything goes back.</summary>
        public const double PendingGiveUpDays = 7;
        private const float PendingAskSeconds = 10f;
        private float pendingAge = PendingAskSeconds;

        private void TickPending(float deltaSeconds)
        {
            if (session == null || Stage != TradeStage.None || !session.Trade.HasPending) return;
            if ((DateTime.UtcNow - session.Trade.PendingSince).TotalDays >= PendingGiveUpDays)
            {
                session.Trade.ResolvePending(false);
                Say("A trade was never confirmed by its host, so your things are back in your bank.");
                Changed?.Invoke();
                return;
            }
            pendingAge += deltaSeconds;
            if (pendingAge >= PendingAskSeconds) AskHowItEnded();
        }

        /// <summary>Asks the player who decided the held trade (not necessarily the host now) how it ended, once they are in the camp.</summary>
        private void AskHowItEnded()
        {
            if (session == null || Stage != TradeStage.None || !session.Trade.HasPending || !InCamp) return;
            pendingAge = 0f;
            string who = session.Trade.PendingHost;
            if (who == LocalId.ToString()) { AnswerStatus(LocalId, session.Trade.PendingId, true); return; }
            if (ulong.TryParse(who, out ulong id) && IsMember(id)) lobby.SendTo(id, Prefix + "status|" + session.Trade.PendingId);
        }

        // Someone asks how a trade ended. Finished is only what this player wrote down when they decided it; a trade still
        // open here is ended first, so it can never finish after the answer "no".
        private void AnswerStatus(ulong from, string tid, bool toSelf = false)
        {
            if (session == null) return;
            bool finished = session.Trade.IsFinished(tid);
            if (!finished && hub.TryGetValue(tid, out var open) && open.Has(from)) HubEnd(open, "The trade could not be confirmed.");
            if (toSelf) Resolve(tid, finished);
            else lobby.SendTo(from, Prefix + $"settled|{tid}|{(finished ? 1 : 0)}");
            Pump();
        }

        private void Settled(ulong from, string text)
        {
            var f = text.Split('|');
            if (f.Length < 2 || session == null || !session.Trade.HasPending || session.Trade.PendingId != f[0]) return;
            if (from.ToString() != session.Trade.PendingHost || (Stage != TradeStage.None && Tid == f[0])) return; // only the one who decided it
            Resolve(f[0], f[1] == "1");
        }

        private void Resolve(string tid, bool happened)
        {
            if (session == null || !session.Trade.HasPending || session.Trade.PendingId != tid) return;
            session.Trade.ResolvePending(happened);
            Say(happened ? "Your trade finished while you were away. You have what you were given." : "Your trade did not finish. Your things are back in your bank.");
            if (happened) Completed?.Invoke();
            Changed?.Invoke();
        }

        // ---- What the player does ----

        /// <summary>Asks a campmate to trade.</summary>
        public bool Ask(ulong partnerId)
        {
            if (!CanTrade || !IsMember(partnerId) || partnerId == LocalId) return false;
            Stage = TradeStage.Asking; PartnerId = partnerId; PartnerName = NameOf(partnerId); Tid = ""; askAge = 0f;
            Changed?.Invoke();
            SendHost("ask|" + partnerId);
            Pump();
            return true;
        }

        /// <summary>Answers a request to trade.</summary>
        public void Reply(bool yes)
        {
            if (Stage != TradeStage.Asked) return;
            SendHost((yes ? "yes|" : "no|") + Tid);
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
            SendHost($"offer|{Tid}|{myRev}|{Mine}");
            Pump();
        }

        /// <summary>What accepting would need, in plain words, or null when the player can accept.</summary>
        public string WhyNotAccept()
        {
            if (Stage != TradeStage.Open || session == null) return "There is no trade.";
            if (MyAccepted) return "You have already accepted.";
            if (TheirOfferBad) return "Something in their offer cannot be read. Ask them to change it.";
            if (Mine.IsEmpty && Theirs.IsEmpty) return "Put something in the offer first.";
            long fee = TradeRules.Fee(Theirs.Items, database);
            long free = session.Inventory.Capacity - session.Inventory.UsedSlots;
            int fresh = 0;
            foreach (var id in Theirs.Items.Keys) if (session.Inventory.Count(id) == 0 && session.Trade.WaitingCount(id) == 0) fresh++;
            if (fresh > free) return $"Your bank is full. Make room for {fresh - free} more kind{(fresh - free == 1 ? "" : "s")} of item first.";
            if (fee > session.Gold) return $"You need {fee:N0} gold for the trading fee. You have {session.Gold:N0}.";
            return null;
        }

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
            session.Trade.SetPending(Tid, HostId.ToString(), Theirs.ToString());
            SaveRequested?.Invoke();
            Changed?.Invoke();
            SendHost($"accept|{Tid}|{myRev}|{theirRev}");
            Pump();
            return true;
        }

        /// <summary>Asks to change the offer again. It takes effect when the host says so.</summary>
        public void Unaccept()
        {
            if (Stage != TradeStage.Open || !MyAccepted) return;
            SendHost("unaccept|" + Tid);
            Pump();
        }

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
                    SendHost("cancel|" + Tid);
                    if (!MyAccepted) { Reset(); Say("You cancelled the trade. Your things are back in your bank."); }
                    break;
            }
            Pump();
        }

        /// <summary>True while the host has not yet answered a change from a player who accepted: nothing can be edited.</summary>
        public bool Locked => Stage == TradeStage.Open && MyAccepted;

        /// <summary>The gold the trade fee will take, shown before accepting.</summary>
        public long FeePreview => database == null ? 0 : TradeRules.Fee(Theirs.Items, database);
    }
}
