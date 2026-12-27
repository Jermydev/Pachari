using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Online
{
    /// <summary>
    /// Carries the camp request board between the players ("req:verb|field|field"). Everyone tells the others what they ask
    /// for, with the name of their profile, when it changes and now and then. A gift goes straight to the one who asked (see
    /// CampRequests): "give" asks how many they will take, "ok" says it, "yours" hands them over, "took" says they are in the
    /// bank, and "done" ends it. What gets no answer is sent again while that profile is here. Nobody else has a say, so the
    /// host leaving changes nothing about a gift.
    /// Games that do not know these messages ignore them, and a list with another number at the front is not understood.
    /// </summary>
    public sealed class RequestSync : IDisposable
    {
        public const float RepeatSeconds = 15f, SendAgainSeconds = 5f, ThanksAfterSeconds = 1.5f;
        private const float OnTheirWaySeconds = 10f;
        private const string Prefix = "req:", Edition = "3";

        private sealed class Friend
        {
            public string Profile = "";
            public List<CampRequest> Requests = new();
            public readonly HashSet<string> Seen = new();
        }

        private sealed class Thanks { public ulong Giver; public string Name, Item; public int Count; public float Age; }

        private ILobbyService lobby;
        private CampRequests board;
        private string profile = "";
        private SkillDatabase database;
        private readonly Dictionary<ulong, Friend> friends = new();
        private readonly List<Thanks> thanks = new();
        private readonly Dictionary<ulong, float> lastThanks = new();
        // Gifts this player has said yes to and that are not here yet, so two friends who give at once do not give too much.
        private readonly Dictionary<string, (string request, int count, float until)> coming = new();
        private float untilRepeat = RepeatSeconds, clock;
        private bool unsent;

        public Func<ulong, bool> IsMuted;
        /// <summary>What the others ask for changed.</summary>
        public event Action Changed;
        /// <summary>A friend asks for something new.</summary>
        public event Action<string, IReadOnlyList<CampRequest>> Asked;
        /// <summary>A friend's gift arrived: who gave it, the item and how many.</summary>
        public event Action<string, string, int> Got;
        /// <summary>Somebody thanks somebody: who says it, and the words, for the camp chat.</summary>
        public event Action<ulong, string> Thanked;

        public RequestSync(ILobbyService lobby) => Bind(lobby);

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
            Forget();
        }

        private void Forget()
        {
            thanks.Clear();
            lastThanks.Clear();
            coming.Clear();
            if (friends.Count == 0) return;
            friends.Clear();
            Changed?.Invoke();
        }

        /// <summary>The open profile; null when none is open.</summary>
        public void SetSession(GameSession session, SkillDatabase db)
        {
            if (board == session?.Requests) return;
            if (board != null)
            {
                TickThanks(ThanksAfterSeconds); // the friend is still thanked
                board.Changed -= OnBoardChanged;
            }
            coming.Clear();
            board = session?.Requests;
            profile = session?.ProfileId ?? "";
            database = db;
            if (board == null) return;
            board.Changed += OnBoardChanged;
            unsent = true;
        }

        private void OnBoardChanged() => unsent = true;

        /// <summary>Somebody else is in the camp now.</summary>
        public bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;
        private string NameOf(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return m.Name; return "Someone"; }
        private bool IsMember(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return true; return false; }

        /// <summary>What the friends who are here ask for, without muted players.</summary>
        public IEnumerable<(ulong id, string name, CampRequest request)> Open()
        {
            if (!InCamp) yield break;
            foreach (var member in lobby.Members)
                if (!member.IsLocal && friends.TryGetValue(member.Id, out var friend) && IsMuted?.Invoke(member.Id) != true)
                    foreach (var request in friend.Requests) yield return (member.Id, member.Name, request);
        }

        private void OnLobbyChanged()
        {
            if (!InCamp) { Forget(); return; }
            bool changed = false;
            foreach (ulong id in friends.Keys.ToList()) if (!IsMember(id)) changed |= friends.Remove(id);
            foreach (var member in lobby.Members)
                if (!member.IsLocal && !friends.ContainsKey(member.Id)) { friends[member.Id] = new Friend(); changed = true; }
            if (!changed) return;
            unsent = true;
            Changed?.Invoke();
        }

        public void Tick(float deltaSeconds)
        {
            clock += deltaSeconds;
            if (board == null) return;
            TickThanks(deltaSeconds);
            if (InCamp && ((untilRepeat -= deltaSeconds) <= 0f || unsent))
            {
                untilRepeat = RepeatSeconds;
                unsent = false;
                lobby.SendToAll($"{Prefix}list|{Edition}|{profile}|{Describe(board.Own)}");
            }
            for (int i = board.Held.Count - 1; i >= 0; i--)
            {
                var gift = board.Held[i];
                ulong asker = Here(gift.asker);
                if (asker == 0) { gift.sinceSent = float.MaxValue; board.Wait(gift, deltaSeconds); continue; }
                if ((gift.sinceSent += deltaSeconds) < SendAgainSeconds) continue;
                Send(asker, gift);
            }
        }

        private void Send(ulong asker, CampHeldGift gift)
        {
            gift.sinceSent = 0f;
            lobby.SendTo(asker, $"{Prefix}{(gift.sure ? "yours" : "give")}|{gift.id}|{gift.asker}|{gift.request}|{gift.item}|{gift.count}");
        }

        // The player who has this profile open now; 0 when nobody has.
        private ulong Here(string askerProfile)
        {
            if (InCamp && !string.IsNullOrEmpty(askerProfile)) foreach (var pair in friends) if (pair.Value.Profile == askerProfile) return pair.Key;
            return 0;
        }

        /// <summary>Whether this held gift waits for a friend who is not in the camp now.</summary>
        public bool IsWaiting(CampHeldGift gift) => Here(gift.asker) == 0;

        /// <summary>Gives this many (or as many as there are) for a friend's request.</summary>
        public bool Give(ulong friendId, string requestId, int count)
        {
            if (board == null || !InCamp || !friends.TryGetValue(friendId, out var friend) || friend.Profile.Length == 0) return false;
            var request = friend.Requests.Find(r => r.id == requestId);
            return request != null && board.Give(friend.Profile, NameOf(friendId), request, count) != null; // the next Tick sends it
        }

        // ---- The list as text: "id*item*want*got,..." ----

        public static string Describe(IEnumerable<CampRequest> requests)
        {
            var text = new StringBuilder();
            foreach (var r in requests)
            {
                if (text.Length > 0) text.Append(',');
                text.Append(r.id).Append('*').Append(r.item).Append('*').Append(r.want).Append('*').Append(r.got);
            }
            return text.ToString();
        }

        /// <summary>Reads a friend's list. Anything that is no real wish is left out, and there are never more than three.</summary>
        public static List<CampRequest> Parse(string text, SkillDatabase database)
        {
            var list = new List<CampRequest>();
            if (string.IsNullOrEmpty(text) || text.Length > 1000) return list;
            foreach (string part in text.Split(','))
            {
                var f = part.Split('*');
                if (f.Length != 4 || !IsPlain(f[0]) || list.Count >= CampRequests.Most || list.Any(r => r.id == f[0]) || !CampRequests.CanAskFor(database?.FindItem(f[1]))) continue;
                if (!int.TryParse(f[2], out int want) || !int.TryParse(f[3], out int got) || want < 1 || want > CampRequests.MostPieces || got < 0 || got >= want) continue;
                list.Add(new CampRequest { id = f[0], item = f[1], want = want, got = got });
            }
            return list;
        }

        private static bool IsPlain(string id) => id.Length is > 0 and <= 40 && id.All(char.IsLetterOrDigit);

        // ---- Messages ----

        private void OnMessage(ulong from, string text)
        {
            if (board == null || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) || !InCamp || !friends.TryGetValue(from, out var friend)) return;
            var f = text.Substring(Prefix.Length).Split('|');
            switch (f[0])
            {
                case "list": if (f.Length == 4 && f[1] == Edition && IsPlain(f[2])) HearList(from, friend, f[2], f[3]); break;
                case "give": if (f.Length == 6 && f[2] == profile && IsPlain(f[1]) && int.TryParse(f[5], out int offered)) HearOffer(from, f[1], f[3], f[4], offered); break;
                case "ok":
                    if (f.Length == 4 && f[2] == friend.Profile && int.TryParse(f[3], out int wanted) && wanted > 0
                        && board.Held.FirstOrDefault(g => g.id == f[1] && g.asker == f[2]) is { sure: false } gift && board.Promise(gift, wanted)) Send(from, gift);
                    break;
                case "yours": if (f.Length == 6 && f[2] == profile && IsPlain(f[1]) && int.TryParse(f[5], out int count)) HearGift(from, f[1], f[3], f[4], count); break;
                case "took":
                    // Only the profile the gift was for can answer.
                    if (f.Length == 5 && f[2] == friend.Profile && int.TryParse(f[3], out int took) && board.Settle(f[1], f[2], took, f[4])) lobby.SendTo(from, $"{Prefix}done|{f[1]}");
                    break;
                case "done": if (f.Length == 2) board.Forget(f[1]); break;
                case "thanks": if (f.Length == 4 && ulong.TryParse(f[1], out ulong giver) && int.TryParse(f[3], out int given)) HearThanks(from, giver, f[2], given); break;
            }
        }

        private void HearList(ulong from, Friend friend, string theirProfile, string list)
        {
            bool other = friend.Profile != theirProfile;
            if (!other && Describe(friend.Requests) == list) return;
            if (friend.Profile.Length == 0) unsent = true; // their first word: what was sent before may have come too early for them
            friend.Profile = theirProfile;
            friend.Requests = Parse(list, database);
            if (friend.Seen.Count > 200) friend.Seen.Clear();
            var fresh = friend.Requests.Where(r => friend.Seen.Add(r.id)).ToList();
            Changed?.Invoke();
            if (fresh.Count > 0 && IsMuted?.Invoke(from) != true) Asked?.Invoke(NameOf(from), fresh);
        }

        // A friend would like to give this. Said again for a gift that is here already: they get their answer.
        private void HearOffer(ulong from, string giftId, string requestId, string item, int count)
        {
            if (board.HasTaken(giftId)) { HearGift(from, giftId, requestId, item, count); return; }
            if (count < 1 || count > CampRequests.MostPieces) return;
            foreach (string old in coming.Where(c => c.Value.until <= clock).Select(c => c.Key).ToList()) coming.Remove(old);
            int take = board.WouldTake(requestId, item, count, coming.Where(c => c.Key != giftId && c.Value.request == requestId).Sum(c => c.Value.count), out string why);
            if (take > 0) coming[giftId] = (requestId, take, clock + OnTheirWaySeconds); else { coming.Remove(giftId); board.Refuse(giftId, why); }
            lobby.SendTo(from, take > 0 ? $"{Prefix}ok|{giftId}|{profile}|{take}" : $"{Prefix}took|{giftId}|{profile}|0|{why}");
        }

        private void HearGift(ulong from, string giftId, string requestId, string item, int count)
        {
            coming.Remove(giftId);
            var answer = board.Receive(giftId, requestId, item, count);
            if (answer == null) return;
            lobby.SendTo(from, $"{Prefix}took|{giftId}|{profile}|{answer.count}|{answer.why}");
            if (answer.count == 0 || answer.thanked) return;
            answer.thanked = true;
            // Several small gifts in a row get one thank-you.
            var same = thanks.Find(t => t.Giver == from && t.Item == item);
            if (same == null) thanks.Add(same = new Thanks { Giver = from, Name = NameOf(from), Item = item });
            same.Count += answer.count;
            same.Age = 0f;
        }

        private void TickThanks(float deltaSeconds)
        {
            for (int i = thanks.Count - 1; i >= 0; i--)
            {
                var t = thanks[i];
                if ((t.Age += deltaSeconds) < ThanksAfterSeconds) continue;
                thanks.RemoveAt(i);
                if (!InCamp) continue;
                Got?.Invoke(t.Name, t.Item, t.Count);
                if (!IsMember(t.Giver)) continue;
                lobby.SendToAll($"{Prefix}thanks|{t.Giver}|{t.Item}|{t.Count}");
                foreach (var m in lobby.Members) if (m.IsLocal) { SayThanks(m.Id, t.Giver, t.Item, t.Count); break; }
            }
        }

        private void HearThanks(ulong from, ulong giver, string item, int count)
        {
            if (from == giver || !IsMember(giver) || count < 1 || count > CampRequests.Most * CampRequests.MostPieces) return;
            if (lastThanks.TryGetValue(from, out float last) && clock - last < 1f) return;
            lastThanks[from] = clock;
            SayThanks(from, giver, item, count);
        }

        private void SayThanks(ulong who, ulong giver, string item, int count)
        {
            if (database?.FindItem(item) is { } real) Thanked?.Invoke(who, $"Thank you {NameOf(giver)} for {count:N0} {real.DisplayName}!");
        }
    }
}
