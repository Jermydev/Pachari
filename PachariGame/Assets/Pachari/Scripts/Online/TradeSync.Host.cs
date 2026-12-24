using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Online
{
    /// <summary>The host as the referee: who trades with whom, what lies on the table, and that both sides get the same answer.</summary>
    public sealed partial class TradeSync
    {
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

        // The referee's books, only used while this player is the host.
        private readonly Dictionary<string, Hub> hub = new();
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
                case "cancel": if (HubFind(f, from, out var cancel)) HubEnd(cancel, NameOf(from) + " canceled the trade.", from); break;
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
                if (IsMember(id)) SendMember(id, $"ended|{trade.Tid}|{(id == canceller ? "You canceled the trade. Your things are back in your bank." : why)}");
        }
    }
}
