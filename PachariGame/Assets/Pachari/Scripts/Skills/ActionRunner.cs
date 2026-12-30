using System;
using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>Exact item quantities consumed and produced by one completed action batch.</summary>
    public readonly struct ActionResourceDelta
    {
        public long Consumed { get; }
        public long Gained { get; }

        public ActionResourceDelta(long consumed, long gained)
        { Consumed = consumed; Gained = gained; }
    }

    /// <summary>Runs the active action, applying its recipe and the selected skill's equipment bonuses.</summary>
    public class ActionRunner
    {
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly EquipmentLoadout equipment;
        private readonly SkillDatabase database;
        private readonly System.Action beforeStart;
        private readonly Func<string, int> foodXpBonus;
        private readonly Func<string, int> foodActionSpeedBonus;
        private readonly Func<string, int> extraXpBonus;
        private readonly Func<string, int> rewardXpBonus;
        private readonly Func<string, int> extraActionSpeedBonus;
        private readonly Func<string, int> extraYieldBonus;

        public SkillAction Current { get; private set; }
        /// <summary>Dice for catch tables. Tests can swap in a seeded one.</summary>
        public System.Random Random { get; set; } = new();
        public double Elapsed { get; private set; }
        /// <summary>What the shop's upgrades add to a skill's actions; set by the session.</summary>
        public Func<string, ActionLuck> Luck { get; set; }
        /// <summary>"Stop after" goals; set by the session.</summary>
        public WorkGoals Goals { get; set; }
        private ActionLuck LuckFor(SkillAction action) => action?.Skill != null && Luck != null ? Luck(action.Skill.Id) : default;
        public float CurrentDuration => DurationFor(Current);
        public float Progress => Current == null ? 0f : Mathf.Clamp01((float)(Elapsed / CurrentDuration));
        public event System.Action<SkillAction> CurrentChanged;
        public event System.Action<SkillAction, int> Completed;
        /// <summary>Real seconds the rounds just finished took, at the speed they were done with: their XP may have raised it since.</summary>
        public double FinishedSeconds { get; private set; }
        public event System.Action<SkillAction, int, System.Collections.Generic.IReadOnlyDictionary<string, ActionResourceDelta>> ResourcesChanged;
        public event System.Action<SkillAction> BankFull;
        public event System.Action<SkillAction> MaterialsMissing;
        public event System.Action<SkillAction> ToolMissing;
        /// <summary>A cast stopped because the rod in the Tool slot was swapped while fishing.</summary>
        public event System.Action<SkillAction> ToolSwapped;
        // The rod a cast started with: swapping it stops the cast.
        private string startedToolId;

        public ActionRunner(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment = null, SkillDatabase database = null,
            System.Action beforeStart = null, Func<string, int> foodXpBonus = null, Func<string, int> foodActionSpeedBonus = null,
            Func<string, int> extraXpBonus = null, Func<string, int> extraActionSpeedBonus = null, Func<string, int> extraYieldBonus = null,
            Func<string, int> rewardXpBonus = null)
        {
            this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database;
            this.beforeStart = beforeStart; this.foodXpBonus = foodXpBonus; this.foodActionSpeedBonus = foodActionSpeedBonus;
            this.extraXpBonus = extraXpBonus; this.extraActionSpeedBonus = extraActionSpeedBonus; this.extraYieldBonus = extraYieldBonus;
            this.rewardXpBonus = rewardXpBonus;
        }

        /// <summary>The effective interval for an action with the player's current bonuses.</summary>
        public float DurationFor(SkillAction action)
        {
            if (action?.Skill == null) return 0;
            int speed = (equipment?.ActionSpeedBonusPercent(action.Skill.Id, database) ?? 0) +
                        (foodActionSpeedBonus?.Invoke(action.Skill.Id) ?? 0) +
                        (extraActionSpeedBonus?.Invoke(action.Skill.Id) ?? 0);
            // A cast lasts as long as the rod waits for a bite; bait can make fish bite sooner.
            float baseDuration = action.CatchesFromTool
                ? CatchOdds.BiteSeconds(CatchToolFor(action), BaitFor(action), action.Duration)
                : action.Duration;
            return Mathf.Max(0.1f, baseDuration * (1f - Mathf.Clamp(speed, 0, 80) / 100f));
        }

        /// <summary>Expected XP for one or more completions, used by forecasts.</summary>
        public long ExperienceFor(SkillAction action, long completions = 1)
            => ExperienceFor(action, completions, extraXpBonus);

        private long ExperienceForReward(SkillAction action, long completions) =>
            ExperienceFor(action, completions, rewardXpBonus ?? extraXpBonus);

        private long ExperienceFor(SkillAction action, long completions, Func<string, int> bonusProvider)
        {
            if (action?.Skill == null || completions <= 0) return 0;
            int bonus = XpBonusPercent(action.Skill.Id, bonusProvider);
            // A cast gives the XP of whatever it catches, so forecasts use the rod's average.
            if (action.CatchesFromTool)
                return (long)Math.Round(completions * CatchOdds.ExpectedXp(CatchTableFor(action), BaitFor(action)) * (100 + bonus) / 100.0,
                    MidpointRounding.AwayFromZero);
            return BoostedAmount(completions, action.XpFor(skills), bonus);
        }

        private int XpBonusPercent(string skillId, Func<string, int> bonusProvider) =>
            (equipment?.SkillXpBonusPercent(skillId, database) ?? 0) +
            (foodXpBonus?.Invoke(skillId) ?? 0) +
            (bonusProvider?.Invoke(skillId) ?? 0);

        /// <summary>The tool in the action's Tool slot, or null.</summary>
        public ItemDefinition EquippedTool(SkillAction action)
        {
            if (action?.Skill == null || equipment == null || database == null) return null;
            return database.FindItem(equipment.GetItemId(action.Skill.Id, EquipmentSlot.Tool));
        }

        /// <summary>For a cast: the equipped tool, when it has a catch table.</summary>
        public ItemDefinition CatchToolFor(SkillAction action)
        {
            if (action == null || !action.CatchesFromTool) return null;
            var tool = EquippedTool(action);
            return tool != null && tool.IsFishingRod && tool.ToolTier >= action.RequiredToolTier ? tool : null;
        }

        /// <summary>For a cast: what the equipped rod can bring up here, or an empty table.</summary>
        public IReadOnlyList<CatchEntry> CatchTableFor(SkillAction action)
        {
            var tool = CatchToolFor(action);
            return tool != null ? action.CatchTableFor(tool.ToolTier) : Array.Empty<CatchEntry>();
        }

        /// <summary>For a cast: the bait in the skill's Bait slot, while the bank still holds some.</summary>
        public ItemDefinition BaitFor(SkillAction action)
        {
            if (action == null || !action.CatchesFromTool || equipment == null || database == null || action.Skill == null) return null;
            var bait = database.FindItem(equipment.GetItemId(action.Skill.Id, EquipmentSlot.Bait));
            return bait != null && bait.IsBait && inventory.Count(bait.Id) > 0 ? bait : null;
        }

        /// <summary>Everything the action can put in the bank: its item, byproducts and possible catches.</summary>
        public IEnumerable<ItemDefinition> OutputsOf(SkillAction action)
        {
            if (action == null) yield break;
            var seen = new HashSet<ItemDefinition>();
            if (action.Item != null && seen.Add(action.Item)) yield return action.Item;
            foreach (var drop in action.Byproducts)
                if (drop.item != null && seen.Add(drop.item)) yield return drop.item;
            foreach (var drop in action.ChanceDrops)
                if (drop.item != null && seen.Add(drop.item)) yield return drop.item;
            foreach (var table in action.RodTables)
                if (table?.catches != null)
                    foreach (var entry in table.catches)
                    if (entry.item != null && seen.Add(entry.item)) yield return entry.item;
        }

        /// <summary>What gear, upgrades or Mastery can add to a round beside that: the next better kind, a gem and a seed.</summary>
        public IEnumerable<ItemDefinition> ExtrasOf(SkillAction action)
        {
            if (action == null) yield break;
            if (NextBetter(action)?.Item is { } better) yield return better;
            if (database?.FindItem(GemFor(action.RequiredLevel)) is { } gem) yield return gem;
            if (SeedFor(action.RequiredLevel, database) is { } seed) yield return seed;
        }

        /// <summary>Output quantity for one action, including the currently equipped yield bonus.</summary>
        public long OutputQuantityFor(SkillAction action, int quantity)
        {
            if (action?.Skill == null || quantity <= 0) return 0;
            int yield = (equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0) +
                        (extraYieldBonus?.Invoke(action.Skill.Id) ?? 0);
            return quantity + quantity * yield / 100; // a preview: whole numbers only
        }

        /// <summary>True if the bank can take everything one completion gives: the item and any byproducts.</summary>
        public bool HasRoomFor(SkillAction action)
        {
            if (action == null) return true;
            if (action.CatchesFromTool)
            {
                // A cast can bring up anything on the table: it can start while there's a free slot,
                // or while everything it could catch already has one.
                if (inventory.UsedSlots < inventory.Capacity) return true;
                foreach (var entry in CatchTableFor(action))
                    if (entry.item != null && inventory.NeedsNewSlot(entry.item.Id)) return false;
                return true;
            }
            if (action.Byproducts.Count == 0) return action.Item == null || inventory.CanAdd(action.Item.Id);
            return inventory.HasSlotsFor(NewSlotsFor(action));
        }

        // Each output the bank doesn't hold yet needs a free slot of its own.
        private int NewSlotsFor(SkillAction action)
        {
            int newSlots = 0;
            if (action.Item != null && inventory.NeedsNewSlot(action.Item.Id)) newSlots++;
            for (int i = 0; i < action.Byproducts.Count; i++)
            {
                var drop = action.Byproducts[i].item;
                if (drop == null || drop == action.Item || !inventory.NeedsNewSlot(drop.Id)) continue;
                bool counted = false;
                for (int j = 0; j < i; j++) counted |= action.Byproducts[j].item == drop;
                if (!counted) newSlots++;
            }
            return newSlots;
        }
        /// <summary>How many of an ingredient may be used up: what the bank holds, but never a locked stack. For "any fish", all the fish of that tier together.</summary>
        private long Have(RecipeIngredient ingredient) =>
            ingredient.fishTier > 0 && database != null ? database.CountUsable(inventory, ingredient) : (inventory.IsLocked(ingredient.item.Id) ? 0 : inventory.Count(ingredient.item.Id));

        private void TakeIngredient(RecipeIngredient ingredient, long amount, System.Action<string, long> taken)
        {
            if (ingredient.fishTier > 0 && database != null) database.TryTake(inventory, ingredient, amount, taken);
            else if (inventory.TryRemove(ingredient.item.Id, amount)) taken(ingredient.item.Id, amount);
        }

        /// <summary>
        /// How many times the bank's materials let this action run, and the ingredient that runs out first.
        /// long.MaxValue when it needs nothing. Counts the rounds that upgrades let run without materials, on average.
        /// </summary>
        public long CompletionsPossible(SkillAction action, out string limitingName)
        {
            limitingName = null;
            long most = long.MaxValue;
            if (action == null) return most;
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                long times = Have(ingredient) / System.Math.Max(1, ingredient.quantity);
                if (times >= most) continue;
                most = times;
                limitingName = ingredient.DisplayName;
            }
            int save = MadeOnce(action) ? 0 : LuckFor(action).SavePercent;
            return save > 0 && most < long.MaxValue ? most * 100 / (100 - save) : most;
        }

        public bool HasMaterials(SkillAction action)
        {
            if (action == null) return false;
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item == null || Have(ingredient) < Mathf.Max(1, ingredient.quantity)) return false;
            return true;
        }

        /// <summary>The name of an ingredient of this action that sits in the bank but is locked, or null. A locked item is never used up.</summary>
        public string LockedMaterial(SkillAction action)
        {
            if (action == null) return null;
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                string name = ingredient.fishTier > 0 && database != null
                    ? database.LockedIngredient(inventory, ingredient)
                    : inventory.IsLocked(ingredient.item.Id) && inventory.Count(ingredient.item.Id) > 0 ? ingredient.item.DisplayName : null;
                if (name != null && Have(ingredient) < System.Math.Max(1, ingredient.quantity)) return name;
            }
            return null;
        }

        /// <summary>True if the action needs no tool, or the skill's Tool slot holds one of a high enough tier.</summary>
        public bool HasTool(SkillAction action)
        {
            if (action?.Skill?.Id == "magic")
            {
                var weapon = database?.FindItem(equipment?.GetItemId("magic", EquipmentSlot.Tool));
                return weapon != null && weapon.EquipmentSkillId == "magic" && weapon.CombatPower > 0
                    && weapon.ToolTier >= action.RequiredToolTier;
            }
            if (action == null || action.RequiredToolTier <= 0) return true;
            if (equipment == null || database == null || action.Skill == null) return false;
            var tool = EquippedTool(action);
            if (tool == null || tool.ToolTier < action.RequiredToolTier) return false;
            // A cast also needs a rod with something to catch.
            return !action.CatchesFromTool || CatchTableFor(action).Count > 0;
        }

        public bool TryStart(SkillAction action)
        {
            if (action == null || !HasRoomFor(action) || !HasMaterials(action) || !HasTool(action)) return false;
            return Begin(action, 0);
        }
        public bool TryResume(SkillAction action, double elapsed) => action != null
            && (action.Skill?.Id != "magic" || HasTool(action))
            && Begin(action, System.Math.Clamp(elapsed, 0, System.Math.Max(action.Duration, DurationFor(action))));

        private bool Begin(SkillAction action, double elapsed)
        {
            if (action == null || action.Skill == null || !action.IsUnlocked(skills)) return false;
            beforeStart?.Invoke();
            startedToolId = action.CatchesFromTool ? EquippedTool(action)?.Id : null;
            Current = action; Elapsed = elapsed; CurrentChanged?.Invoke(Current); return true;
        }
        public void Stop()
        {
            if (Current == null) return;
            Current = null; Elapsed = 0; CurrentChanged?.Invoke(null);
        }

        public int Tick(double deltaSeconds)
        {
            if (Current == null || deltaSeconds <= 0) return 0;
            // Swapping rods mid-cast stops fishing straight away; the next cast starts with the new rod.
            if (Current.CatchesFromTool)
            {
                string nowId = EquippedTool(Current)?.Id;
                if (nowId != startedToolId)
                {
                    var stopped = Current; Stop();
                    if (nowId == null) ToolMissing?.Invoke(stopped); else ToolSwapped?.Invoke(stopped);
                    return 0;
                }
            }
            Elapsed += deltaSeconds;
            double duration = CurrentDuration;
            if (Elapsed < duration) return 0;
            if (!HasTool(Current)) { var blocked = Current; Stop(); ToolMissing?.Invoke(blocked); return 0; }
            if (!HasRoomFor(Current)) { var blocked = Current; Stop(); BankFull?.Invoke(blocked); return 0; }

            var action = Current;
            long due = (long)System.Math.Floor(Elapsed / duration);
            if (Goals?.For(action.Id) == null) return RunRounds(action, due, duration);
            // With a goal the rounds run in small batches, and one by one close to it.
            int total = 0;
            while (due > 0 && Current == action)
            {
                long batch = System.Math.Min(due, Goals.SafeRounds(action.Id, MostMadePerRound(action), MostXpPerRound(action)));
                if (batch <= 0) { StopAtGoal(action); break; } // the level came from somewhere else
                int did = RunRounds(action, batch, duration);
                if (did <= 0) break;
                total += did;
                due -= did;
            }
            return total;
        }

        private void StopAtGoal(SkillAction action)
        {
            Stop();
            Goals.Finish(action.Id);
        }

        // With all the luck there is: a round that counts twice, a double yield and a better kind.
        private long MostMadePerRound(SkillAction action)
        {
            if (!action.CatchesFromTool && action.Item == null) return 1;
            long each = action.CatchesFromTool ? 3 : 4L * System.Math.Max(1, action.Quantity);
            int yield = (equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0) + (extraYieldBonus?.Invoke(action.Skill.Id) ?? 0);
            return each * 2 + each * System.Math.Max(0, yield) / 100 + 1;
        }

        private long MostXpPerRound(SkillAction action)
        {
            if (!action.CatchesFromTool) return ExperienceForReward(action, 3) + 1;
            double best = 0;
            foreach (var entry in CatchTableFor(action)) best = System.Math.Max(best, entry.xp);
            return (long)(3 * best * (100 + XpBonusPercent(action.Skill.Id, rewardXpBonus ?? extraXpBonus)) / 100) + 1;
        }

        private int RunRounds(SkillAction action, long completions, double duration)
        {
            var luck = LuckFor(action);
            // Rounds that use materials up to now; with a chance to use none, the bank lasts for more rounds than it holds.
            long paid = completions, stock = long.MaxValue;
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null)
                    stock = System.Math.Min(stock, Have(ingredient) / System.Math.Max(1, ingredient.quantity));
            if (stock < long.MaxValue) (completions, paid) = RoundsWith(stock, completions, MadeOnce(action) ? 0 : luck.SavePercent);
            if (completions <= 0) { Stop(); MaterialsMissing?.Invoke(action); return 0; }
            FinishedSeconds = completions * duration;
            return action.CatchesFromTool ? TickCatches(action, completions, duration) : FinishRounds(action, completions, paid, duration, luck);
        }

        // Apart from Tick: its lambda would otherwise cost a little garbage in every frame, also while nothing is finished.
        private int FinishRounds(SkillAction action, long completions, long paid, double duration, ActionLuck luck)
        {
            Elapsed = System.Math.Max(0, Elapsed - completions * duration);
            var resourceDeltas = new Dictionary<string, ActionResourceDelta>();
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null)
                {
                    long consumed = paid * System.Math.Max(1, ingredient.quantity);
                    if (consumed <= 0) continue;
                    TakeIngredient(ingredient, consumed, (id, count) => AddConsumed(resourceDeltas, id, count));
                }

            // Rounds that count twice (gear): the item, the XP and the finds again, for the materials of one.
            bool once = MadeOnce(action);
            long rounds = completions + (once ? 0 : Lucky(completions, luck.AgainPercent));
            skills.AddXp(action.Skill.Id, ExperienceForReward(action, rounds + Lucky(completions, luck.InsightPercent)));
            if (action.SecondaryXpSkill != null)
            {
                var rewardBonusProvider = rewardXpBonus ?? extraXpBonus;
                int secondaryBonus = (equipment?.SkillXpBonusPercent(action.SecondaryXpSkill.Id, database) ?? 0) +
                                     (foodXpBonus?.Invoke(action.SecondaryXpSkill.Id) ?? 0) +
                                     (rewardBonusProvider?.Invoke(action.SecondaryXpSkill.Id) ?? 0);
                skills.AddXp(action.SecondaryXpSkill.Id, BoostedAmount(rounds, action.SecondaryXp, secondaryBonus));
            }

            int yieldPercent = (equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0) +
                               (extraYieldBonus?.Invoke(action.Skill.Id) ?? 0);
            long made = action.Item == null ? completions : 0; // for a "stop after" goal
            bool bankFull = false;
            if (action.Item != null)
            {
                // Now and then the next better kind comes instead. Of the best kind there is simply one more, and also while the
                // better kind would take the last free slot: a whole night of the normal kind would have no place then.
                long better = once ? 0 : Lucky(rounds, luck.BetterPercent), normal = rounds;
                if (better > 0 && NextBetter(action) is { } next && (!inventory.NeedsNewSlot(next.Item.Id) || inventory.HasSlotsFor(NewSlotsFor(action) + 1))
                    && inventory.Add(next.Item.Id, better * next.Quantity))
                {
                    AddGained(resourceDeltas, next.Item.Id, better * next.Quantity);
                    made += better * next.Quantity;
                    normal -= better;
                }
                else normal += better;
                long gained = once ? normal * action.Quantity : WithYield(action.Item.Id, normal * action.Quantity, yieldPercent);
                if (!once) gained += Lucky(rounds, luck.DoublePercent) * action.Quantity;
                if (gained > 0 && inventory.Add(action.Item.Id, gained)) { AddGained(resourceDeltas, action.Item.Id, gained); made += gained; }
                else bankFull = gained > 0;
            }
            foreach (var drop in action.Byproducts)
                if (drop.item != null)
                {
                    long each = System.Math.Max(1, drop.quantity);
                    long gained = WithYield(drop.item.Id, rounds * each, yieldPercent) + Lucky(rounds, luck.SparePercent) * each;
                    if (inventory.Add(drop.item.Id, gained)) AddGained(resourceDeltas, drop.item.Id, gained);
                    else bankFull |= gained > 0;
                }
            // Lucky finds: each completion rolls once. They never stop the action; a full bank just misses them.
            foreach (var drop in action.ChanceDrops)
            {
                if (drop.item == null || drop.chancePercent <= 0) continue;
                long found = 0;
                // Geodes and hollow logs go by their own luck, the other finds by the luck for rare finds.
                double chance = drop.chancePercent * (100 + (drop.item.IsChest ? luck.TreasurePercent : luck.RarePercent)) / 100.0;
                for (long i = 0; i < rounds; i++)
                    if (Random.NextDouble() * 100.0 < chance)
                        found += drop.Minimum == drop.Maximum ? drop.Minimum : Random.Next(drop.Minimum, drop.Maximum + 1);
                if (found > 0 && inventory.CanAdd(drop.item.Id) && inventory.Add(drop.item.Id, found))
                    AddGained(resourceDeltas, drop.item.Id, found);
            }
            if (luck.GemPercent > 0 && database?.FindItem(GemFor(action.RequiredLevel)) is { } gem)
            {
                long gems = Lucky(completions, luck.GemPercent);
                if (gems > 0 && inventory.CanAdd(gem.Id) && inventory.Add(gem.Id, gems)) AddGained(resourceDeltas, gem.Id, gems);
            }
            if (luck.SeedPercent > 0 && SeedFor(action.RequiredLevel, database) is { } seed)
            {
                long seeds = Lucky(completions, luck.SeedPercent);
                if (seeds > 0 && inventory.CanAdd(seed.Id) && inventory.Add(seed.Id, seeds)) AddGained(resourceDeltas, seed.Id, seeds);
            }
            Completed?.Invoke(action, (int)completions);
            if (resourceDeltas.Count > 0) ResourcesChanged?.Invoke(action, (int)completions, resourceDeltas);

            if (Goals?.Count(action.Id, made) == true) StopAtGoal(action);
            else if (bankFull) { Stop(); BankFull?.Invoke(action); } // something found no place: the player is told, and no more is lost
            else if (!HasMaterials(action)) { Stop(); MaterialsMissing?.Invoke(action); }
            return (int)completions;
        }

        // Relics and pieces of special gear are made once: nothing doubles them or makes them free.
        private static bool MadeOnce(SkillAction action) =>
            action.Category == "Relics" || action.IsSecretGear || (action.Item != null && action.Item.GearRarity != GearRarity.None);

        /// <summary>The next better kind of what a gathering action gives: oak after birch. Null for the best one.</summary>
        public static SkillAction NextBetter(SkillAction action)
        {
            SkillAction best = null;
            if (action?.Skill == null) return null;
            foreach (var other in action.Skill.Actions)
                if (other != null && other.Item != null && !other.CatchesFromTool && other.Category == action.Category &&
                    other.RequiredLevel > action.RequiredLevel && (best == null || other.RequiredLevel < best.RequiredLevel)) best = other;
            return best;
        }

        /// <summary>The seed found while working at this level: of the best crop up to it.</summary>
        public static ItemDefinition SeedFor(int level, SkillDatabase database)
        {
            FarmingCropDefinition best = null;
            var crops = database?.Get("farming")?.Crops;
            if (crops == null) return null;
            foreach (var crop in crops)
                if (crop != null && crop.SeedItem != null && crop.RequiredLevel <= level && (best == null || crop.RequiredLevel > best.RequiredLevel)) best = crop;
            return best?.SeedItem;
        }

        /// <summary>The gem a lucky miner finds: better stone for better rock.</summary>
        public static string GemFor(int level) => level < 30 ? "uncut_jade" : level < 60 ? "uncut_amethyst" : "uncut_topaz";

        // How many of these rounds got lucky.
        private long Lucky(long rounds, float percent)
        {
            if (percent <= 0) return 0;
            long hits = 0;
            for (long i = 0; i < rounds; i++)
                if (Random.NextDouble() * 100.0 < percent) hits++;
            return hits;
        }

        // Rounds that can run with materials for `stock` of them when some use none: how many run, and how many are paid for.
        private (long rounds, long paid) RoundsWith(long stock, long wanted, int savePercent)
        {
            long rounds = 0, paid = 0;
            while (rounds < wanted && paid < stock)
            {
                long batch = System.Math.Min(wanted - rounds, stock - paid);
                rounds += batch;
                paid += batch - Lucky(batch, savePercent);
                if (savePercent <= 0) break;
            }
            return (rounds, paid);
        }

        // A cast: each completion rolls one line of the rod's table. Catches are counted first and
        // banked together; when a catch needs a bank slot that isn't free, fishing stops there.
        private int TickCatches(SkillAction action, long completions, double duration)
        {
            var tool = CatchToolFor(action);
            if (tool == null) { Stop(); ToolMissing?.Invoke(action); return 0; }
            var table = CatchTableFor(action);
            if (table.Count == 0) { Stop(); ToolMissing?.Invoke(action); return 0; }
            var bait = BaitFor(action);
            long baitLeft = bait != null ? inventory.Count(bait.Id) : 0;
            var luck = LuckFor(action);
            // One set of weights with the bait and one without, for when the bait runs out mid-batch.
            var plain = new float[table.Count];
            var baited = new float[table.Count];
            for (int i = 0; i < table.Count; i++)
            {
                float part = table[i].rare ? (100 + luck.RarePercent) / 100f
                    : table[i].junk ? (100 - Math.Min(90, luck.LessJunkPercent)) / 100f
                    : luck.BigFishPercent > 0 && CatchOdds.IsBestFish(table, i) ? (100 + luck.BigFishPercent) / 100f : 1f;
                plain[i] = CatchOdds.Weight(table, i, null) * part;
                baited[i] = CatchOdds.Weight(table, i, bait) * part;
            }
            float plainTotal = 0, baitedTotal = 0;
            for (int i = 0; i < table.Count; i++) { plainTotal += plain[i]; baitedTotal += baited[i]; }
            long baitUsed = 0;
            var caught = new Dictionary<ItemDefinition, long>();
            int freeSlots = inventory.Capacity - inventory.UsedSlots;
            double xp = 0;
            long done = 0, made = 0;
            bool bankFull = false;
            for (; done < completions; done++)
            {
                bool useBait = baitUsed < baitLeft;
                var entry = Roll(table, useBait ? baited : plain, useBait ? baitedTotal : plainTotal);
                if (entry.item == null) continue;
                if (!caught.ContainsKey(entry.item) && inventory.NeedsNewSlot(entry.item.Id))
                {
                    if (freeSlots <= 0) { bankFull = true; break; }
                    freeSlots--;
                }
                caught.TryGetValue(entry.item, out long count);
                int times = 1 + (int)Lucky(1, luck.AgainPercent);
                caught[entry.item] = count + times + (entry.rare ? Lucky(1, luck.RareTwicePercent) : 0);
                xp += entry.xp * (double)(times + Lucky(1, luck.InsightPercent));
                if (useBait && Lucky(1, luck.BaitSavePercent) == 0) baitUsed++;
            }

            Elapsed = System.Math.Max(0, Elapsed - done * duration);
            var resourceDeltas = new Dictionary<string, ActionResourceDelta>();
            if (baitUsed > 0 && inventory.TryRemove(bait.Id, baitUsed)) AddConsumed(resourceDeltas, bait.Id, baitUsed);
            if (done > 0)
            {
                int bonus = XpBonusPercent(action.Skill.Id, rewardXpBonus ?? extraXpBonus);
                skills.AddXp(action.Skill.Id, (long)System.Math.Round(xp * (100 + bonus) / 100.0, System.MidpointRounding.AwayFromZero));
                int yieldPercent = (equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0) +
                                   (extraYieldBonus?.Invoke(action.Skill.Id) ?? 0);
                foreach (var (item, count) in caught)
                {
                    long gained = WithYield(item.Id, count, yieldPercent) + Lucky(count, luck.DoublePercent);
                    if (!inventory.Add(item.Id, gained)) continue;
                    AddGained(resourceDeltas, item.Id, gained);
                    if (!IsJunk(table, item)) made += gained;
                }
                Completed?.Invoke(action, (int)done);
                if (resourceDeltas.Count > 0) ResourcesChanged?.Invoke(action, (int)done, resourceDeltas);
            }
            if (Goals?.Count(action.Id, made) == true) StopAtGoal(action);
            else if (bankFull) { Stop(); BankFull?.Invoke(action); }
            return (int)done;
        }

        private static bool IsJunk(IReadOnlyList<CatchEntry> table, ItemDefinition item)
        {
            for (int i = 0; i < table.Count; i++) if (table[i].item == item) return table[i].junk;
            return false;
        }

        private CatchEntry Roll(IReadOnlyList<CatchEntry> table, float[] weights, float total)
        {
            double pick = Random.NextDouble() * total;
            CatchEntry last = default;
            for (int i = 0; i < table.Count; i++)
            {
                if (table[i].item == null || weights[i] <= 0) continue;
                last = table[i];
                pick -= weights[i];
                if (pick < 0) return table[i];
            }
            return last;
        }

        // A bonus of a few percent on one or two items is under one item each time. The leftover hundredths are kept
        // per item and added to the next action, so the bonus is the same live as away, and a 5% bonus gives one
        // extra for every 20 made.
        private readonly Dictionary<string, long> yieldLeftover = new();

        private long WithYield(string itemId, long baseOutput, int yieldPercent)
        {
            if (yieldPercent <= 0) return baseOutput + baseOutput * yieldPercent / 100;
            yieldLeftover.TryGetValue(itemId, out long left);
            long hundredths = baseOutput * yieldPercent + left;
            yieldLeftover[itemId] = hundredths % 100;
            return baseOutput + hundredths / 100;
        }

        private static void AddConsumed(Dictionary<string, ActionResourceDelta> changes, string itemId, long amount)
        {
            changes.TryGetValue(itemId, out var current);
            changes[itemId] = new ActionResourceDelta(current.Consumed + amount, current.Gained);
        }

        private static void AddGained(Dictionary<string, ActionResourceDelta> changes, string itemId, long amount)
        {
            changes.TryGetValue(itemId, out var current);
            changes[itemId] = new ActionResourceDelta(current.Consumed, current.Gained + amount);
        }

        private static long BoostedAmount(long completions, int xpPerCompletion, int bonusPercent) =>
            (long)System.Math.Round(completions * (double)xpPerCompletion * (100 + bonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);
    }
}
