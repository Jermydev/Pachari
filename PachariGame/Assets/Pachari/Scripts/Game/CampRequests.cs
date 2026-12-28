using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>"I need 300 Oak Logs": one thing a player asks their camp for.</summary>
    [Serializable]
    public sealed class CampRequest
    {
        public string id, item;
        public int want, got;
        public int Missing => Math.Max(0, want - got);
    }

    /// <summary>In the giver's profile: goods that left their bank for a friend who has not answered yet.</summary>
    [Serializable]
    public sealed class CampHeldGift
    {
        /// <summary>The gift's own name, the asking profile (see GameSession.ProfileId) and which request it is for.</summary>
        public string id, asker, name, request, item;
        public int count;
        /// <summary>The friend has said they take it. From here on it is theirs: it waits for them and never comes back by itself.</summary>
        public bool sure;
        public HeldWait wait = new();
        [NonSerialized] public float sinceSent = float.MaxValue;
        /// <summary>The part they did not need, which is back in the bank.</summary>
        [NonSerialized] public int back;
    }

    /// <summary>In the asking profile: how many of a gift were taken, so the same gift sent again gets the same answer and counts once.</summary>
    [Serializable]
    public sealed class CampTakenGift
    {
        public string id;
        public int count;
        /// <summary>The giver has heard the answer and will never ask again.</summary>
        public bool heard;
        /// <summary>It is on the disk. Before that nobody is told.</summary>
        [NonSerialized] public bool saved;
        /// <summary>The giver was thanked for it.</summary>
        [NonSerialized] public bool thanked;
        [NonSerialized] public string why;
    }

    /// <summary>
    /// The camp request board of one profile: what they ask for, and the gifts on their way to others.
    ///
    /// The goods leave the giver's bank at once and are held, saved. First the giver's game asks how many of them the friend
    /// will take (<see cref="WouldTake"/>); until it has an answer the goods can still come back. Then they are the friend's
    /// (<see cref="Promise"/>, saved) and are handed over: the friend takes what they still need, writes it down, saves, and
    /// only then answers. The same gift sent again, also after a restart of either game, gets the same answer. So a game that
    /// dies at any moment neither loses nor doubles anything, also if the two never meet again, and two friends who give at
    /// once never give too much.
    /// The messages are carried by RequestSync.
    /// </summary>
    public sealed class CampRequests
    {
        public const int Most = 3;
        public const int MostPieces = 100_000;
        private const int MostTakenKept = 300, MostHeld = 24;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly List<CampRequest> own = new();
        private readonly List<CampRequest> later = new(); // wishes for goods this game does not know (GameSession.IsFromLater): nobody sees them, but the save keeps them
        private readonly List<CampHeldGift> held = new();
        private readonly List<CampTakenGift> taken = new();

        public IReadOnlyList<CampRequest> Own => own;
        public IReadOnlyList<CampHeldGift> Held => held;
        /// <summary>The list of wishes, or what is held, changed.</summary>
        public event Action Changed;
        /// <summary>A plain line for the player.</summary>
        public event Action<string> Told;
        /// <summary>Saves now and says whether that worked.</summary>
        public Func<bool> SaveNow { get; set; }
        /// <summary>The player's own date. Tests put their own in.</summary>
        public Func<DateTime> Now = () => DateTime.Now;

        public CampRequests(GameSession session, SkillDatabase database) { this.session = session; this.database = database; }

        private bool SaveGame() => SaveNow == null || SaveNow();
        private string NameOf(string item) => database?.FindItem(item)?.DisplayName ?? item;
        private static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 16);

        // ---- What may be asked for, and what it costs ----

        private static SkillDatabase materialsOf;
        private static HashSet<string> materials;

        /// <summary>Whether a recipe uses this up.</summary>
        public static bool IsMaterial(ItemDefinition item, SkillDatabase database)
        {
            if (item == null || database == null) return false;
            if (materials == null || materialsOf != database)
            {
                materials = new HashSet<string>(database.Skills.Where(s => s != null).SelectMany(s => s.Actions).Where(a => a != null)
                    .SelectMany(a => a.Ingredients).Where(i => i.item != null).Select(i => i.item.Id), StringComparer.Ordinal);
                materialsOf = database;
            }
            return materials.Contains(item.Id) || item.FilletTier > 0;
        }

        /// <summary>The player has sat at a fire with somebody before, so there is a friend who may see what is asked for.</summary>
        public bool KnowsSomebody => session.Friends.Cards.Any(c => c.card.Profile != session.ProfileId);

        /// <summary>Anything but things to wear and chests: those are for a trade, where both see what they get.</summary>
        public static bool CanAskFor(ItemDefinition item) =>
            item != null && !item.IsEquipment && item.GearRarity == GearRarity.None && !item.IsChest;

        /// <summary>A strong potion this player could not brew: a friend cannot give it away, only trade it for gold.</summary>
        private bool IsOnlyForGold(ItemDefinition item) => TradeRules.IsOnlyForBrewers(database, item, session.Skills.GetLevel(Cauldrons.SkillId));

        /// <summary>The fee the one who asked pays, as in a trade. Common materials are free.</summary>
        public static long FeeFor(ItemDefinition item, int count, SkillDatabase database)
        {
            if (item == null || count <= 0) return 0;
            bool common = TradeRules.FeePercent(item) == TradeRules.FeePercent(null) && TradeRules.FixedFee(item) == 0;
            return common && IsMaterial(item, database) ? 0 : TradeRules.Fee(new[] { new KeyValuePair<string, long>(item.Id, count) }, database);
        }

        // ---- Asking ----

        /// <summary>Why this cannot be asked for, in plain words, or null.</summary>
        public string WhyNotAsk(string itemId, int count)
        {
            var item = database?.FindItem(itemId);
            if (item == null) return "Pick an item first.";
            if (!CanAskFor(item)) return "Gear and chests are not for the board. Trade for them instead.";
            if (IsOnlyForGold(item)) return $"You cannot brew {item.DisplayName}s yet, so nobody can give them away. Trade for them and pay your friend.";
            if (count < 1) return "Type how many you need.";
            if (count > MostPieces) return $"You can ask for up to {MostPieces:N0} at once.";
            return own.Count >= Most && own.All(r => r.item != itemId) ? $"You already ask for {Most} things. Remove one first." : null;
        }

        /// <summary>Asks the camp for this many. Asking again for the same item starts it over with the new number.</summary>
        public bool Ask(string itemId, int count)
        {
            if (WhyNotAsk(itemId, count) != null) return false;
            own.RemoveAll(r => r.item == itemId);
            own.Add(new CampRequest { id = NewId(), item = itemId, want = count });
            Changed?.Invoke();
            return true;
        }

        public void Remove(string requestId)
        {
            if (own.RemoveAll(r => r.id == requestId) > 0) Changed?.Invoke();
        }

        // ---- A gift arrives ----

        public const string Gone = "gone", NoGold = "gold", OnlyForGold = "trade";

        /// <summary>This gift was handed over before, and has its answer.</summary>
        public bool HasTaken(string giftId) => taken.Exists(t => t.id == giftId);

        /// <summary>How many of a gift this player would take now, with what others are just handing over already counted. Nothing changes hands yet.</summary>
        public int WouldTake(string requestId, string itemId, int count, int onTheirWay, out string why)
        {
            why = "";
            var request = own.Find(r => r.id == requestId && r.item == itemId);
            var item = request == null ? null : database?.FindItem(itemId);
            int take = item == null ? 0 : Math.Min(count, request.Missing - Math.Max(0, onTheirWay));
            if (take <= 0) { why = Gone; return 0; }
            if (IsOnlyForGold(item)) { why = OnlyForGold; return 0; }
            if ((take = Affordable(item, take)) == 0) why = NoGold;
            return take;
        }

        /// <summary>
        /// The giver hears that nothing of this gift is taken, and gets it back. So it is never taken later, when their "here it is" was
        /// on its way already: what others were just handing over counted for the refusal, and counts no more by then.
        /// </summary>
        public void Refuse(string giftId, string why)
        {
            if (HasTaken(giftId)) return;
            taken.Add(new CampTakenGift { id = giftId, why = why });
            Trim();
        }

        /// <summary>
        /// A friend hands this over. Returns the answer for them, or null when there can be none yet (the save failed: they
        /// send it again). The goods and the fee are dealt with here, once for each gift.
        /// </summary>
        public CampTakenGift Receive(string giftId, string requestId, string itemId, int count)
        {
            if (string.IsNullOrEmpty(giftId) || giftId.Length > 40 || count < 1 || count > MostPieces) return null;
            var answer = taken.Find(t => t.id == giftId);
            bool isNew = answer == null;
            if (isNew)
            {
                answer = new CampTakenGift { id = giftId };
                int take = WouldTake(requestId, itemId, count, 0, out answer.why);
                if (take > 0)
                {
                    var request = own.Find(r => r.id == requestId);
                    session.TakeGold(FeeFor(database.FindItem(itemId), take, database));
                    session.Trade.GiveBack(itemId, take); // to the bank, or to what waits for room in it
                    session.Statistics.RecordFound(itemId);
                    request.got += take;
                    if (request.Missing == 0) own.Remove(request);
                    answer.count = take;
                }
                taken.Add(answer);
                Trim();
            }
            // On the disk first. If that fails they hear nothing, keep the goods held, and ask again.
            if (answer.count > 0 && !answer.saved) answer.saved = SaveGame();
            if (isNew && answer.count > 0) Changed?.Invoke();
            return answer.count > 0 && !answer.saved ? null : answer;
        }

        // As many as the gold for the fee reaches.
        private int Affordable(ItemDefinition item, int count)
        {
            if (FeeFor(item, count, database) <= session.Gold) return count;
            int least = 0, most = count;
            while (most - least > 1)
            {
                int middle = least + (most - least) / 2;
                if (FeeFor(item, middle, database) <= session.Gold) least = middle; else most = middle;
            }
            return least;
        }

        /// <summary>The giver has the answer and has saved: this gift will never come again.</summary>
        public void Forget(string giftId)
        {
            if (taken.Find(t => t.id == giftId) is { } gift) gift.heard = true;
        }

        // Refused gifts and those both sides are done with go first; one still open only when there are far too many.
        private void Trim()
        {
            while (taken.Count > MostTakenKept)
            {
                int old = taken.FindIndex(t => t.count == 0 || t.heard);
                taken.RemoveAt(old < 0 || old == taken.Count - 1 ? 0 : old);
            }
        }

        // ---- Giving ----

        /// <summary>How many for this request are on their way from this player and not answered.</summary>
        public int OnTheWay(string requestId) => held.Where(g => g.request == requestId).Sum(g => g.count);

        /// <summary>The most this player can give for a request now.</summary>
        public int CanGive(CampRequest request) => request == null || session.Inventory.IsLocked(request.item) ? 0
            : (int)Math.Max(0, Math.Min(request.Missing - OnTheWay(request.id), session.Inventory.Count(request.item)));

        /// <summary>Takes the goods out of the bank and holds them for this friend. Null (with a line for the player when there is something to say) when it cannot be done.</summary>
        public CampHeldGift Give(string askerProfile, string askerName, CampRequest request, int count)
        {
            var item = request == null ? null : database?.FindItem(request.item);
            if (string.IsNullOrEmpty(askerProfile) || !CanAskFor(item) || held.Count(g => !g.sure) >= MostHeld) return null;
            if (session.Inventory.IsLocked(item.Id)) { Told?.Invoke(TradeRules.LockedMessage(item.DisplayName)); return null; }
            count = Math.Min(count, CanGive(request));
            if (count <= 0 || !session.Inventory.TryRemove(item.Id, count)) return null;
            var gift = new CampHeldGift { id = NewId(), asker = askerProfile, name = askerName ?? "", request = request.id, item = item.Id, count = count };
            held.Add(gift);
            if (!SaveGame()) // on the disk before they hear of it, or not at all
            {
                held.Remove(gift);
                session.Inventory.PutBack(item.Id, count);
                Told?.Invoke("Your game could not be saved, so nothing was given. Check that your disk is not full.");
                return null;
            }
            Changed?.Invoke();
            return gift;
        }

        /// <summary>
        /// The friend will take this many: from now on these are theirs, the rest goes back to the bank. True when that is on
        /// the disk, so the gift may be handed over. Only then: what was handed over must never come back here.
        /// </summary>
        public bool Promise(CampHeldGift gift, int count)
        {
            if (gift.sure) return true;
            count = Math.Clamp(count, 1, gift.count);
            session.Trade.GiveBack(gift.item, gift.count - count);
            gift.back += gift.count - count;
            gift.count = count;
            gift.sure = true;
            if (!SaveGame()) gift.sure = false; // asked again in a moment
            return gift.sure;
        }

        /// <summary>They took this many; the rest goes back to the bank. True when it is settled and saved, so they can forget the gift.</summary>
        public bool Settle(string giftId, string askerProfile, int count, string why)
        {
            var gift = held.Find(g => g.id == giftId && g.asker == askerProfile);
            if (gift == null) return true; // settled before: they may not have heard that
            held.Remove(gift);
            count = Math.Clamp(count, 0, gift.count);
            session.Trade.GiveBack(gift.item, gift.count - count);
            string name = NameOf(gift.item);
            int back = gift.count - count + gift.back;
            Told?.Invoke(count > 0 ? $"You gave {gift.name} {count:N0} {name}." + (back > 0 ? $" {back:N0} came back to you." : "")
                : why == NoGold ? $"{gift.name} has too little gold for the fee, so your {name} came back."
                : why == OnlyForGold ? $"{gift.name} cannot brew {name}s yet, so you cannot give them away. They are back in your bank. Trade them for gold instead."
                : $"{gift.name} doesn't need {name} anymore. It's back in your bank.");
            Changed?.Invoke();
            return SaveGame();
        }

        /// <summary>
        /// The friend is not here: their goods wait, and after some days of play they come back. Not those that may already be
        /// in the friend's bank: they stay the friend's, or there would be two of them.
        /// </summary>
        public void Wait(CampHeldGift gift, float deltaSeconds)
        {
            if (gift.sure) return;
            if (gift.wait.Tick(deltaSeconds, Now())) Changed?.Invoke();
            if (!gift.wait.IsOver || !held.Remove(gift)) return;
            session.Trade.GiveBack(gift.item, gift.count);
            Told?.Invoke($"{gift.name} never took the {NameOf(gift.item)} you gave, so it is back in your bank.");
            SaveGame();
            Changed?.Invoke();
        }

        // ---- Saving ----

        public void Save(SaveData data)
        {
            data.campRequests = own.Concat(later).Select(r => new CampRequest { id = r.id, item = r.item, want = r.want, got = r.got }).ToList();
            data.campHeldGifts = held.Select(Copy).ToList();
            data.campTakenGifts = taken.Where(t => t.count > 0).Select(t => new CampTakenGift { id = t.id, count = t.count, heard = t.heard }).ToList();
        }

        private static CampHeldGift Copy(CampHeldGift g) => new()
        {
            id = g.id, asker = g.asker ?? "", name = g.name ?? "", request = g.request ?? "", item = g.item, count = g.count, sure = g.sure,
            wait = g.wait?.Copy() ?? new HeldWait(),
        };

        public void Restore(SaveData data)
        {
            own.Clear(); later.Clear(); held.Clear(); taken.Clear();
            foreach (var r in data?.campRequests ?? new())
            {
                if (r == null || string.IsNullOrEmpty(r.id) || own.Count >= Most) continue;
                string item = ReplacedItems.NameNow(r.item);
                int want = Math.Clamp(r.want, 1, MostPieces);
                if (r.got < want && (session.IsFromLater(item) ? later.Count < Most : CanAskFor(database?.FindItem(item))))
                    (session.IsFromLater(item) ? later : own).Add(new CampRequest { id = r.id, item = item, want = want, got = Math.Max(0, r.got) });
            }
            foreach (var g in data?.campHeldGifts ?? new())
                if (g != null && g.count > 0 && !string.IsNullOrEmpty(g.id) && !string.IsNullOrEmpty(g.item)) held.Add(Copy(g));
            foreach (var t in data?.campTakenGifts ?? new())
                // Not "saved": after a sleep this comes from memory, and the disk may never have had it. The next answer saves once more first.
                if (t != null && t.count > 0 && !string.IsNullOrEmpty(t.id)) taken.Add(new CampTakenGift { id = t.id, count = t.count, heard = t.heard, thanked = true });
        }

        // ---- What to ask for ----

        /// <summary>The materials the player is short of for recipes they can make now, the best recipes first, with how many one making needs.</summary>
        public List<(ItemDefinition item, int need)> Short(int most)
        {
            var list = new List<(ItemDefinition item, int need)>();
            if (database == null) return list;
            foreach (var action in database.Skills.Where(s => s != null).SelectMany(s => s.Actions)
                .Where(a => a?.Skill != null && a.Ingredients.Count > 0 && a.IsUnlocked(session.Skills)).OrderByDescending(a => a.RequiredLevel))
                foreach (var input in action.Ingredients)
                {
                    if (input.item == null || !CanAskFor(input.item) || database.Count(session.Inventory, input) >= input.quantity || list.Any(l => l.item == input.item)) continue;
                    list.Add((input.item, input.quantity));
                    if (list.Count >= most) return list;
                }
            return list;
        }

        /// <summary>Items whose name fits the search: what the player has or has found, what they can gather, and materials of recipes they know. Nothing secret.</summary>
        public List<ItemDefinition> Find(string text, int most)
        {
            text = text?.Trim() ?? "";
            if (database == null || text.Length == 0) return new List<ItemDefinition>();
            var known = new HashSet<string>(database.Skills.Where(s => s != null).SelectMany(s => s.Actions).Where(a => a?.Skill != null && a.IsUnlocked(session.Skills))
                .SelectMany(a => a.Ingredients.Append(new RecipeIngredient(a.Item, 1))).Where(i => i.item != null).Select(i => i.item.Id));
            return database.AllItems.Where(i => CanAskFor(i) && i.DisplayName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
                    && (known.Contains(i.Id) || session.Inventory.Count(i.Id) > 0 || session.Statistics.HasFound(i.Id)))
                .OrderBy(i => !i.DisplayName.StartsWith(text, StringComparison.OrdinalIgnoreCase)).ThenBy(i => i.DisplayName).Take(most).ToList();
        }
    }
}
