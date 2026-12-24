using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Online
{
    /// <summary>A trade that was accepted and then broke off: what was set aside is kept until it is known how the trade ended.</summary>
    public sealed partial class TradeSync
    {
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
    }
}
