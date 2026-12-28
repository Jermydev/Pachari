using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum CauldronState { Empty, Brewing, Ready }

    /// <summary>What became of a click on a cauldron.</summary>
    public enum CauldronAnswer { Done, NotYours, Busy, NoRecipe, Locked, NoMaterials, BankFull }

    /// <summary>One cauldron: what bubbles in it and how far it is.</summary>
    public sealed class Cauldron
    {
        public SkillAction Recipe { get; internal set; }
        /// <summary>Rounds of the recipe in this filling, and how many of them are done (with the part of the one that bubbles now).</summary>
        public int Rounds { get; internal set; }
        public double Done { get; internal set; }
        /// <summary>What was in it last, for "Again".</summary>
        public SkillAction LastRecipe { get; internal set; }
        public int LastPotions { get; internal set; }
        // The name of that recipe while this game does not know it, for the save.
        internal string LastFromLater = "";

        public CauldronState State => Recipe == null ? CauldronState.Empty : Done >= Rounds ? CauldronState.Ready : CauldronState.Brewing;
        public int Potions => Recipe == null ? 0 : Rounds * Math.Max(1, Recipe.Quantity);
        public int RoundsDone => (int)Math.Min(Rounds, Math.Floor(Done + 1e-6));
        public int PotionsDone => Recipe == null ? 0 : RoundsDone * Math.Max(1, Recipe.Quantity);
        public float Progress => Recipe == null || Rounds <= 0 ? 0 : (float)Math.Min(1, Done / Rounds);

        internal void Clear() { Recipe = null; Rounds = 0; Done = 0; }
    }

    /// <summary>
    /// Alchemy's cauldrons. Each is filled once with everything a recipe needs and then brews by itself, beside any other work
    /// and with the game closed. The potions and the XP come when it is emptied. The first belongs to everybody; the others,
    /// their size and their fire are bought in the shop (see AlchemyUpgrades).
    /// </summary>
    public sealed class Cauldrons
    {
        public const string SkillId = "alchemy";
        public const int Most = 5;
        /// <summary>How many potions go into one filling, and how long each takes, without any upgrade.</summary>
        public const int StartSize = 120;
        public const double SecondsPerPotion = 100;
        /// <summary>While the player brews by hand, he tends the fires as well: every cauldron is this many times as fast.</summary>
        public const double TendedTimes = 2;

        private readonly PlayerSkills skills;
        private readonly Inventory bank;
        private readonly ToolUpgrades upgrades;
        private readonly List<Cauldron> all = new();
        // Fillings of recipes this game does not know: the save is from a game that has more (GameSession.IsFromLater). Nobody can say what went into them, so they
        // are not given back. They wait in the save behind the cauldrons, and each comes back once: into an empty cauldron, as soon as the game knows the recipe.
        private readonly List<CauldronEntry> waiting = new();

        /// <summary>Banks what a filling gives and pays its XP and everything that counts brewing; set by the session.</summary>
        internal Action<SkillAction, int> Pay;
        public event Action Changed;
        /// <summary>A cauldron was filled and brews now.</summary>
        public event Action Filled;
        /// <summary>This cauldron has just finished.</summary>
        public event Action<Cauldron> Finished;

        public IReadOnlyList<Cauldron> All => all;
        /// <summary>How many the player owns.</summary>
        public int Count => Math.Min(Most, 1 + upgrades.Sum(SkillId, UpgradeKind.Cauldrons));
        public int Size => StartSize + upgrades.Sum(SkillId, UpgradeKind.CauldronSize);
        public int SpeedPercent => upgrades.Sum(SkillId, UpgradeKind.CauldronSpeed);

        public Cauldrons(PlayerSkills skills, Inventory bank, ToolUpgrades upgrades)
        {
            this.skills = skills; this.bank = bank; this.upgrades = upgrades;
            for (int i = 0; i < Most; i++) all.Add(new Cauldron());
        }

        /// <summary>Secret recipes included; what is made once, such as a piece of gear, is no work for a cauldron.</summary>
        public static bool CanBrew(SkillAction recipe) =>
            recipe?.Skill?.Id == SkillId && recipe.Item != null && !recipe.IsOneOff && !recipe.Item.IsEquipment && recipe.Ingredients.Count > 0;

        public int ReadyCount
        {
            get
            {
                int ready = 0;
                for (int i = 0; i < Count; i++) if (all[i].State == CauldronState.Ready) ready++;
                return ready;
            }
        }

        /// <summary>Seconds for one round of a recipe in a cauldron: a recipe that makes two potions takes twice as long.</summary>
        public double SecondsPerRound(SkillAction recipe, bool tended = false) =>
            recipe == null ? 0 : SecondsPerPotion * Math.Max(1, recipe.Quantity) / (1 + SpeedPercent / 100.0) / (tended ? TendedTimes : 1);

        /// <summary>Seconds for one potion with the fire of now.</summary>
        public double SecondsPerPotionNow(bool tended) => SecondsPerPotion / (1 + SpeedPercent / 100.0) / (tended ? TendedTimes : 1);

        public TimeSpan TimeLeft(Cauldron cauldron, bool tended = false) =>
            TimeSpan.FromSeconds(cauldron?.Recipe == null ? 0 : Math.Max(0, cauldron.Rounds - cauldron.Done) * SecondsPerRound(cauldron.Recipe, tended));

        /// <summary>How many potions of this recipe one filling can hold now: at most the size, and what the bank has the goods for.</summary>
        public int MostPotions(SkillAction recipe)
        {
            if (!CanBrew(recipe)) return 0;
            int each = Math.Max(1, recipe.Quantity);
            long rounds = Size / each;
            foreach (var input in recipe.Ingredients)
                if (input.item != null) rounds = Math.Min(rounds, (bank.IsLocked(input.item.Id) ? 0 : bank.Count(input.item.Id)) / Math.Max(1, input.quantity));
            return (int)rounds * each;
        }

        /// <summary>Fills an empty cauldron. Everything the potions need leaves the bank at once; any other answer than Done changes nothing.</summary>
        public CauldronAnswer Fill(int index, SkillAction recipe, int potions)
        {
            if (index < 0 || index >= Count) return CauldronAnswer.NotYours;
            var cauldron = all[index];
            if (cauldron.State != CauldronState.Empty) return CauldronAnswer.Busy;
            if (!CanBrew(recipe)) return CauldronAnswer.NoRecipe;
            if (!recipe.IsUnlocked(skills)) return CauldronAnswer.Locked;
            int each = Math.Max(1, recipe.Quantity), rounds = Math.Min(potions, MostPotions(recipe)) / each;
            if (rounds <= 0) return CauldronAnswer.NoMaterials;
            foreach (var input in recipe.Ingredients)
                if (input.item != null) bank.TryRemove(input.item.Id, (long)rounds * Math.Max(1, input.quantity));
            (cauldron.Recipe, cauldron.Rounds, cauldron.Done) = (recipe, rounds, 0);
            (cauldron.LastRecipe, cauldron.LastPotions) = (recipe, Math.Max(potions, rounds * each));
            Filled?.Invoke();
            Changed?.Invoke();
            return CauldronAnswer.Done;
        }

        /// <summary>
        /// Takes out what is done. A cauldron that still brews gives the goods of the rest back, so a wrong recipe costs nothing
        /// but the time.
        /// </summary>
        public CauldronAnswer Collect(int index)
        {
            if (index < 0 || index >= Count) return CauldronAnswer.NotYours;
            var cauldron = all[index];
            var recipe = cauldron.Recipe;
            if (recipe == null) return CauldronAnswer.NoRecipe;
            int done = cauldron.RoundsDone, left = cauldron.Rounds - done;
            int slots = done > 0 && bank.NeedsNewSlot(recipe.Item.Id) ? 1 : 0;
            if (left > 0) foreach (var input in recipe.Ingredients) if (input.item != null && bank.NeedsNewSlot(input.item.Id)) slots++;
            if (slots > 0 && !bank.HasSlotsFor(slots)) return CauldronAnswer.BankFull;
            cauldron.Clear();
            if (left > 0) foreach (var input in recipe.Ingredients) if (input.item != null) bank.PutBack(input.item.Id, (long)left * Math.Max(1, input.quantity));
            if (done > 0) Pay?.Invoke(recipe, done);
            Changed?.Invoke();
            return CauldronAnswer.Done;
        }

        /// <summary>Empties a ready cauldron and fills it with the same again; an empty one is filled with what was in it last.</summary>
        public CauldronAnswer Again(int index)
        {
            if (index < 0 || index >= Count) return CauldronAnswer.NotYours;
            var cauldron = all[index];
            if (cauldron.State == CauldronState.Brewing) return CauldronAnswer.Busy;
            if (cauldron.LastRecipe == null) return CauldronAnswer.NoRecipe;
            if (cauldron.State == CauldronState.Ready && Collect(index) is var answer and not CauldronAnswer.Done) return answer;
            return Fill(index, cauldron.LastRecipe, cauldron.LastPotions);
        }

        public void Tick(double seconds, bool tended)
        {
            if (seconds <= 0) return;
            if (waiting.Count > 0 && BringBack()) Changed?.Invoke();
            for (int i = 0; i < all.Count; i++)
            {
                var cauldron = all[i];
                if (cauldron.State != CauldronState.Brewing) continue;
                cauldron.Done = Math.Min(cauldron.Rounds, cauldron.Done + seconds / SecondsPerRound(cauldron.Recipe, tended));
                if (cauldron.Rounds - cauldron.Done < 1e-6) cauldron.Done = cauldron.Rounds;
                if (cauldron.State != CauldronState.Ready) continue;
                Finished?.Invoke(cauldron);
                Changed?.Invoke();
            }
        }

        internal void Save(SaveData data)
        {
            data.cauldrons.Clear();
            foreach (var c in all)
                data.cauldrons.Add(new CauldronEntry { recipe = c.Recipe?.Id ?? "", rounds = c.Rounds, done = c.Done, lastRecipe = c.LastRecipe?.Id ?? c.LastFromLater, lastPotions = c.LastPotions });
            foreach (var entry in waiting) data.cauldrons.Add(new CauldronEntry { recipe = entry.recipe, rounds = entry.rounds, done = entry.done, lastPotions = entry.lastPotions });
        }

        internal void Restore(SaveData data, SkillDatabase recipes)
        {
            database = recipes;
            waiting.Clear();
            for (int i = 0; i < (data.cauldrons?.Count ?? 0); i++)
            {
                var entry = data.cauldrons[i];
                bool isFilled = !string.IsNullOrEmpty(entry.recipe) && entry.rounds > 0;
                if (isFilled && (i >= all.Count || Find(entry.recipe) == null)) waiting.Add(entry);
                if (i >= all.Count) continue;
                var cauldron = all[i];
                cauldron.LastRecipe = Find(entry.lastRecipe);
                cauldron.LastFromLater = cauldron.LastRecipe == null ? entry.lastRecipe ?? "" : "";
                cauldron.LastPotions = Math.Max(0, entry.lastPotions);
                if (isFilled && Find(entry.recipe) is { } recipe) Put(cauldron, recipe, entry);
            }
            BringBack();
        }

        private SkillDatabase database;
        private SkillAction Find(string id) => !string.IsNullOrEmpty(id) && database?.FindAction(id) is { } found && CanBrew(found) ? found : null;

        private static void Put(Cauldron cauldron, SkillAction recipe, CauldronEntry entry)
        {
            (cauldron.Recipe, cauldron.Rounds) = (recipe, entry.rounds);
            cauldron.Done = double.IsNaN(entry.done) ? 0 : Math.Clamp(entry.done, 0, entry.rounds);
        }

        // A waiting filling whose recipe is known goes into the first empty cauldron and is off the list in the same moment. True when one did.
        private bool BringBack()
        {
            bool any = false;
            for (int i = 0; i < waiting.Count; i++)
            {
                if (Find(waiting[i].recipe) is not { } recipe) continue;
                int empty = 0;
                while (empty < Count && all[empty].State != CauldronState.Empty) empty++;
                if (empty >= Count) return any;
                Put(all[empty], recipe, waiting[i]);
                (all[empty].LastRecipe, all[empty].LastPotions) = (recipe, Math.Max(0, waiting[i].lastPotions));
                waiting.RemoveAt(i--);
                any = true;
            }
            return any;
        }
    }
}
