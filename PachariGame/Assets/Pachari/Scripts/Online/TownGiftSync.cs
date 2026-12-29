using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pachari.Game;

namespace Pachari.Online
{
    /// <summary>One thing the host's town still asks for, as the host's game says it.</summary>
    public sealed class HostNeed
    {
        /// <summary>The item, or empty for gold.</summary>
        public string Building, Item;
        /// <summary>How many are wanted, how many are there, and how many guests may still give.</summary>
        public long Count, Given, Room;
        public bool IsGold => Item.Length == 0;
    }

    /// <summary>The host's town while this player is a guest in their camp.</summary>
    public sealed class HostTown
    {
        public ulong Id;
        public string Name = "", Profile = "";
        /// <summary>The same object as long as the camp lasts, so the picture can follow its levels.</summary>
        public readonly TownState Levels = new();
        /// <summary>Buildings whose next level waits for something the host has to do first.</summary>
        public readonly HashSet<string> Waiting = new();
        public List<HostNeed> Needs = new();
        public IEnumerable<HostNeed> NeedsOf(string building) => Needs.Where(n => n.Building == building);
    }

    /// <summary>
    /// Shows guests the host's town and carries what they give to it ("build:verb|field|field").
    /// Everyone says which profile is open ("who"), and the host how the town stands ("town"): the levels, what is wanted, and
    /// how much of it guests may give. A gift goes in small steps (see TownGifts): "give" asks, "ok" says how many the host's
    /// game will take, "yours" hands them over, "took" says they are counted and saved, "done" ends it. What gets no answer
    /// is said again.
    /// Games that do not know these messages ignore them: their guests see their own town as before, and with such a host
    /// nobody sees another town. Of a game that says another number with "who" and "town" nothing at all is counted, and what
    /// is held for its town waits until both say the same one. The number goes up when a piece is worth something else: at 2 an
    /// arrow became one shot, a tenth of what it was.
    /// </summary>
    public sealed class TownGiftSync : IDisposable
    {
        public const float RepeatSeconds = 10f, SendAgainSeconds = 4f, QuietSeconds = 45f;
        private const float OnTheirWaySeconds = 15f, SoonSeconds = .5f;
        private const int MostTries = 4;
        private const string Prefix = "build:", Edition = "2";

        private sealed class Offer { public string Id, Building, Item; public int Level, Tries; public long Count; public float SinceSent; }

        private ILobbyService lobby;
        private GameSession session;
        private string profile = "";
        private readonly Dictionary<ulong, string> profiles = new();
        private readonly List<Offer> offers = new();
        // As host: gifts it has said yes to and that are not here yet, so two guests who give at once do not give too much.
        private readonly Dictionary<string, (string building, int level, string item, long count, float until)> coming = new();
        private HostTown host;
        private string lastTown = "";
        private float clock, sinceSaid = RepeatSeconds, sinceTown = RepeatSeconds, sinceHeard;
        private bool changed; // the town: the host says it again soon
        private bool sayWho = true; // which profile is open: said again at once, and only once

        /// <summary>The town of the host whose guest this player is; null in the own camp, alone, or when the host's game does not show it.</summary>
        public HostTown Host => host;
        /// <summary>The host's town came, changed or went away, or a gift was sent or answered.</summary>
        public event Action Changed;
        /// <summary>A plain line for the player.</summary>
        public event Action<string> Told;

        public TownGiftSync(ILobbyService lobby) => Bind(lobby);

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
            SetSession(null);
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
            profiles.Clear();
            coming.Clear();
            offers.Clear();
            LoseHost();
        }

        private void LoseHost()
        {
            lastTown = "";
            offers.Clear(); // nothing has left the bank for them
            if (host == null) return;
            host = null;
            Changed?.Invoke();
        }

        /// <summary>The open profile; null when none is open.</summary>
        public void SetSession(GameSession value)
        {
            if (session == value) return;
            if (session != null) { session.Town.LevelChanged -= OnLevelChanged; session.Town.ProgressChanged -= OnProgressChanged; }
            offers.Clear();
            coming.Clear();
            session = value;
            profile = value?.ProfileId ?? "";
            if (session != null) { session.Town.LevelChanged += OnLevelChanged; session.Town.ProgressChanged += OnProgressChanged; }
            changed = sayWho = true;
        }

