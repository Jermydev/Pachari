using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>In the guest's profile: goods that left their bank for the town of a host who has said yes to them, but not yet that they are there.</summary>
    [Serializable]
    public sealed class TownHeldGift
    {
        /// <summary>The gift's own name, the host's profile (see GameSession.ProfileId) and what it is for: the level it helps to reach.</summary>
        public string id, host, name, building, item;
        public int level;
        public long count;
        [NonSerialized] public float sinceSent = float.MaxValue;
    }

    /// <summary>
    /// What guests give to a host's town, and the part of it that must be right when a game dies or a connection breaks.
    /// The guest asks first, and nothing leaves their bank before the host's game has said how many it will take. Then the
    /// goods are held in the guest's save until the host has counted them, saved, and said so. The same gift sent again gets
    /// the same answer, also after a restart of either game. So nothing is counted twice and nothing is lost.
    /// Held goods never come back by themselves, because they may already stand in the host's town: they are handed over, or
    /// what does not fit any more comes back, as soon as the two are in a camp again.
    /// The host's game alone decides (see TownState.RoomForGuests). The messages are carried by TownGiftSync.
    /// </summary>
    public sealed class TownGifts
    {
        public const long MostPieces = 1_000_000;
        private const int MostTakenKept = 300;
        public const string Full = "full", Waits = "waits", Built = "built";

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly List<TownHeldGift> held = new();
        private readonly List<CampTakenGift> taken = new();

        public IReadOnlyList<TownHeldGift> Held => held;
        public event Action Changed;
        /// <summary>A plain line for the player.</summary>
        public event Action<string> Told;
        /// <summary>Saves now and says whether that worked.</summary>
        public Func<bool> SaveNow { get; set; }

        public TownGifts(GameSession session, SkillDatabase database) { this.session = session; this.database = database; }

        private bool SaveGame() => SaveNow == null || SaveNow();
        private string NameOf(string item) => database?.FindItem(item)?.DisplayName ?? item;
        private static string NameOfBuilding(string id) => TownCatalog.Find(id)?.Name ?? "town";

        // ---- The host ----

        /// <summary>This gift was counted before, and has its answer.</summary>
        public bool HasTaken(string giftId) => taken.Exists(t => t.id == giftId);

        /// <summary>Which need of the building's next level this is for; -1 when that level does not ask for it.</summary>
        public int NeedFor(string building, int level, string item)
        {
            if (string.IsNullOrEmpty(item) || session.Town.GetLevel(building) + 1 != level) return -1;
            var needs = session.Town.NextNeeds(building);
            for (int i = 0; i < needs.Count; i++) if (needs[i].ItemId == item) return i;
            return -1;
        }

        /// <summary>How many of a gift the town would take now, with what others are just handing over already counted. Nothing changes hands yet.</summary>
        public long WouldTake(string building, int level, string item, long count, long onTheirWay, out string why)
        {
            why = "";
            int need = NeedFor(building, level, item);
            if (need < 0) { why = Built; return 0; }
            if (!TownConditions.MayRise(session, building)) { why = Waits; return 0; }
            long take = Math.Min(count, session.Town.RoomForGuests(building, need) - Math.Max(0, onTheirWay));
            if (take > 0) return take;
            why = Full;
            return 0;
        }

        /// <summary>
        /// A guest hands this over. Returns the answer for them, or null when there can be none yet (the save failed: they send
        /// it again). Each gift is counted once.
        /// </summary>
        public CampTakenGift Receive(string giftId, string giver, string building, int level, string item, long count)
        {
            if (string.IsNullOrEmpty(giftId) || giftId.Length > 40 || count < 1 || count > MostPieces) return null;
            var answer = taken.Find(t => t.id == giftId);
            bool isNew = answer == null;
            if (isNew)
            {
                answer = new CampTakenGift { id = giftId };
                long take = WouldTake(building, level, item, count, 0, out answer.why);
                // Written down before it is counted: the level that it may finish can save the game.
                answer.count = (int)take;
                taken.Add(answer);
                while (taken.Count > MostTakenKept)
                {
                    int old = taken.FindIndex(t => t.count == 0 || t.heard);
                    taken.RemoveAt(old < 0 || old == taken.Count - 1 ? 0 : old);
                }
                if (take > 0) session.Town.GiveFromGuest(building, NeedFor(building, level, item), take);
            }
            if (answer.count > 0 && !answer.saved) answer.saved = SaveGame();
            if (isNew && answer.count > 0)
            {
                Told?.Invoke($"{giver} gave {answer.count:N0} {NameOf(item)} for your {NameOfBuilding(building)}.");
                Changed?.Invoke();
            }
            return answer.count > 0 && !answer.saved ? null : answer;
        }

        /// <summary>The guest has the answer and has saved: this gift will never come again.</summary>
        public void Forget(string giftId)
        {
            if (taken.Find(t => t.id == giftId) is { } gift) gift.heard = true;
        }

        // ---- The guest ----

        /// <summary>How many of an item can be given from the bank; none of what is locked.</summary>
        public long CanGive(string item) => item == null || TradeRules.IsItemLocked(session, item) ? 0 : session.CountToGive(item);

        /// <summary>
        /// The host's game will take this many. Now they leave the bank and are held for that town. Null when they cannot be
        /// given any more or the game could not be saved: then nothing has left the bank.
        /// </summary>
        public TownHeldGift Promise(string giftId, string hostProfile, string hostName, string building, int level, string item, long count)
        {
            count = Math.Min(count, CanGive(item));
            if (count <= 0 || held.Exists(g => g.id == giftId) || !session.Inventory.TryRemove(item, count)) return null;
            var gift = new TownHeldGift { id = giftId, host = hostProfile, name = hostName ?? "", building = building, level = level, item = item, count = count };
            held.Add(gift);
            if (!SaveGame()) // on the disk before the host gets them, or not at all
            {
                held.Remove(gift);
                session.Inventory.PutBack(item, count);
                Told?.Invoke("Your game could not be saved, so nothing was given. Check that your disk is not full.");
                return null;
            }
            Changed?.Invoke();
            return gift;
        }

        /// <summary>The host's town has this many; the rest goes back to the bank. True when that is saved, so the host may forget the gift.</summary>
        public bool Settle(string giftId, string hostProfile, long count, string why)
        {
            var gift = held.Find(g => g.id == giftId && g.host == hostProfile);
            if (gift == null) return !held.Exists(g => g.id == giftId); // settled before: they may not have heard that
            held.Remove(gift);
            count = Math.Clamp(count, 0, gift.count);
            long back = gift.count - count;
            session.Trade.GiveBack(gift.item, back);
            Told?.Invoke(count > 0 ? $"You gave {count:N0} {NameOf(gift.item)} for the {NameOfBuilding(gift.building)} in {gift.name}'s town." + (back > 0 ? $" {back:N0} came back to you." : "")
                : $"{WhyNot(why, gift.building, gift.name)} Your {NameOf(gift.item)} came back to you.");
            Changed?.Invoke();
            return SaveGame();
        }

        /// <summary>Why the host's town takes nothing, in plain words.</summary>
        public static string WhyNot(string why, string building, string hostName) =>
            why == Built ? $"The {NameOfBuilding(building)} in {hostName}'s town doesn't need this anymore."
            : why == Waits ? $"The {NameOfBuilding(building)} in {hostName}'s town can't be raised yet."
            : $"Guests have given all they can of this. The rest is up to {hostName}.";

        // ---- Saving ----

        public void Save(SaveData data)
        {
            data.townHeldGifts = held.Select(Copy).ToList();
            data.townTakenGifts = taken.Where(t => t.count > 0).Select(t => new CampTakenGift { id = t.id, count = t.count, heard = t.heard }).ToList();
        }

        private static TownHeldGift Copy(TownHeldGift g) =>
            new() { id = g.id, host = g.host ?? "", name = g.name ?? "", building = g.building ?? "", level = g.level, item = g.item, count = g.count };

        public void Restore(SaveData data)
        {
            held.Clear();
            taken.Clear();
            foreach (var g in data?.townHeldGifts ?? new())
                if (g != null && g.count > 0 && !string.IsNullOrEmpty(g.id) && !string.IsNullOrEmpty(g.item)) held.Add(Copy(g));
            foreach (var t in data?.townTakenGifts ?? new())
                // Not "saved": after a sleep this comes from memory, and the disk may never have had it. The next answer saves once more first.
                if (t != null && t.count > 0 && !string.IsNullOrEmpty(t.id)) taken.Add(new CampTakenGift { id = t.id, count = t.count, heard = t.heard });
        }
    }
}
