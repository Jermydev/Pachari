using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What a new level brings: recipes and things to gather, and since December 29, 2026 also special attacks, places, enemies, dungeons, raids, gear that
    /// can be put on now and upgrades in the shop. The small message at a level reads it (MainScreenController.Lively). Only what is really open now is
    /// named: no place whose gate is still closed, no upgrade whose step before is not bought, no recipe the player had already.
    /// </summary>
    public sealed class NewThings
    {
        /// <summary>So many are named, the others are counted. With longer names than one line holds it is only the first.</summary>
        public const int MostNamed = 2;
        /// <summary>The bottom bar shows one line of each message and cuts the rest away.</summary>
        internal const int MostLetters = 60;

        // ---- All words of the message ----
        internal static string AttackWords(string name) => $"the attack {name}";
        internal static string RaidWords(string name) => $"a raid on {ItemCatalog.InText(name)}";
        internal const string TowerWords = "the Endless Tower", ContractWords = "contracts", GearWords = "more gear to wear";
        internal static string PieceWords(ItemDefinition item) =>
            $"{item.DisplayName} to {(ItemDefinition.IsBodyArmour(item.EquipmentSlot) || item.IsShield || ItemDefinition.IsRingSlot(item.EquipmentSlot) || item.EquipmentSlot is EquipmentSlot.Accessory or EquipmentSlot.Charm ? "wear" : "use")}";
        /// <summary>A piece of armor for somebody whose whole set is worth more until its other pieces are there: the game does not send them to put it on.</summary>
        internal static string SetPieceWords(ItemDefinition item) => $"{item.DisplayName} for your next set";
        internal static string UpgradeWords(string name) => $"{name} in the Shop";
        internal static string UpgradesWords(int count) => $"{count} upgrades in the Shop";
        internal static string GuardWords(int health, int percent) => $"{health} health now. Guarding stops {percent}% of a heavy blow.";
        internal static string StanceWords(string name) => $"the stance {name}";
        internal const string StrikeBackWords = "Guarding sometimes strikes back at once now.";

        /// <summary>The names, the most important first. Several pieces of gear are one entry, and so are several upgrades.</summary>
        public IReadOnlyList<string> Names => names;
        /// <summary>For Defense: what guarding is worth now, a sentence of its own. Else empty.</summary>
        public string Sentence { get; private set; } = "";
        /// <summary>Where a click leads: to the first thing that is named. Null for the page of the skill.</summary>
        public SearchEntry Link { get; private set; }
        public bool Any => names.Count > 0 || Sentence.Length > 0;

        private readonly List<string> names = new();

        /// <summary>The small messages, each of them one short line: the sentence, and "New: Ember Crater, Cinderhorn Ram and 2 more".</summary>
        public IEnumerable<string> Lines => new[] { Sentence, List }.Where(line => line.Length > 0);
        /// <summary>The same in one, for the list of notifications; empty when there is nothing.</summary>
        public string Text => string.Join(" ", Lines);

        private string List => names.Count == 0 ? "" : Naming(MostNamed) is var named && named.Length <= MostLetters ? named : Naming(1);
        private string Naming(int most) => "New: " + (names.Count <= most ? string.Join(" and ", names)
            : $"{string.Join(", ", names.Take(most))} and {names.Count - most} more");

        private void Add(string name, SearchEntry link = null)
        {
            if (string.IsNullOrEmpty(name) || names.Contains(name)) return;
            names.Add(name);
            Link ??= link;
        }

        /// <summary>What the levels above the old one, up to the new one, open for this player.</summary>
        public static NewThings At(GameSession session, SkillDatabase database, SkillDefinition skill, int oldLevel, int newLevel)
        {
            var found = new NewThings();
            if (session == null || database == null || skill == null || newLevel <= oldLevel) return found;
            bool Opened(int level) => level > oldLevel && level <= newLevel;
            if (Array.IndexOf(RaidFighter.Styles, skill.Id) >= 0) found.AddFights(session, database, skill.Id, Opened);
            else if (skill.Id == "defence") found.AddDefence(session, oldLevel, newLevel);
            else found.AddWork(session, skill, Opened);
            found.AddGear(session, database, skill.Id, Opened);
            found.AddUpgrades(session, database, skill.Id, Opened);
            return found;
        }

        private void AddWork(GameSession session, SkillDefinition skill, Func<int, bool> opened)
        {
            foreach (var action in skill.Actions.Where(a => a != null && opened(a.RequiredLevel) && !session.Skills.KeepsRecipe(a.Id)).OrderByDescending(a => a.RequiredLevel))
                Add(action.CatchesFromTool ? action.WaterName : action.Item != null && skill.Id != "hunting" ? action.Item.DisplayName : action.DisplayName,
                    skill.Id == "fishing" ? null : NextSteps.RecipeLink(action));
            if (skill.Id != "farming") return;
            foreach (var crop in skill.Crops.Where(c => c != null && opened(c.RequiredLevel)).OrderByDescending(c => c.RequiredLevel)) Add(crop.DisplayName); // a new plot has its own message
        }

        private void AddFights(GameSession session, SkillDatabase database, string style, Func<int, bool> opened)
        {
            var combat = session.Combat;
            foreach (var attack in SpecialAttacks.Of(style).Where(a => opened(a.Level)).OrderByDescending(a => a.Level))
                Add(AttackWords(attack.Name), new SearchEntry { Group = SearchGroup.Skills, Id = style });
            var open = database.CombatAreas.Where(a => a != null && combat.CanEnter(a.RequiredLevel, style) && combat.Gate(a.Id).Length == 0).ToList();
            foreach (var area in open.Where(a => opened(a.RequiredLevel)).OrderByDescending(a => a.RequiredLevel))
                Add(area.DisplayName, new SearchEntry { Group = SearchGroup.Areas, Id = area.Id, Name = area.DisplayName, Style = style });
            foreach (var dungeon in database.Dungeons.Where(d => d != null && opened(d.RecommendedLevel) && combat.Gate(d.Id).Length == 0).OrderByDescending(d => d.RecommendedLevel))
                Add(ItemCatalog.DungeonInText(dungeon.DisplayName), new SearchEntry { Group = SearchGroup.Dungeons, Id = dungeon.Id, Name = dungeon.DisplayName });
            foreach (var (area, enemy) in open.SelectMany(a => a.Enemies.Where(e => e != null && opened(Math.Max(e.Level, a.RequiredLevel)) && !opened(a.RequiredLevel)).Select(e => (a, e))).OrderByDescending(e => e.e.Level))
                Add(ItemCatalog.InText(enemy.DisplayName), new SearchEntry { Group = SearchGroup.Areas, Id = area.Id, Extra = enemy.Id, Name = area.DisplayName, Style = style });
            // Raids, the tower and contracts go by the best of the three classes: the others open nothing there.
            int others = RaidFighter.Styles.Where(s => s != style).Max(session.Skills.GetLevel);
            bool First(int level) => opened(level) && others < level;
            foreach (var boss in RaidCatalog.Bosses.Where(b => First(b.MinimumLevel)).OrderByDescending(b => b.MinimumLevel))
                Add(RaidWords(boss.Name), new SearchEntry { Group = SearchGroup.Dungeons, Id = boss.Id, Extra = "raid", Name = boss.Name });
            if (First(TowerCatalog.MinimumLevel)) Add(TowerWords, new SearchEntry { Group = SearchGroup.Dungeons, Id = "tower", Extra = "tower" });
            if (First(Contracts.MinimumLevel)) Add(ContractWords);
        }

        // Health and the guard grow with every level. They are told whenever another five in a hundred of a heavy blow are held back.
        private const int GuardStep = 5;
        private void AddDefence(GameSession session, int oldLevel, int newLevel)
        {
            if (oldLevel < GuardRules.HeavyBlowsFrom && newLevel >= GuardRules.HeavyBlowsFrom) Add(StanceWords(GuardRules.Name(session.CampStyle, Stance.HeavyBlows)));
            int held = GuardRules.WithstoodPercent(newLevel);
            if (held / GuardStep > GuardRules.WithstoodPercent(oldLevel) / GuardStep) Sentence = GuardWords(session.Combat.PlayerMaximumHealth, held);
            if (oldLevel < GuardRules.StrikesBackFrom && newLevel >= GuardRules.StrikesBackFrom) Sentence = StrikeBackWords;
        }

        // Pieces that anybody can make at some time, and whatever lies in the bank. Finds the player does not have are not named.
        private void AddGear(GameSession session, SkillDatabase database, string skillId, Func<int, bool> opened)
        {
            var pieces = new List<(ItemDefinition item, bool owned)>();
            foreach (var item in database.AllItems)
            {
                if (item == null || !item.IsEquipment || !opened(item.RequiredSkillLevel) || !IsMeasuredBy(session, item, skillId) || session.Skills.MayGoOnWearing(item.Id) || session.Equipment.Wears(item.Id)) continue;
                bool owned = session.Inventory.Count(item.Id) > 0;
                if (owned || !item.IsForAnySkill && database.FindSourceAction(item.Id) is { IsOneOff: false, IsSecret: false }) pieces.Add((item, owned));
            }
            if (pieces.Count == 0) return;
            var first = pieces.OrderByDescending(p => p.owned).ThenByDescending(p => p.item.RequiredSkillLevel).First().item;
            Add(pieces.Count > 1 ? GearWords : first.ArmourStyle is { } style && session.Combat.BetterSetThan(style, first) != null ? SetPieceWords(first) : PieceWords(first));
        }

        // Armor asks for its class, a weapon for its own skill, and what every fighter can wear for the best fighting level: that one only counts when it rose.
        private static bool IsMeasuredBy(GameSession session, ItemDefinition item, string skillId)
        {
            string asks = item.WearStyle ?? item.EquipmentSkillId;
            if (asks != "combat") return asks == skillId || item.IsForAnySkill;
            return CombatSkills.Contains(skillId) && CombatSkills.Ids.All(s => s == skillId || session.Skills.GetLevel(s) < item.RequiredSkillLevel);
        }

        private void AddUpgrades(GameSession session, SkillDatabase database, string skillId, Func<int, bool> opened)
        {
            var upgrades = ToolUpgrades.All(database).Where(u => u.SkillId == skillId && opened(u.RequiredLevel) && !session.Tools.Owns(u.Id)
                && (u.PreviousId == null || session.Tools.Owns(u.PreviousId))).OrderByDescending(u => u.RequiredLevel).ToList();
            if (upgrades.Count == 0) return;
            Add(upgrades.Count == 1 ? UpgradeWords(upgrades[0].DisplayName) : UpgradesWords(upgrades.Count),
                new SearchEntry { Group = SearchGroup.Shop, Extra = "upgrade", Id = upgrades[0].Id, Name = upgrades[0].FullName });
        }
    }
}