        private void OnLevelChanged(string id, int level) => changed = true;
        private void OnProgressChanged(string id) => changed = true;

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;
        private string NameOf(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return m.Name; return "Someone"; }
        private bool IsHost(ulong id) { foreach (var m in lobby.Members) if (m.Id == id) return m.IsHost; return false; }

        private void OnLobbyChanged()
        {
            if (!InCamp) { Forget(); return; }
            foreach (ulong id in profiles.Keys.ToList()) if (lobby.Members.All(m => m.Id != id)) profiles.Remove(id);
            if (host != null && (lobby.IsHost || !IsHost(host.Id))) LoseHost();
            changed = sayWho = true;
        }

        public void Tick(float deltaSeconds)
        {
            clock += deltaSeconds;
            if (session == null || !InCamp) return;
            if ((sinceSaid += deltaSeconds) >= RepeatSeconds || sayWho)
            {
                sinceSaid = 0f;
                sayWho = false;
                lobby.SendToAll($"{Prefix}who|{Edition}|{profile}");
            }
            if (lobby.IsHost)
            {
                if ((sinceTown += deltaSeconds) >= (changed ? SoonSeconds : RepeatSeconds))
                {
                    sinceTown = 0f;
                    changed = false;
                    lobby.SendToAll($"{Prefix}town|{Edition}|{profile}|{DescribeLevels(session)}|{DescribeNeeds(session)}");
                }
            }
            else if (host != null && (sinceHeard += deltaSeconds) > QuietSeconds) LoseHost();
            TickOffers(deltaSeconds);
            foreach (var gift in session.TownGifts.Held.ToList())
            {
                ulong to = Here(gift.host);
                if (to == 0) { gift.sinceSent = float.MaxValue; continue; }
                if (gift.sinceSent < float.MaxValue) gift.sinceSent += deltaSeconds;
                if (gift.sinceSent >= SendAgainSeconds) HandOver(to, gift);
            }
        }

        // The player who has this profile open now; 0 when nobody has.
        private ulong Here(string wanted)
        {
            if (!string.IsNullOrEmpty(wanted)) foreach (var pair in profiles) if (pair.Value == wanted) return pair.Key;
            return 0;
        }

        // ---- The guest gives ----

        /// <summary>A gift for this is asked about or on its way, so it cannot be given again yet.</summary>
        public bool IsGiving(string building, string item) =>
            offers.Exists(o => o.Building == building && o.Item == item) || host != null && session != null && session.TownGifts.Held.Any(g => g.host == host.Profile && g.building == building && g.item == item);

        /// <summary>Whether this held gift waits for a host who is not in the camp now.</summary>
        public bool IsWaiting(TownHeldGift gift) => !InCamp || Here(gift.host) == 0;

        /// <summary>The most this player can give toward a need now.</summary>
        public long CanGive(HostNeed need) => need == null || need.IsGold || session == null ? 0 : Math.Min(Math.Min(need.Room, session.TownGifts.CanGive(need.Item)), TownGifts.MostPieces);

        /// <summary>Asks the host's game to take this many (or as many as there are). Nothing leaves the bank yet.</summary>
        public bool Give(HostNeed need, long count)
        {
            if (host == null || !InCamp || need == null || !host.Needs.Contains(need) || IsGiving(need.Building, need.Item)) return false;
            count = Math.Min(count, CanGive(need));
            if (count <= 0) return false;
            var offer = new Offer { Id = Guid.NewGuid().ToString("N").Substring(0, 16), Building = need.Building, Item = need.Item, Level = host.Levels.GetLevel(need.Building) + 1, Count = count };
            offers.Add(offer);
            Ask(offer);
            Changed?.Invoke();
            return true;
        }

        private void Ask(Offer offer)
        {
            offer.SinceSent = 0f;
            offer.Tries++;
            lobby.SendTo(host.Id, $"{Prefix}give|{offer.Id}|{host.Profile}|{offer.Building}|{offer.Level}|{offer.Item}|{offer.Count}");
        }

        private void TickOffers(float deltaSeconds)
        {
            for (int i = offers.Count - 1; i >= 0; i--)
            {
                var offer = offers[i];
                if ((offer.SinceSent += deltaSeconds) < SendAgainSeconds) continue;
                if (offer.Tries < MostTries) { Ask(offer); continue; }
                offers.RemoveAt(i);
                Told?.Invoke($"{host.Name}'s game did not answer, so nothing was given.");
                Changed?.Invoke();
            }
        }

