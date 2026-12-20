using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Items;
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

    /// <summary>Short-lived, limited stock for the wandering Gloam Peddler.</summary>
    public sealed class TravelingMerchant
    {
        internal const string RelicId = "gloamward_charm";
        public const float VisitDurationSeconds = 150f;
        private const float MinimumArrivalSeconds = 300f;
        private const float MaximumArrivalSeconds = 720f;

        private readonly GameSession player;

        private void RollStock()
        {
            if (database == null || player == null) return;
            var pool = new List<TravelingMerchantOffer>();
            var seen = new HashSet<string>();
            var exclusive = new HashSet<string>(database.Dungeons.SelectMany(d => d.ChestDrops)
                .Where(d => d.Item != null && d.Item.IsEquipment).Select(d => d.Item.Id));

            void Consider(ItemDefinition item, string source, int level)
            {
                // Ammo is not gear (one per owner) and not a plain supply: the merchant leaves it to the fletcher.
                if (item == null || item.IsAmmo || item.GearRarity != GearRarity.None || item.BaseValue <= 0 || exclusive.Contains(item.Id) ||
                    item.Id.StartsWith("elite_", StringComparison.Ordinal) || seen.Contains(item.Id)) return;
                bool gear = item.IsEquipment;
                string skill = gear ? item.EquipmentSkillId : source;
                if (gear) level = item.RequiredSkillLevel;
                int current = skill == "combat" ? player.Combat.CombatLevel : player.Skills.GetLevel(skill);
                if (Math.Abs(level - current) > 5) return;
                if (gear && (player.Inventory.Count(item.Id) > 0 || player.Equipment.Wears(item.Id))) return;
                seen.Add(item.Id);
                int quantity = gear ? 1 : item.HealingAmount > 0 || item.HasSkillBuff ? 3 : 12;
                bool relic = item.Id == RelicId;
                int price = relic ? 375000 : gear ? Math.Max(item.BaseValue * 5, 25 + level * level * 2)
                    : Math.Max(1, item.BaseValue) * quantity * 3;
                string title = skill == "combat" ? "Combat" : database.Get(skill)?.DisplayName ?? skill;
                string detail = gear ? $"{title} Lv {level} · {item.EquipmentSlot}" : $"{quantity} × {item.DisplayName} · {title} Lv {level}";
                if (gear && level > current) detail += $" · need {level-current} more";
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
            if (UnityEngine.Random.value < .15f)
            {
                Consider(database.FindItem(RelicId), "combat", 30);
                var charm = pool.Find(o => o.Item.Id == RelicId);
                if (charm != null) { offers.Add(charm); return; }
            }
            Draw(pool);
        }

        /// <summary>Sometimes he has one rare piece of gear with him, seldom a legendary one, for a fixed price.</summary>
        private void BringSpecialPiece()
        {
            if (database == null || player == null) return;
            var piece = GearFinds.MerchantPiece(database, most => UnityEngine.Random.Range(0, most));
            if (piece == null || player.Inventory.Count(piece.Id) > 0 || player.Equipment.Wears(piece.Id)) return;
            string owner = piece.EquipmentSkillId == GearFinds.Fighters ? "Combat" : database.Get(piece.EquipmentSkillId)?.DisplayName ?? piece.EquipmentSkillId;
            offers.Insert(0, new TravelingMerchantOffer(piece, GearFinds.MerchantPrice(piece.GearRarity), 1, 1, piece.Rarity.ToUpperInvariant(),
                piece.RequiredSkillLevel > 1 ? $"{owner} Lv {piece.RequiredSkillLevel} · {GearPerks.SlotWord(piece.EquipmentSlot)}" : $"{owner} · {GearPerks.SlotWord(piece.EquipmentSlot)}"));
        }

        private readonly SkillDatabase database;
        private readonly List<TravelingMerchantOffer> offers = new();
        private float arrivalRemaining;
        private float visitRemaining;

        public event Action Changed;
        public bool IsPresent { get; private set; }
        public float SecondsRemaining => IsPresent ? Mathf.Max(0, visitRemaining) : 0;
        public IReadOnlyList<TravelingMerchantOffer> Offers => offers;

        public TravelingMerchant(SkillDatabase database, GameSession player)
        {
            this.database = database;
            this.player = player;
            ScheduleNextVisit();
        }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0) return;
            if (IsPresent)
            {
                visitRemaining -= deltaSeconds;
                if (visitRemaining <= 0)
                {
                    IsPresent = false;
                    visitRemaining = 0;
                    offers.Clear();
                    ScheduleNextVisit();
                    Changed?.Invoke();
                }
                return;
            }

            arrivalRemaining -= deltaSeconds;
            if (arrivalRemaining <= 0) ForceAppear();
        }

        /// <summary>Development hook for testing the merchant without waiting for a random arrival.</summary>
        public void ForceAppear()
        {
            offers.Clear();
            RollStock();
            BringSpecialPiece();
            IsPresent = true;
            visitRemaining = VisitDurationSeconds;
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

        private void ScheduleNextVisit() => arrivalRemaining = UnityEngine.Random.Range(MinimumArrivalSeconds, MaximumArrivalSeconds);
    }
}
