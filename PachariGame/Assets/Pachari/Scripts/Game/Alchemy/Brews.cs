using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    public enum BrewEffect
    {
        /// <summary>Work in these skills is faster.</summary>
        Speed,
        /// <summary>Planted crops grow faster.</summary>
        Growth,
        /// <summary>The player's hits do more, in these styles.</summary>
        Damage,
        /// <summary>Blows of enemies do less.</summary>
        Skin,
        /// <summary>The rule of these bosses does not count (see BossRules).</summary>
        Rule,
    }

    /// <summary>A bottle that helps for a while: what it does, for whom and for how long.</summary>
    public sealed class Brew
    {
        public string ItemId { get; }
        public BrewEffect Effect { get; }
        public int Percent { get; }
        public int Hours { get; }
        /// <summary>The skills, the fighting styles or the bosses it is for.</summary>
        public IReadOnlyList<string> For { get; }
        /// <summary>"Mining is 5% faster", without a full stop.</summary>
        public string Does { get; }

        public bool IsForFights => Effect is BrewEffect.Damage or BrewEffect.Skin or BrewEffect.Rule;
        public float Seconds => Hours * 3600f;
        /// <summary>"Mining is 5% faster for 2 hours."</summary>
        public string Line => $"{Does} for {(Hours == 1 ? "an hour" : $"{Hours} hours")}.";

        internal Brew(string itemId, BrewEffect effect, int percent, int hours, string does, params string[] whom)
        { ItemId = itemId; Effect = effect; Percent = percent; Hours = hours; Does = does; For = whom; }
    }

    /// <summary>
    /// Every brew that does something. They help a little and are never needed: whether a fight is safe is judged without
    /// them, and they do not count in raids.
    /// </summary>
    public static class BrewCatalog
    {
        private static Brew Work(string id, int percent, string who, params string[] skills) =>
            new(id, BrewEffect.Speed, percent, 2, $"{who} is {percent}% faster", skills);
        private static Brew Hits(string id, int percent, string who, params string[] styles) =>
            new(id, BrewEffect.Damage, percent, 1, $"{who} you hit {percent}% harder", styles);
        private static Brew Skin(string id, int percent) => new(id, BrewEffect.Skin, percent, 1, $"Enemies hit you {percent}% less hard");
        private static Brew Rule(string id, string does, params string[] bosses) => new(id, BrewEffect.Rule, 0, 1, does, bosses);

        /// <summary>All there are in this version: those made of the goods of the new animals only with these.</summary>
        public static IReadOnlyList<Brew> All => Skills.NewAnimals.IsOn ? withAnimals : before;

        private static readonly Brew[] before =
        {
            Work("foragers_tea", 5, "Herbalism", "herbalism"),
            Work("miners_brew", 5, "Mining", "mining"),
            Work("lumber_tonic", 5, "Woodcutting", "woodcutting"),
            Work("anglers_draught", 5, "Fishing", "fishing"),
            Hits("brew_of_strength", 5, "As a Knight", "melee"),
            Hits("steady_hand", 5, "As a Ranger", "ranged"),
            Hits("clear_mind", 5, "As a Mage", "magic"),
            Rule("cooling_draught", "The heat of Karn and of Neferis cannot touch you", "kiln_king", "sun_queen"),
            Skin("stoneskin_draught", 5),
            new Brew("plant_food", BrewEffect.Growth, 8, 3, "Your crops grow 8% faster", "farming"),
            Rule("tide_draught", "The tide of the Drowned Crown cannot slow you", "drowned_crown"),
            Work("hunters_draught", 6, "Hunting", "hunting"),
            Work("smiths_coolant", 6, "Smithing", "smithing"),
            Rule("frostward_draught", "The cold of Hroth cannot numb your hands", "winter_king"),
            Work("crafters_tonic", 6, "Woodworking, Leatherworking, Weaving, Cooking and Runecarving", "woodworking", "leatherworking", "weaving", "cooking", "runecarving"),
            Rule("moonwort_draught", "The heat of the citadel cannot touch you", "eclipse_queen"),
            Hits("brew_of_heroes", 7, "In every class", "melee", "ranged", "magic"),
            Work("gatherers_nectar", 7, "All gathering but farming", "herbalism", "mining", "woodcutting", "fishing", "hunting"),
            Skin("dragonskin_draught", 8),
        };

        private static readonly Brew[] withAnimals = before.Concat(new[]
        {
            Hits("ramhorn_draught", 6, "In every class", "melee", "ranged", "magic"),
            Skin("shellback_draught", 6),
            Work("masters_tonic", 8, "All crafting but Alchemy", "smithing", "woodworking", "leatherworking", "weaving", "cooking", "runecarving"),
        }).ToArray();

        private static readonly Dictionary<string, Brew> byItem = withAnimals.ToDictionary(b => b.ItemId, StringComparer.Ordinal);
        public static Brew Of(string itemId) => itemId != null && byItem.TryGetValue(itemId, out var brew) ? brew : null;

        /// <summary>The draught that takes this boss's rule away, or null.</summary>
        public static Brew Against(string bossId) => bossId == null ? null : All.FirstOrDefault(b => b.Effect == BrewEffect.Rule && b.For.Contains(bossId));
    }

    /// <summary>
    /// What the player drank: one brew for fights and one for work at a time. The time only runs while the game is open, so
    /// nothing is wasted by closing it, and time away is counted without them. It stands still, too, in fights where they do
    /// nothing (see GameSession.BrewWaits).
    /// </summary>
    public sealed class ActiveBrews
    {
        /// <summary>Drinking more of the same adds its time, up to this many bottles.</summary>
        public const int MostBottles = 4;

        public Brew Fight { get; private set; }
        public Brew Work { get; private set; }
        // Not a float: a frame of a fast screen is so short that hours in a float would not feel it, and the brew would never end.
        public double FightSeconds { get; private set; }
        public double WorkSeconds { get; private set; }
        /// <summary>Set while time away is worked out.</summary>
        internal bool Asleep;

        public event Action Changed;

        public Brew Running(bool forFights) => forFights ? Fight : Work;
        public double SecondsLeft(bool forFights) => forFights ? FightSeconds : WorkSeconds;

        /// <summary>Whether another whole bottle of it still fits.</summary>
        public bool CanDrink(Brew brew) =>
            brew != null && (Running(brew.IsForFights) != brew || SecondsLeft(brew.IsForFights) <= brew.Seconds * (MostBottles - 1));

        internal void Drink(Brew brew)
        {
            double left = Running(brew.IsForFights) == brew ? SecondsLeft(brew.IsForFights) : 0;
            Set(brew.IsForFights, brew, left + brew.Seconds);
            Changed?.Invoke();
        }

        private void Set(bool forFights, Brew brew, double seconds)
        {
            if (forFights) { Fight = brew; FightSeconds = seconds; }
            else { Work = brew; WorkSeconds = seconds; }
        }

        internal void Tick(float seconds, bool fightWaits = false, bool workWaits = false)
        {
            if (seconds <= 0) return;
            bool over = false;
            if (Fight != null && !fightWaits && (FightSeconds -= seconds) <= 0) { Set(true, null, 0); over = true; }
            if (Work != null && !workWaits && (WorkSeconds -= seconds) <= 0) { Set(false, null, 0); over = true; }
            if (over) Changed?.Invoke();
        }

        private static bool Has(Brew brew, BrewEffect effect, string id)
        {
            if (brew == null || brew.Effect != effect) return false;
            for (int i = 0; i < brew.For.Count; i++) if (brew.For[i] == id) return true; // asked for in every frame, so no LINQ
            return false;
        }

        public int SpeedFor(string skillId) => !Asleep && Has(Work, BrewEffect.Speed, skillId) ? Work.Percent : 0;
        public int DamageFor(string style) => !Asleep && Has(Fight, BrewEffect.Damage, style) ? Fight.Percent : 0;
        public int SkinPercent => !Asleep && Fight?.Effect == BrewEffect.Skin ? Fight.Percent : 0;
        public bool Answers(string bossId) => !Asleep && Has(Fight, BrewEffect.Rule, bossId);
        /// <summary>How much faster crops grow, in percent.</summary>
        public int GrowthPercent => !Asleep && Work?.Effect == BrewEffect.Growth ? Work.Percent : 0;

        internal void Save(Pachari.Save.SaveData data)
        {
            (data.fightBrew, data.fightBrewSeconds) = (Fight?.ItemId ?? "", (float)FightSeconds);
            (data.workBrew, data.workBrewSeconds) = (Work?.ItemId ?? "", (float)WorkSeconds);
        }

        internal void Restore(Pachari.Save.SaveData data)
        {
            void Take(bool forFights, string id, float seconds)
            {
                var brew = BrewCatalog.Of(id);
                if (brew != null && brew.IsForFights == forFights && seconds > 0) Set(forFights, brew, Math.Min(seconds, brew.Seconds * MostBottles));
            }
            Take(true, data.fightBrew, data.fightBrewSeconds);
            Take(false, data.workBrew, data.workBrewSeconds);
        }
    }
}
