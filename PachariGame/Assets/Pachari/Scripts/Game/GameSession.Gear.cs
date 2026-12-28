using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What came out of opening one or more chests, geodes or hollow logs.</summary>
    public sealed class ChestOpening
    {
        public ItemDefinition Opened;
        public int Count;
        public long Gold;
        public readonly List<(ItemDefinition item, long count)> Finds = new();
        /// <summary>The uncommon, rare and legendary pieces among them.</summary>
        public readonly List<ItemDefinition> Gear = new();

        internal void Add(ItemDefinition item, long count)
        {
            if (item == null || count <= 0) return;
            int known = Finds.FindIndex(f => f.item == item);
            if (known < 0) Finds.Add((item, count)); else Finds[known] = (item, Finds[known].count + count);
        }

        private const int MostKindsTold = 5;

        /// <summary>Everything that was in it, the rarest and dearest first.</summary>
        public List<(ItemDefinition item, long count)> BestFirst() =>
            Gear.GroupBy(g => g).Select(g => (item: g.Key, count: (long)g.Count())).Concat(Finds)
                .OrderByDescending(f => WelcomeSummary.RankOf(f.item)).ThenByDescending(f => f.item.BaseValue * (double)f.count).ToList();

        /// <summary>"3 × Dusty Geode opened: Acorn Hood (Uncommon), 2× Uncut Jade, 250 gold". Of many chests only the best, and how much more there is.</summary>
        public string Summary()
        {
            var best = BestFirst();
            var parts = best.Take(best.Count == MostKindsTold + 1 ? best.Count : MostKindsTold).Select(f => (f.count > 1 ? $"{f.count:N0}× " : "") + f.item.DisplayName + (f.item.GearRarity != GearRarity.None ? $" ({f.item.Rarity})" : "")).ToList();
            int more = best.Count - parts.Count;
            if (Gold > 0) parts.Add($"{Gold:N0} gold");
            if (more > 0) parts.Add($"and {more} more kinds");
            return $"{(Count > 1 ? $"{Count:N0} × " : "")}{Opened.DisplayName} opened: {string.Join(", ", parts)}";
        }
    }

    /// <summary>The special gear: what it adds to the work of a skill, where it is found, and the finds still to be shown.</summary>
    public partial class GameSession
    {
        /// <summary>Dice for finding gear and for its gold. Tests can swap in seeded ones.</summary>
        public Random GearDice { get; set; } = new();

        /// <summary>An uncommon, rare or legendary piece was found (also while time away is played out).</summary>
        public event Action<ItemDefinition> GearFound;

        // Rare and legendary finds wait here until a screen has shown them, also over a save.
        private readonly List<string> unseenFinds = new();
        public const int MostUnseen = 20;
        public IReadOnlyList<string> UnseenFinds => unseenFinds;

        /// <summary>The next rare or legendary find to show, legendary ones first. Null when there is none.</summary>
        public ItemDefinition TakeUnseenFind()
        {
            while (unseenFinds.Count > 0)
            {
                int next = Math.Max(0, unseenFinds.FindIndex(id => skillDatabase?.FindItem(id)?.GearRarity == GearRarity.Legendary));
                string taken = unseenFinds[next];
                unseenFinds.RemoveAt(next);
                if (skillDatabase?.FindItem(taken) is { } item) return item;
            }
            return null;
        }

        /// <summary>The welcome back window lists every rare piece itself, so only the legendary ones still get their own moment.</summary>
        public void RareFindsWereShown() =>
            unseenFinds.RemoveAll(id => skillDatabase?.FindItem(id) is not { GearRarity: GearRarity.Legendary });

        /// <summary>A rare piece from a chest was shown when the lid opened. A legendary one still gets its own moment.</summary>
        public void FindWasShown(ItemDefinition piece)
        {
            if (piece is { GearRarity: GearRarity.Rare }) unseenFinds.Remove(piece.Id);
        }

        // A long time away can bring many rare pieces: they never keep a legendary one out.
        private void Wait(ItemDefinition piece)
        {
            if (piece.GearRarity == GearRarity.Legendary || piece.GearRarity == GearRarity.Rare && unseenFinds.Count < MostUnseen) unseenFinds.Add(piece.Id);
        }

        private int GearPerkOf(string skillId, GearPerk perk) => Equipment.Perk(skillId, perk, skillDatabase) + GoalPerkOf(skillId, perk);

        /// <summary>The luck of one round of work: the shop's upgrades and the gear worn in the skill. Nothing is ever free: see GearPerks.MostChance.</summary>
        public ActionLuck LuckFor(string skillId)
        {
            var luck = Tools.LuckFor(skillId);
            luck.DoublePercent = Math.Min(GearPerks.MostChance, luck.DoublePercent + GearPerkOf(skillId, GearPerk.Double));
            luck.SavePercent = Math.Min(GearPerks.MostChance, luck.SavePercent + GearPerkOf(skillId, GearPerk.Save));
            luck.SparePercent = Math.Min(GearPerks.MostChance, luck.SparePercent + GearPerkOf(skillId, GearPerk.Spare));
            luck.RarePercent += GearPerkOf(skillId, GearPerk.LuckyFinds);
            luck.GemPercent += GearPerkOf(skillId, GearPerk.Gems) / 10f;
            luck.SeedPercent = GearPerkOf(skillId, GearPerk.Seeds) / 10f;
            luck.TreasurePercent = GearPerkOf(skillId, GearPerk.Treasure);
            luck.RareTwicePercent = Math.Min(GearPerks.MostChance, GearPerkOf(skillId, GearPerk.RareTwice));
            luck.BaitSavePercent = Math.Min(GearPerks.MostChance, GearPerkOf(skillId, GearPerk.BaitSave));
            luck.LessJunkPercent = GearPerkOf(skillId, GearPerk.LessJunk);
            luck.BigFishPercent = GearPerkOf(skillId, GearPerk.BigFish);
            luck.BetterPercent = Math.Min(GearPerks.MostChance, GearPerkOf(skillId, GearPerk.Better));
            luck.AgainPercent = Math.Min(GearPerks.MostChance, GearPerkOf(skillId, GearPerk.Again));
            luck.InsightPercent = Math.Min(GearPerks.MostChance, GearPerkOf(skillId, GearPerk.Insight));
            return luck;
        }

        /// <summary>How much longer a meal lasts because of gear: that of its skill, and the cook's for every meal.</summary>
        private int MealGearPercent(string skillId) =>
            GearPerkOf(skillId, GearPerk.Meals) + (skillId == "cooking" ? 0 : GearPerkOf("cooking", GearPerk.Meals));

        private void WireGear()
        {
            Runner.Luck = LuckFor;
            Farming.Luck = () => LuckFor("farming");
            Runner.Completed += (action, count) =>
            {
                if (action?.Skill != null) FindWhileWorking(GearFinds.ForAction(action), action.Skill.Id, count);
            };
            Runner.ResourcesChanged += (action, _, deltas) =>
            {
                int percent = action?.Skill != null ? GearPerkOf(action.Skill.Id, GearPerk.Gold) : 0;
                if (percent <= 0) return;
                double worth = 0;
                foreach (var change in deltas)
                    if (change.Value.Gained > 0 && skillDatabase.FindItem(change.Key) is { } item && item.GearRarity == GearRarity.None && !item.IsChest)
                        worth += change.Value.Gained * (double)item.BaseValue;
                EarnWithWork(worth * percent / 100);
            };
            Farming.Harvested += (itemId, amount) =>
            {
                int percent = GearPerkOf("farming", GearPerk.Gold);
                if (percent > 0) EarnWithWork(amount * (double)(skillDatabase.FindItem(itemId)?.BaseValue ?? 0) * percent / 100);
            };
            Farming.HarvestCompleted += (crop, cycles, hours) =>
            {
                FindWhileWorking(GearFinds.ForHarvest(hours), "farming", cycles);
                long seeds = 0;
                float chance = GearPerkOf("farming", GearPerk.Seeds) / 10f;
                if (chance > 0) for (long n = 0; n < cycles; n++) if (GearDice.NextDouble() * 100 < chance) seeds++;
                if (seeds > 0 && Inventory.CanAdd(crop.SeedItem.Id)) Inventory.Add(crop.SeedItem.Id, seeds);
            };
        }

        // Gold from work comes in parts of a coin; what is left over is kept for the next round.
        private double workGoldLeft;
        private long workGoldAll; // since the profile was opened: the time away is told with it

        private void EarnWithWork(double gold)
        {
            workGoldLeft += gold;
            long whole = (long)workGoldLeft;
            if (whole <= 0) return;
            workGoldLeft -= whole;
            workGoldAll += whole;
            AddGold(whole);
        }

        private void FindWhileWorking(GearOdds odds, string skillId, long rounds)
        {
            if (odds.IsNone) return;
            odds = odds.Times((100 + GearPerkOf(skillId, GearPerk.Treasure)) / 100.0);
            for (long n = 0; n < rounds; n++) FindGear(odds, skillId);
        }

        /// <summary>One chance at a piece of gear. It always arrives: with a full bank it waits for a free slot. Null when nothing came up.</summary>
        /// <param name="fight">Won in a fight: half of it is for fighters.</param>
        /// <param name="outThere">Not from work: it can be work gear that never comes from work.</param>
        internal ItemDefinition FindGear(GearOdds odds, string owner, bool fight = false, bool outThere = false)
        {
            var piece = GearFinds.Roll(odds, owner, skillDatabase, GearDice, fight, fight || outThere ? HasGear : null);
            if (piece != null) GiveFoundGear(piece);
            return piece;
        }

        /// <summary>In the bank, worn, or waiting for a free slot in the bank.</summary>
        internal bool HasGear(ItemDefinition piece) => piece != null && (Inventory.Count(piece.Id) > 0 || Equipment.Wears(piece.Id) || Trade.WaitingCount(piece.Id) > 0);

        internal void GiveFoundGear(ItemDefinition piece)
        {
            if (!Inventory.CanAdd(piece.Id) || !Inventory.Add(piece.Id, 1)) Trade.GiveBack(piece.Id, 1);
            Statistics.RecordFound(piece.Id);
            Wait(piece);
            GearFound?.Invoke(piece);
        }

        // ---- For the bonus overview (XP has XpBonusSources) ----

        /// <summary>Where more speed comes from besides gear, with each part's percent.</summary>
        public List<(string source, int percent)> SpeedBonusParts(string skillId)
        {
            var parts = new List<(string, int)>
            {
                ("Mastery", MasteryPercent(skillId, GearPerk.Speed)), ("Tool upgrades", Tools.SpeedBonusFor(skillId)), ("Companion", Companions.SpeedBonusFor(skillId)),
                ("Meal", FoodActionSpeedBonusPercent(skillId)), ("Brew", Brews.SpeedFor(skillId)), ("Skill surge", SkillEvents.SpeedBonusFor(skillId)), ("Campmates", Camp.SpeedBonusFor(skillId)),
            };
            int extra = ExtraActionSpeedBonusPercent(skillId) - SkillEvents.SpeedBonusFor(skillId) - Camp.SpeedBonusFor(skillId) - Brews.SpeedFor(skillId) - MasterySpeedBonusPercent(skillId);
            if (extra > 0) parts.Add(("High level", extra));
            parts.RemoveAll(p => p.Item2 <= 0);
            return parts;
        }

        /// <summary>The same for yield.</summary>
        public List<(string source, int percent)> YieldBonusParts(string skillId)
        {
            var parts = new List<(string, int)> { ("Mastery", MasteryPercent(skillId, GearPerk.Yield)), ("Tool upgrades", Tools.YieldBonusFor(skillId)), ("Town", TownBonuses.YieldPercent(Town, skillId)) };
            parts.RemoveAll(p => p.Item2 <= 0);
            return parts;
        }

        // ---- Opening ----

        public bool CanOpen(string itemId)
        {
            if (skillDatabase?.DungeonForChest(itemId) is { } dungeon) return dungeon.CanOpen(Inventory);
            return skillDatabase?.FindItem(itemId) is { IsChest: true } chest && chest.CanOpenChest(Inventory);
        }

        /// <summary>The highest level among the fighting styles.</summary>
        public int FightLevel => Math.Max(Skills.GetLevel("melee"), Math.Max(Skills.GetLevel("ranged"), Skills.GetLevel("magic")));

        /// <summary>
        /// Opens up to this many of a dungeon chest, a chest from the sea, a geode or a hollow log, and stops when the bank is
        /// full. Null when not even one could be opened.
        /// </summary>
        public ChestOpening Open(string itemId, int most = 1)
        {
            var item = skillDatabase?.FindItem(itemId);
            var dungeon = skillDatabase?.DungeonForChest(itemId);
            if (item == null || (dungeon == null && !item.IsChest)) return null;
            var find = GearFinds.WorkFindOf(itemId);
            var opening = new ChestOpening { Opened = item };
            int twice = dungeon != null ? Math.Min(GearPerks.MostChance, GearPerkOf(GearFinds.Fighters, GearPerk.ChestLoot)) : 0;
            while (opening.Count < most)
            {
                if (dungeon != null)
                {
                    if (!dungeon.TryOpen(Inventory, out var found)) break;
                    long count = found.quantity;
                    if (twice > 0 && GearDice.Next(100) < twice && Inventory.Add(found.item.Id, count)) count *= 2;
                    opening.Add(found.item, count);
                }
                else
                {
                    var found = item.OpenChest(Inventory, GearDice);
                    if (found.Count == 0) break;
                    foreach (var (loot, count) in found) opening.Add(loot, count);
                }
                opening.Count++;
                if (find != null) opening.Gold += GearDice.Next(find.LeastGold, find.MostGold + 1);
                var odds = dungeon != null ? GearFinds.ChestOf(dungeon, FightLevel) : find != null ? GearFinds.Opening : default;
                if (FindGear(odds, GearFinds.OwnerIn(find, GearDice), fight: dungeon != null) is { } piece) opening.Gear.Add(piece);
            }
            if (opening.Count == 0) return null;
            AddGold(opening.Gold);
            return opening;
        }

        // ---- Save ----

        private readonly List<string> laterUnseen = new(); // finds this game does not know (IsFromLater): the one that does shows them

        private void SaveGear(SaveData data) => data.gearUnseen.AddRange(unseenFinds.Concat(laterUnseen));

        private void RestoreGear(SaveData data)
        {
            unseenFinds.Clear();
            if (data?.gearUnseen == null) return;
            foreach (string id in data.gearUnseen)
                if (skillDatabase?.FindItem(id) is { } item) Wait(item);
                else if (IsFromLater(id) && laterUnseen.Count < MostUnseen) laterUnseen.Add(id);
        }
    }
}
