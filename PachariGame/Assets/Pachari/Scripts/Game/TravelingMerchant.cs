using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    public sealed class TravelingMerchantOffer
    {
        public ItemDefinition Item { get; }
        public int GoldCost { get; }
        public int UnitsPerPurchase { get; }
        public int StockRemaining { get; internal set; }
        public string Rarity { get; }
        public string Detail { get; }

        internal TravelingMerchantOffer(ItemDefinition item, int goldCost, int unitsPerPurchase, int stock, string rarity, string detail)
        {
            Item = item;
            GoldCost = goldCost;
            UnitsPerPurchase = unitsPerPurchase;
            StockRemaining = stock;
            Rarity = rarity;
            Detail = detail;
        }
    }

    /// <summary>
    /// The wandering Gloam Peddler. He comes by about once an hour and stays a quarter of an hour, with a small stock that
    /// changes with every visit. Nothing the player does sends him away: the visit only runs down while the profile is open,
    /// it is saved with the profile, and when the road brings him while the game is closed he waits until the player is back.
    /// </summary>
    public sealed class TravelingMerchant
    {
        internal const string RelicId = "gloamward_charm";
        internal const int RelicLevel = 30, RelicPrice = 375_000;
        /// <summary>Long enough to catch him between two looks at a game that mostly runs by itself.</summary>
        public const float VisitDurationSeconds = 900f;
        /// <summary>From the end of one visit to the next. Seldom enough that each visit is an event.</summary>
        public const float MinimumArrivalSeconds = 2700f, MaximumArrivalSeconds = 5400f;
        /// <summary>A profile that has never seen him does not wait an hour for the first visit.</summary>
        public const float MinimumFirstArrivalSeconds = 600f, MaximumFirstArrivalSeconds = 1200f;
        /// <summary>How often his own charm is in the cart, as long as the player does not have it.</summary>
        public const float RelicChance = .4f;

        /// <summary>His goods are of about the player's own level. Only his charm waits for a player who has grown past it.</summary>
        internal const int LevelRange = 5;
        /// <summary>Whether his own charm can be in the cart of a player of this combat level.</summary>
        internal static bool SellsRelicAt(int combatLevel) => combatLevel >= RelicLevel - LevelRange;

        private readonly GameSession player;
        private readonly SkillDatabase database;
        private readonly List<TravelingMerchantOffer> offers = new();
        private float arrivalRemaining;
        private float visitRemaining;
        // The road brought him while the game was closed: he stands outside until the game runs again.
        private bool waitsOutside;

        public event Action Changed;
        public bool IsPresent { get; private set; }
        /// <summary>This visit began when the player came back: he had come while the game was closed, and waited.</summary>
        public bool Waited { get; private set; }
        public float SecondsRemaining => IsPresent ? Mathf.Max(0, visitRemaining) : 0;
        /// <summary>Seconds until he comes; 0 while he is here.</summary>
        public float SecondsUntilArrival => IsPresent ? 0 : Mathf.Max(0, arrivalRemaining);
        public IReadOnlyList<TravelingMerchantOffer> Offers => offers;

        /// <summary>The best special piece still in his cart that the player can pay: Rare or Legendary, else None.</summary>
        public GearRarity BestPiece
        {
            get
            {
                var best = GearRarity.None;
                foreach (var offer in offers)
                    if (offer.StockRemaining > 0 && offer.GoldCost <= player.Gold && offer.Item.GearRarity > best) best = offer.Item.GearRarity;
                return best;
            }
        }

        public TravelingMerchant(SkillDatabase database, GameSession player)
        {
            this.database = database;
            this.player = player;
            arrivalRemaining = UnityEngine.Random.Range(MinimumFirstArrivalSeconds, MaximumFirstArrivalSeconds);
        }

        /// <summary>Time with the profile open. Only this runs a visit down.</summary>
        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0) return;
            if (IsPresent)
            {
                visitRemaining -= deltaSeconds;
                if (visitRemaining <= 0) Leave();
                return;
            }

            arrivalRemaining -= deltaSeconds;
            if (arrivalRemaining <= 0) ForceAppear();
        }

        /// <summary>He arrives now with a new stock. Also the development hook for testing him without waiting.</summary>
        public void ForceAppear()
        {
            offers.Clear();
            laterOffers.Clear();
            RollStock();
            BringSpecialPiece();
            IsPresent = true;
            Waited = waitsOutside;
            waitsOutside = false;
            visitRemaining = VisitDurationSeconds;
            Changed?.Invoke();
        }

        private void Leave()
        {
            IsPresent = Waited = false;
            visitRemaining = 0;
            offers.Clear();
            laterOffers.Clear();
            arrivalRemaining = UnityEngine.Random.Range(MinimumArrivalSeconds, MaximumArrivalSeconds);
            Changed?.Invoke();
        }

        public bool TryPurchase(string itemId, GameSession session)
        {
            if (!IsPresent || session == null) return false;
            var offer = offers.Find(candidate => candidate.Item != null && candidate.Item.Id == itemId);
            if (offer == null || offer.StockRemaining <= 0) return false;
            if (!session.BuyMerchantOffer(offer.Item.Id, offer.UnitsPerPurchase, offer.GoldCost, database)) return false;
            offer.StockRemaining--;
            Changed?.Invoke();
            return true;
        }

        private void RollStock()
        {
            if (database == null || player == null) return;
            var pool = new List<TravelingMerchantOffer>();
            var seen = new HashSet<string>();
            var exclusive = new HashSet<string>(database.Dungeons.SelectMany(d => d.ChestDrops)
                .Where(d => d.Item != null && d.Item.IsEquipment).Select(d => d.Item.Id));

            // What the shop sells too costs no less here.
            var shopGear = ShopCatalog.GetOffers(database).Where(o => o.Item.IsEquipment).ToDictionary(o => o.Item.Id, o => o.GoldCost);

            void Consider(ItemDefinition item, string source, int level)
            {
                // Ammo is not gear (one per owner) and not a plain supply: the merchant leaves it to the fletcher.
                if (item == null || item.IsAmmo || item.GearRarity != GearRarity.None || item.BaseValue <= 0 || exclusive.Contains(item.Id) ||
                    item.Id.StartsWith("elite_", StringComparison.Ordinal) || seen.Contains(item.Id)) return;
                bool gear = item.IsEquipment;
                string skill = gear ? item.WearStyle ?? item.EquipmentSkillId : source; // armour goes by the level of its style
                if (gear) level = item.RequiredSkillLevel;
                int made = gear ? item.GearLevel : level; // the price goes by what it is, not by when it can be worn
                int current = skill == "combat" ? player.Combat.CombatLevel : player.Skills.GetLevel(skill);
                bool relic = item.Id == RelicId;
                if (!(relic ? SellsRelicAt(current) : Math.Abs(level - current) <= LevelRange) || player.WhyNotSold(item).Length > 0) return;
                if (gear && (player.Inventory.Count(item.Id) > 0 || player.Equipment.Wears(item.Id))) return;
                seen.Add(item.Id);
                int quantity = gear ? 1 : item.HealingAmount > 0 || item.HasSkillBuff ? 3 : 12;
                int price = relic ? RelicPrice : gear ? Math.Max(item.BaseValue * 5, 25 + made * made * 2)
                    : ShopCatalog.PotionPrice(database, item) * quantity ?? Math.Max(1, item.BaseValue) * quantity * 3;
                if (gear && shopGear.TryGetValue(item.Id, out int shopPrice)) price = Math.Max(price, shopPrice);
                string title = skill == "combat" ? "Combat" : database.Get(skill)?.DisplayName ?? skill;
                string detail = gear ? $"{title} Lv {level} · {item.EquipmentSlot}" : $"{quantity} × {item.DisplayName} · {title} Lv {level}";
                if (gear && level > current) detail += level - current == 1 ? " · you need 1 more level" : $" · you need {level - current} more levels";
                pool.Add(new TravelingMerchantOffer(item, price, quantity, gear ? 1 : 2,
                    relic ? "MYTHIC" : gear ? "EQUIPMENT" : "SUPPLIES", detail));
            }

            foreach (var skill in database.Skills)
            {
                if (skill.Id == "farming" || skill.Group == SkillGroup.Combat) continue;
                foreach (var action in skill.Actions)
                {
                    if (action == null || action.Category == "Relics" || action.CatchesFromTool) continue;
                    var item = action.Item;
                    if (item == null || item.EquipmentSkillId == "farming") continue;
                    if (item.IsEquipment || item.HasSkillBuff || item.HealingAmount > 0 ||
                        skill.Group == SkillGroup.Gathering || action.Category == "Smelting")
                        Consider(item, skill.Id, action.RequiredLevel);
                }
            }
            // One equipment pick and one supply pick when possible. The third is unrestricted.
            void Draw(List<TravelingMerchantOffer> choices)
            {
                if (choices.Count == 0) return;
                var pick = choices[UnityEngine.Random.Range(0, choices.Count)];
                offers.Add(pick);
                pool.Remove(pick);
            }
            Draw(pool.FindAll(o => o.Item.IsEquipment));
            Draw(pool.FindAll(o => !o.Item.IsEquipment));
            if (UnityEngine.Random.value < RelicChance)
            {
                Consider(database.FindItem(RelicId), "combat", RelicLevel);
                var charm = pool.Find(o => o.Item.Id == RelicId);
                if (charm != null) { offers.Add(charm); return; }
            }
            Draw(pool);
        }

        /// <summary>Sometimes he has one rare piece of gear with him, seldom a legendary one, for a fixed price.</summary>
        private void BringSpecialPiece()
        {
            if (database == null || player == null) return;
            var piece = GearFinds.MerchantPiece(database, most => UnityEngine.Random.Range(0, most), player == null ? null : player.HasGear);
            if (piece == null || player.Inventory.Count(piece.Id) > 0 || player.Equipment.Wears(piece.Id)) return;
            string owner = piece.EquipmentSkillId == GearFinds.Fighters ? "Combat" : database.Get(piece.EquipmentSkillId)?.DisplayName ?? piece.EquipmentSkillId;
            offers.Insert(0, new TravelingMerchantOffer(piece, GearFinds.MerchantPrice(piece.GearRarity), 1, 1, piece.Rarity.ToUpperInvariant(),
                piece.RequiredSkillLevel > 1 ? $"{owner} Lv {piece.RequiredSkillLevel} · {GearPerks.SlotWord(piece.EquipmentSlot)}" : $"{owner} · {GearPerks.SlotWord(piece.EquipmentSlot)}"));
        }

        // ---- Saving: leaving the profile, closing the game or a sleeping PC never ends a visit ----

        // What lies in his cart that this game does not know (GameSession.IsFromLater). Not shown, but in the save until his visit is over.
        private readonly List<MerchantOfferEntry> laterOffers = new();

        public void Save(SaveData data)
        {
            data.merchantSaved = true;
            data.merchantWaited = Waited;
            data.merchantArrivalIn = Mathf.CeilToInt(SecondsUntilArrival);
            data.merchantVisitLeft = Mathf.CeilToInt(SecondsRemaining);
            data.merchantOffers.Clear();
            foreach (var offer in offers)
                data.merchantOffers.Add(new MerchantOfferEntry { id = offer.Item.Id, rarity = offer.Rarity, detail = offer.Detail,
                    cost = offer.GoldCost, units = offer.UnitsPerPurchase, stock = offer.StockRemaining });
            data.merchantOffers.AddRange(laterOffers);
        }

        /// <summary>
        /// Takes up where the save stopped. A visit that was going on has as much time left as it had. Time away brings the next
        /// visit nearer, but he never comes and goes unseen: he waits, and his visit begins when the game runs again.
        /// </summary>
        public void Restore(SaveData data, double awaySeconds)
        {
            if (data == null) return;
            if (data.merchantSaved)
            {
                offers.Clear();
                laterOffers.Clear();
                laterOffers.AddRange((data.merchantOffers ?? new List<MerchantOfferEntry>()).Where(o => player.IsFromLater(o.id)));
                foreach (var entry in data.merchantOffers ?? new List<MerchantOfferEntry>())
                    if (database?.FindItem(ReplacedItems.NameNow(entry.id)) is { } item && entry.cost > 0 && entry.units > 0
                        && player.WhyNotSold(item).Length == 0) // his cart can be from before the strong potions were only for brewers
                        offers.Add(new TravelingMerchantOffer(item, entry.cost, entry.units, Math.Max(0, entry.stock), entry.rarity ?? "", entry.detail ?? ""));
                IsPresent = data.merchantVisitLeft > 0;
                Waited = IsPresent && data.merchantWaited;
                visitRemaining = IsPresent ? Mathf.Min(data.merchantVisitLeft, VisitDurationSeconds) : 0;
                if (!IsPresent) arrivalRemaining = Mathf.Clamp(data.merchantArrivalIn, 0, MaximumArrivalSeconds);
            }
            if (IsPresent || awaySeconds < 1) return;
            arrivalRemaining -= (float)Math.Min(awaySeconds, MaximumArrivalSeconds);
            if (arrivalRemaining > 0) return;
            arrivalRemaining = 0;
            waitsOutside = true;
        }
    }
}