        private void HandOver(ulong to, TownHeldGift gift)
        {
            gift.sinceSent = 0f;
            lobby.SendTo(to, $"{Prefix}yours|{gift.id}|{gift.host}|{gift.building}|{gift.level}|{gift.item}|{gift.count}");
        }

        // ---- The town as text ----

        /// <summary>"inn=1,town_hall=0w": the levels, with a w where the next one waits for something.</summary>
        public static string DescribeLevels(GameSession session) =>
            string.Join(",", TownCatalog.Buildings.Select(b => $"{b.Id}={session.Town.GetLevel(b.Id)}{(session.Town.GetLevel(b.Id) < TownCatalog.MaxLevel && !TownConditions.MayRise(session, b.Id) ? "w" : "")}"));

        /// <summary>"building*item*wanted*given*room,...": what can be given now, gold without an item.</summary>
        public static string DescribeNeeds(GameSession session)
        {
            var text = new StringBuilder();
            foreach (var building in TownCatalog.Buildings)
            {
                var needs = session.Town.NextNeeds(building.Id);
                if (needs.Count == 0 || !TownConditions.MayRise(session, building.Id)) continue;
                for (int i = 0; i < needs.Count; i++)
                {
                    if (text.Length > 0) text.Append(',');
                    text.Append(building.Id).Append('*').Append(needs[i].ItemId ?? "").Append('*').Append(needs[i].Count).Append('*')
                        .Append(session.Town.Given(building.Id, i)).Append('*').Append(session.Town.RoomForGuests(building.Id, i));
                }
            }
            return text.ToString();
        }

        private static void Read(HostTown town, string levels, string needs)
        {
            var waiting = new HashSet<string>();
            foreach (string part in levels.Split(','))
            {
                int equals = part.IndexOf('=');
                if (equals <= 0) continue;
                string id = part.Substring(0, equals), value = part.Substring(equals + 1);
                if (value.EndsWith("w", StringComparison.Ordinal)) { waiting.Add(id); value = value.Substring(0, value.Length - 1); }
                if (int.TryParse(value, out int level)) town.Levels.SetLevel(id, level); // unknown buildings and wild numbers are dealt with there
            }
            town.Waiting.Clear();
            foreach (string id in waiting) if (TownCatalog.Find(id) != null) town.Waiting.Add(id);
            var list = new List<HostNeed>();
            foreach (string part in needs.Split(','))
            {
                var f = part.Split('*');
                if (f.Length != 5 || list.Count >= 100 || TownCatalog.Find(f[0]) == null || !IsPlain(f[1], true)) continue;
                if (!long.TryParse(f[2], out long count) || !long.TryParse(f[3], out long given) || !long.TryParse(f[4], out long room) || count < 1 || given < 0 || given > count || room < 0 || room > count - given) continue;
                list.Add(new HostNeed { Building = f[0], Item = f[1], Count = count, Given = given, Room = f[1].Length == 0 ? 0 : room });
            }
            town.Needs = list;
        }

        private static bool IsPlain(string id, bool mayBeEmpty = false) =>
            id.Length <= 60 && (mayBeEmpty || id.Length > 0) && id.All(c => c < 128 && char.IsLetterOrDigit(c) || c is '_' or '-' or '.');

        // ---- Messages ----

