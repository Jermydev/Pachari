using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Localization;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a rule takes from a player who did not prepare for it. Never health: it costs time and potions.</summary>
    public enum RuleCost
    {
        /// <summary>The player's hits do less.</summary>
        WeakHits,
        /// <summary>The player's hits come later.</summary>
        SlowHits,
        /// <summary>The boss heals a little every second.</summary>
        Regrows,
        /// <summary>The boss heals in steps as its health falls.</summary>
        HeadsGrowBack,
        /// <summary>Every drink uses up a second potion.</summary>
        PotionsBoil
    }

    /// <summary>What makes a rule harmless: something the player wears or chooses before the fight.</summary>
    public enum RuleAnswer { Helmet, Stance, Potion, LongWeapon, Armour, Charm, Special }

    /// <summary>The one rule of a dungeon boss: what it does to a player who is not ready, and what makes them ready.</summary>
    public sealed class BossRule
    {
        private readonly string name, text;
        /// <summary>What it says once there are maces (see <see cref="NewMaces"/>); null when that is the same.</summary>
        internal string TextWithMaces;

        public string BossId { get; }
        public RuleCost Cost { get; }
        public RuleAnswer Answer { get; }
        /// <summary>For armour the level every piece needs, for a potion the health it has to give back.</summary>
        public int Needs { get; }
        /// <summary>For a special attack: which kind.</summary>
        public SpecialKind Kind { get; }
        public string Name => PachariLocalization.Get($"rule.{BossId}", name);
        /// <summary>What it does, in one or two short sentences.</summary>
        public string Text => PachariLocalization.Get($"rule.{BossId}.text", NewMaces.IsOn && TextWithMaces != null ? TextWithMaces : text);

        internal BossRule(string bossId, string name, RuleCost cost, RuleAnswer answer, string text, int needs = 0, SpecialKind kind = default)
        { BossId = bossId; this.name = name; Cost = cost; Answer = answer; this.text = text; Needs = needs; Kind = kind; }

        /// <summary>The special attack of this style that answers the rule, or null when the answer is something else.</summary>
        public SpecialAttack SpecialFor(string style) =>
            Answer == RuleAnswer.Special ? SpecialAttacks.Of(style).FirstOrDefault(a => a.Kind == Kind) : null;

        /// <summary>What helps a fighter of this style, as it stands after "What helps:".</summary>
        public string Help(string style) => Answer switch
        {
            RuleAnswer.Helmet => "any helmet or hood",
            RuleAnswer.Stance => $"the {GuardRules.Name(style, Stance.Guard)} stance",
            RuleAnswer.Potion => $"a potion or food that heals {Needs} or more",
            RuleAnswer.LongWeapon => style == "ranged" ? "a crossbow" : style == "magic" ? "a staff" : "a spear",
            RuleAnswer.Armour => $"{BossRules.WarmPieces} pieces of {SmithingArmourSet.At(style, Needs)?.Name} armor or better",
            RuleAnswer.Charm => "any charm or necklace",
            _ => $"the special attack {SpecialFor(style)?.Name}"
        };

        /// <summary>The same as a whole sentence.</summary>
        public string HelpLine(string style) => $"What helps: {Help(style)}.";

        /// <summary>What it does in a dungeon done together, where the boss's health belongs to the whole group.</summary>
        public string TextTogether => Cost is RuleCost.Regrows or RuleCost.HeadsGrowBack
            ? $"What you cut grows back: your hits do {BossRules.LessPercent}% less." : Text;

        /// <summary>The words after it: whether the player has what helps.</summary>
        public string State(bool ready) => Answer switch
        {
            RuleAnswer.Helmet or RuleAnswer.Charm => ready ? "You wear one." : "You wear none.",
            RuleAnswer.Stance => ready ? "You are in it." : "You are not in it.",
            RuleAnswer.Potion => ready ? "Yours does." : "Yours does not.",
            RuleAnswer.LongWeapon => ready ? "You hold one." : "You hold none.",
            RuleAnswer.Armour => ready ? "You wear them." : "You do not wear them yet.",
            _ => ready ? "You bring it." : "You do not bring it."
        };

        /// <summary>
        /// The picture of what helps, as the help cards name pictures: "item:maple_spear", "slot:Helmet", "skill:defence"
        /// or "special:deep_cut". The screen finds it.
        /// </summary>
        public string Picture(string style) => Answer switch
        {
            RuleAnswer.Helmet => "slot:Helmet",
            RuleAnswer.Stance => "skill:defence",
            RuleAnswer.Potion => "item:" + BossRules.BoilProofPotion,
            RuleAnswer.LongWeapon => "item:" + (style == "ranged" ? "maple_crossbow" : style == "magic" ? "maple_staff" : "maple_spear"),
            RuleAnswer.Armour => "slot:Chest",
            RuleAnswer.Charm => "slot:Charm",
            _ => "special:" + SpecialFor(style)?.Id
        };
    }

    /// <summary>
    /// The rule of every dungeon boss. A rule is something to get ready for before the fight, never something to click in
    /// time: the dungeon's card says what it is and what helps. Whoever is ready does not notice it. Whoever is not pays
    /// in time and potions and never in health, so the rule for every fight still holds: with the right potion, enough
    /// of them and decent armour nobody loses (FairFightTests). Every cost makes the boss last a third longer.
    /// A rule belongs to the boss in its own dungeon, alone or together; on a floor of the tower it does not count.
    /// </summary>
    public static class BossRules
    {
        /// <summary>A player who is not ready does this much less, by weaker or by later hits.</summary>
        public const int LessPercent = 25;
        internal const double HitShare = 1 - LessPercent / 100.0, SlowTimes = 1 / HitShare;
        /// <summary>A boss that heals gets back this share of its health in all: the same third longer.</summary>
        public const double HealedShare = SlowTimes - 1;
        /// <summary>Kester heals this share of its health a second until it has healed all it can.</summary>
        public const double RegrowsASecond = .01;
        /// <summary>The Astral Hydra heals in this many steps.</summary>
        public const int Heads = 3;
        /// <summary>Against the cold: the fourth piece, for the chest, asks a level more of a tailor than the dungeon asks of a fighter.</summary>
        public const int WarmPieces = 3;
        /// <summary>What one drink costs at Karn when the potion is too weak.</summary>
        public const int BoiledPotions = 2;
        /// <summary>Potions and food that heal less than this one boil away at Karn: the best potion a brewer of his level makes.</summary>
        public const string BoilProofPotion = "medium_health_potion";
        private const int BoilProofHealing = 55, WarmArmourLevel = 60;

        private static readonly string Less = $"{LessPercent}% less";

        private static readonly BossRule[] All =
        {
            new("hobgoblin_chief", "Headhunter", RuleCost.SlowHits, RuleAnswer.Helmet,
                $"Ghelbak aims for the head. Without a helmet you fight dazed: your hits come {LessPercent}% less often."),
            new("geode_warden", "Blinding Lantern", RuleCost.WeakHits, RuleAnswer.Stance,
                $"His lantern blinds whoever rushes in: your hits do {Less}."),
            new("kiln_king", "Boiling Heat", RuleCost.PotionsBoil, RuleAnswer.Potion,
                "His furnace boils weak potions away: every drink costs you two of them.", BoilProofHealing),
            new("drowned_crown", "Under the Tide", RuleCost.WeakHits, RuleAnswer.LongWeapon,
                $"She sinks under the water between her blows. Swords, bows and wands barely reach her: they do {Less}.")
                { TextWithMaces = $"She sinks under the water between her blows. Swords, maces, bows and wands barely reach her: they do {Less}." },
            new("clock_king", "Turning Gears", RuleCost.WeakHits, RuleAnswer.Special,
                $"His gears turn your hits aside: they do {Less}. A blow that is stopped dead jams them.", kind: SpecialKind.Guard),
            new("antler_saint", "As If Nothing Hurt", RuleCost.Regrows, RuleAnswer.Special,
                "He fights like somebody you know, and he gets up again: he heals back a third of his health. A wound that stays open stops that.", kind: SpecialKind.Wound),
            new("winter_king", "Bitter Cold", RuleCost.SlowHits, RuleAnswer.Armour,
                $"His cold gets through thin armor. With numb hands your hits come {LessPercent}% less often.", WarmArmourLevel),
            new("eclipse_queen", "As Warm as a Stove", RuleCost.WeakHits, RuleAnswer.Charm,
                $"Everything that he touches catches fire. Without a charm the heat gets into your hands: your hits do {Less}."),
            new("sun_queen", "Sun Disc", RuleCost.WeakHits, RuleAnswer.Special,
                $"A disc of sunlight shields her: your hits do {Less}. One heavy strike shatters it.", kind: SpecialKind.Heavy),
            new("astral_hydra", "Heads Grow Back", RuleCost.HeadsGrowBack, RuleAnswer.Special,
                "Three times a head you cut off grows back and heals it, a third of its health in all. Cut them all at once and none does.", kind: SpecialKind.Quick),
            new("hollow_sovereign", "She Has Asked About You", RuleCost.WeakHits, RuleAnswer.Special,
                $"She has asked everybody about you and knows your blows: your hits do {Less}. Only a blow made for crowns is new to her.", kind: SpecialKind.Boss),
        };

        private static readonly Dictionary<string, BossRule> byBoss = All.ToDictionary(r => r.BossId, StringComparer.Ordinal);

        public static IReadOnlyList<BossRule> Every => All;

        /// <summary>The rule of this boss, or null when it has none.</summary>
        public static BossRule Of(string enemyId) => enemyId != null && byBoss.TryGetValue(enemyId, out var rule) ? rule : null;

        /// <summary>The rule of this dungeon's boss, or null.</summary>
        public static BossRule Of(Skills.DungeonDefinition dungeon) =>
            dungeon == null || dungeon.Waves.Count == 0 ? null : Of(dungeon.Waves[dungeon.Waves.Count - 1]?.Enemy?.Id);

        /// <summary>The rule as a page may show it now: a boss of whom the story has not told yet has none, until the player can really go in.</summary>
        public static BossRule ToShow(Skills.DungeonDefinition dungeon, CombatManager combat) =>
            Of(dungeon) is { } rule && (!StoryNames.IsHidden(rule.BossId) || combat != null && combat.Gate(dungeon.Id).Length == 0) ? rule : null;
    }
}
