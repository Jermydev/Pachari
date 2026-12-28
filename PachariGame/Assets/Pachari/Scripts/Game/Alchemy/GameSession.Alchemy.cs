using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The cauldrons and the brews of a profile, tied to the session.</summary>
    public partial class GameSession
    {
        /// <summary>From this version of the save on potions need water and a bottle.</summary>
        private const int CauldronVersion = 19;

        public Cauldrons Cauldrons { get; private set; }
        /// <summary>What the player drank for a fight or for work (not the health potions).</summary>
        public ActiveBrews Brews { get; } = new();

        /// <summary>A filling was taken out: the recipe, the potions and the XP.</summary>
        public event Action<SkillAction, long, long> CauldronEmptied;

        /// <summary>The player stands at the fire and brews by hand.</summary>
        public bool TendsCauldrons => Runner.Current?.Skill?.Id == Cauldrons.SkillId;

        private void WireAlchemy()
        {
            Cauldrons = new Cauldrons(Skills, Inventory, Tools) { Pay = PayFilling };
            Combat.Brews = Brews;
        }

        /// <summary>A filling counts as brewing for everything that counts it: quests, bounties, camp tasks, records and the companion.</summary>
        private void PayFilling(SkillAction recipe, int rounds)
        {
            var luck = LuckFor(Game.Cauldrons.SkillId);
            int Lucky(int percent) { int hits = 0; for (int i = 0; i < rounds && percent > 0; i++) if (GearDice.Next(100) < percent) hits++; return hits; }
            long paid = rounds + Lucky(luck.AgainPercent), xp = Runner.ExperienceFor(recipe, paid + Lucky(luck.InsightPercent));
            long potions = Runner.OutputQuantityFor(recipe, (int)Math.Min(int.MaxValue, paid * recipe.Quantity)) + (long)Lucky(luck.DoublePercent) * recipe.Quantity;
            Skills.AddXp(recipe.Skill.Id, xp);
            Inventory.Add(recipe.Item.Id, potions);
            // The goods left the bank when the cauldron was filled: those of a round that needed none come back.
            if (Lucky(luck.SavePercent) is > 0 and var free)
                foreach (var input in recipe.Ingredients)
                    if (input.item != null) Inventory.PutBack(input.item.Id, (long)free * Math.Max(1, input.quantity));
            if (GearPerkOf(recipe.Skill.Id, GearPerk.Gold) is > 0 and var gold) EarnWithWork(potions * (double)recipe.Item.BaseValue * gold / 100);
            Statistics.RecordFound(recipe.Item.Id, recipe.Skill.Id);
            Stats.Add(GameStats.CauldronsEmptied, 1);
            Stats.Add(GameStats.PotionsBrewed, potions);
            Statistics.RecordActions(recipe.Skill.Id, rounds);
            Quests.RecordAction(recipe, rounds);
            Goals.RecordAction(recipe, rounds);
            Bounties.RecordAction(recipe, rounds);
            Companions.Work(recipe.Skill.Id, rounds * (double)recipe.Duration);
            CauldronEmptied?.Invoke(recipe, potions, xp);
        }

        /// <summary>Moves the cauldrons and the brews on. Called with the game open only.</summary>
        public void TickAlchemy(float deltaSeconds, bool working)
        {
            Cauldrons.Tick(deltaSeconds, working && TendsCauldrons);
            if (Brews.GrowthPercent is > 0 and var faster) Farming.GrowDuringSurge(deltaSeconds, 1 + faster / 100.0);
            Brews.Tick(deltaSeconds, BrewWaits(true), BrewWaits(false));
        }

        /// <summary>
        /// In a raid, in the Endless Tower and in a dungeon with friends the hits and blows are reckoned without brews, and the work waits. So the
        /// time of a brew stands still there. Only the draught against the boss of that dungeon helps, for as long as the player stands, and plant food goes on in the field.
        /// </summary>
        public bool BrewWaits(bool forFights)
        {
            var brew = Brews.Running(forFights);
            if (brew == null || !Raids.IsFighting && !Tower.IsRunning) return false;
            return brew.Effect switch
            {
                BrewEffect.Growth => false,
                BrewEffect.Rule => Raids.Fighter?.IsDown != false || BossRules.Of(Raids.Fighter.Boss.Dungeon) is not { } rule || !brew.For.Contains(rule.BossId),
                _ => true,
            };
        }

        /// <summary>For the page of such a fight: "Brews do not work here. Yours waits." Empty when none waits, or when the draught for this boss works.</summary>
        public string BrewNote =>
            BrewWaits(true) || Brews.Fight == null && BrewWaits(false) ? $"Brews do not work here. Yours {(BrewWaits(true) && BrewWaits(false) ? "wait" : "waits")}." : "";

        /// <summary>The brew that would be lost if this one was drunk now, with the seconds it still has. Null when nothing is.</summary>
        public (Brew brew, double seconds)? BrewLostBy(Brew next) =>
            next != null && Brews.Running(next.IsForFights) is { } now && now != next ? (now, Brews.SecondsLeft(next.IsForFights)) : null;

        /// <summary>Drinks one bottle of a brew. False when it is none, when it is locked or when no more of it fits.</summary>
        public bool DrinkBrew(string itemId)
        {
            var brew = BrewCatalog.Of(itemId);
            if (!Brews.CanDrink(brew) || Inventory.IsLocked(itemId) || !Inventory.TryRemove(itemId, 1)) return false;
            Brews.Drink(brew);
            Stats.Add(GameStats.DrunkOf(itemId), 1);
            return true;
        }

        /// <summary>"Miner's Brew: Mining is 5% faster, 1 h 12 min left", or empty.</summary>
        public string BrewSummary(bool forFights)
        {
            var brew = Brews.Running(forFights);
            return brew == null ? "" : $"{skillDatabase?.FindItem(brew.ItemId)?.DisplayName ?? brew.ItemId}: {brew.Does}, {WillLast.Format(TimeSpan.FromSeconds(Brews.SecondsLeft(forFights)))} left{(BrewWaits(forFights) ? ", waits during this fight" : "")}";
        }

        /// <summary>The time away for the cauldrons: twice as fast for as long as the player brewed by hand meanwhile.</summary>
        private void BrewWhileAway(OfflineReport report)
        {
            var before = Cauldrons.All.Select(c => c.State).ToList();
            double all = report.TimeApplied.TotalSeconds;
            double tended = report.Action?.Skill?.Id == Game.Cauldrons.SkillId ? Math.Min(all, report.TimeActive.TotalSeconds) : 0;
            Cauldrons.Tick(tended, true);
            Cauldrons.Tick(all - tended, false);
            for (int i = 0; i < before.Count; i++)
                if (Cauldrons.All[i] is { State: CauldronState.Ready } ready) report.CauldronsReady.Add((ready.Recipe.Item, ready.Potions, before[i] != CauldronState.Ready));
        }

        /// <summary>The steps this save bought, with the new ones in place of Alchemy's old tools.</summary>
        private List<string> UpgradesNow(SaveData data)
        {
            if (AlchemyUpgrades.Exchange(data.toolUpgradeIds) is not { } now) return data.toolUpgradeIds;
            GiveGold(now.gold);
            LoadNotes.Add($"Alchemy has cauldrons now instead of tools. For the {(now.given == 1 ? "step" : $"{now.given} steps")} you had bought you own {(now.given == 1 ? "a better fire" : "a better fire and more")} already"
                + (now.gold > 0 ? $", and {now.gold:N0} gold came back to you." : "."));
            return now.ids;
        }

        private void RestoreAlchemy(SaveData data)
        {
            Cauldrons.Restore(data, skillDatabase);
            Brews.Restore(data);
            // A brew that works was drunk, also in a save from before the counters, and that stays true when it has worn off.
            foreach (var brew in new[] { Brews.Fight, Brews.Work }) if (brew != null) Stats.RaiseTo(GameStats.DrunkOf(brew.ItemId), 1);
            // In a save from before the counters, a cauldron that is empty and remembers its recipe was emptied once, if Alchemy has worked at all. With the
            // counters it may be a filling that was only taken out again.
            bool isCounted = data.gameStats?.Exists(e => e.id == GameStats.PotionsBrewed) == true;
            if (!isCounted && Stats.Get(GameStats.PotionsBrewed) > 0 && Cauldrons.All.Any(c => c.State == CauldronState.Empty && c.LastRecipe != null)) Stats.RaiseTo(GameStats.CauldronsEmptied, 1);
        }

        /// <summary>
        /// A save from before the bottles was brewing when it was closed: it gets the water and the bottles for the time away, so
        /// that work ends as it would have.
        /// </summary>
        private void SupplyOldBrew(SaveData data, SkillAction action, double awaySeconds)
        {
            if (data.version >= CauldronVersion) return;
            if (Skills.GetLevel(Game.Cauldrons.SkillId) > 1)
                LoadNotes.Add("Potions need a bottle and a Bucket of Water now, and you have a cauldron that brews by itself while you do something else. See Alchemy.");
            if (action?.Skill?.Id != Game.Cauldrons.SkillId) return;
            var added = action.Ingredients.Where(i => i.item != null && IsBrewSupply(i.item.Id)).ToList();
            long rounds = RoundsAway(action, awaySeconds);
            foreach (var herb in action.Ingredients.Except(added))
                if (herb.item != null) rounds = Math.Min(rounds, Inventory.Count(herb.item.Id) / Math.Max(1, herb.quantity));
            if (rounds <= 0 || added.Count == 0) return;
            foreach (var supply in added) Inventory.PutBack(supply.item.Id, rounds * supply.quantity);
            LoadNotes.Add($"You were brewing when you left, so {(StorySwitch.IsOn ? "Ysolde lent you" : "you were lent")} {string.Join(" and ", added.Select(s => $"{rounds * s.quantity:N0} of {s.item.DisplayName}"))}.");
        }

        /// <summary>
        /// The same for a recipe that takes something else since <see cref="NewAnimals"/>: whoever left the game at that work gets what is missing once, for as
        /// many rounds as the old recipe would have gone on. The goods it does not take any more stay in the bank.
        /// </summary>
        private void SupplyOldJob(SaveData data, SkillAction action, double awaySeconds)
        {
            if (data.version >= NewAnimals.FirstSaveVersion || action?.EarlierIngredients is not { } earlier) return;
            long rounds = RoundsAway(action, awaySeconds);
            foreach (var part in earlier) if (part.item != null) rounds = Math.Min(rounds, Inventory.Count(part.item.Id) / Math.Max(1, part.quantity));
            foreach (var part in action.Ingredients)
            {
                if (part.item == null || earlier.Any(e => e.item == part.item)) continue;
                long missing = rounds * Math.Max(1, part.quantity) - Inventory.Count(part.item.Id);
                if (missing > 0) Inventory.PutBack(part.item.Id, missing);
            }
        }

        private long RoundsAway(SkillAction action, double awaySeconds) =>
            (long)Math.Ceiling(Math.Min(awaySeconds, OfflineProgress.MaxOfflineTime.TotalSeconds) / Math.Max(.1, Runner.DurationFor(action))) + 100;

        private static readonly HashSet<string> BrewSupplies = new(StringComparer.Ordinal)
            { "water_bucket", "small_empty_vial", "small_empty_bottle", "empty_bottle", "large_empty_bottle", "great_flask" };
        internal static bool IsBrewSupply(string itemId) => BrewSupplies.Contains(itemId);
    }
}