        private void OnMessage(ulong from, string text)
        {
            if (session == null || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) || !InCamp || lobby.Members.All(m => m.Id != from)) return;
            var f = text.Substring(Prefix.Length).Split('|');
            if (f[0] is "who" or "town" && (f.Length < 2 || f[1] != Edition)) // another version
            {
                profiles.Remove(from);
                if (host?.Id == from) LoseHost();
                return;
            }
            if (f[0] is not ("who" or "town") && !profiles.ContainsKey(from)) return; // another version, or not heard yet: then they say it again
            switch (f[0])
            {
                case "who": if (f.Length == 3 && IsPlain(f[2])) HearWho(from, f[2]); break;
                case "town": if (f.Length == 5 && IsPlain(f[2]) && !lobby.IsHost && IsHost(from)) HearTown(from, f[2], f[3], f[4]); break;
                case "give":
                    if (f.Length == 7 && f[2] == profile && IsPlain(f[1]) && lobby.IsHost && int.TryParse(f[4], out int wantedLevel) && long.TryParse(f[6], out long offered)) HearOffer(from, f[1], f[3], wantedLevel, f[5], offered);
                    break;
                case "ok": if (f.Length == 4 && long.TryParse(f[3], out long wanted) && wanted > 0) HearYes(from, f[1], f[2], wanted); break;
                case "no": if (f.Length == 4) HearNo(from, f[1], f[2], f[3]); break;
                case "yours":
                    if (f.Length == 7 && f[2] == profile && IsPlain(f[1]) && int.TryParse(f[4], out int level) && long.TryParse(f[6], out long count)) HearGift(from, f[1], f[3], level, f[5], count);
                    break;
                case "took":
                    // Only the profile the gift was for can answer.
                    if (f.Length == 5 && profiles.TryGetValue(from, out string theirs) && theirs == f[2] && long.TryParse(f[3], out long took))
                    {
                        if (session.TownGifts.Settle(f[1], f[2], took, f[4])) lobby.SendTo(from, $"{Prefix}done|{f[1]}");
                        Changed?.Invoke();
                    }
                    break;
                case "done": if (f.Length == 2) session.TownGifts.Forget(f[1]); break;
            }
        }

        private void HearWho(ulong from, string theirProfile)
        {
            if (!profiles.ContainsKey(from)) changed = sayWho = true; // their first word: what was said before may have come too early for them
            profiles[from] = theirProfile;
        }

        private void HearTown(ulong from, string theirProfile, string levels, string needs)
        {
            sinceHeard = 0f;
            profiles[from] = theirProfile;
            string all = $"{from}|{theirProfile}|{levels}|{needs}";
            if (host != null && all == lastTown) return;
            if (host == null || host.Id != from || host.Profile != theirProfile)
            {
                offers.Clear();
                host = new HostTown { Id = from, Profile = theirProfile };
            }
            host.Name = NameOf(from);
            lastTown = all;
            Read(host, levels, needs);
            Changed?.Invoke();
        }

        // The host: a guest would like to give this.
        private void HearOffer(ulong from, string giftId, string building, int level, string item, long count)
        {
            if (count < 1 || count > TownGifts.MostPieces || !IsPlain(item)) return;
            foreach (string old in coming.Where(c => c.Value.until <= clock).Select(c => c.Key).ToList()) coming.Remove(old);
            long onTheirWay = coming.Where(c => c.Key != giftId && c.Value.building == building && c.Value.level == level && c.Value.item == item).Sum(c => c.Value.count);
            if (session.TownGifts.HasTaken(giftId)) return; // it has been handed over since, and gets its answer there
            long take = session.TownGifts.WouldTake(building, level, item, count, onTheirWay, out string why);
            if (take > 0) coming[giftId] = (building, level, item, take, clock + OnTheirWaySeconds);
            lobby.SendTo(from, take > 0 ? $"{Prefix}ok|{giftId}|{profile}|{take}" : $"{Prefix}no|{giftId}|{profile}|{why}");
        }

        // The guest: now the goods leave the bank.
        private void HearYes(ulong from, string giftId, string hostProfile, long count)
        {
            var offer = offers.Find(o => o.Id == giftId);
            if (offer == null || host == null || host.Id != from || host.Profile != hostProfile) return;
            offers.Remove(offer);
            var gift = session.TownGifts.Promise(giftId, hostProfile, host.Name, offer.Building, offer.Level, offer.Item, Math.Min(count, offer.Count));
            if (gift != null) HandOver(from, gift);
            Changed?.Invoke();
        }

        private void HearNo(ulong from, string giftId, string hostProfile, string why)
        {
            var offer = offers.Find(o => o.Id == giftId);
            if (offer == null || host == null || host.Id != from || host.Profile != hostProfile) return;
            offers.Remove(offer);
            Told?.Invoke(TownGifts.WhyNot(why, offer.Building, host.Name));
            Changed?.Invoke();
        }

        private void HearGift(ulong from, string giftId, string building, int level, string item, long count)
        {
            coming.Remove(giftId);
            var answer = session.TownGifts.Receive(giftId, NameOf(from), building, level, item, count);
            if (answer == null) return;
            lobby.SendTo(from, $"{Prefix}took|{giftId}|{profile}|{answer.count}|{answer.why}");
            changed = true;
        }
    }
}
