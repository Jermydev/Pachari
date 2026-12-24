using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    public enum SearchGroup { Skills, Items, Recipes, Monsters, Areas, Dungeons, Quests, Town, Shop, Pages }

    /// <summary>One thing the search box can find. <see cref="Id"/> and <see cref="Extra"/> say what to open.</summary>
    public sealed class SearchEntry
    {
        public SearchGroup Group;
        public string Id = "", Extra = "", Name = "", Note = "";
        /// <summary>The fighting style the page opens in; empty for the one the player fights with.</summary>
        public string Style = "";
        /// <summary>Other words that find it too, when nothing is called by them.</summary>
        public string Words = "";
        public Texture2D Icon;
    }

    public sealed class SearchResults
    {
        public readonly List<(SearchGroup group, List<SearchEntry> entries, int more)> Groups = new();
        public int Count => Groups.Sum(g => g.entries.Count + g.more);
    }

    /// <summary>
    /// Finds anything in the game by name. It never gives away what the game still keeps secret: recipes above the player's
    /// level, and items that only monsters, dungeon chests and raids drop until the player has found one (as in the monster book).
    /// </summary>
    public sealed class EverythingSearch
    {
        public const int MostPerGroup = 5;
        public const string FireKey = "fire"; // a quest entry that is a night at the fire

        private readonly List<SearchEntry> entries = new();
        public IReadOnlyList<SearchEntry> All => entries;
        /// <summary>How many items are left out because the player has not found them yet.</summary>
        public int HiddenItems { get; private set; }

        public static string GroupName(SearchGroup group) => group switch
        {
            SearchGroup.Recipes => "Recipes and gathering",
            SearchGroup.Areas => "Combat areas",
            SearchGroup.Dungeons => "Dungeons and raids",
            SearchGroup.Town => "Town buildings",
            SearchGroup.Pages => "Pages and settings",
            _ => group.ToString(),
        };

        public EverythingSearch(GameSession session, SkillDatabase database)
        {
            if (session == null || database == null) return;
            var skills = database.Skills.Where(s => s != null).ToList();
            foreach (var skill in skills)
                Add(SearchGroup.Skills, skill.Id, skill.DisplayName, $"Level {session.Skills.GetLevel(skill.Id)}", skill.Icon);

            var secret = SecretItems(session, database);
            HiddenItems = secret.Count;
            foreach (var item in database.AllItems)
            {
                if (item == null || secret.Contains(item.Id) || session.Secrets.IsHidden(item)) continue;
                long have = session.Inventory.Count(item.Id);
                Add(SearchGroup.Items, item.Id, item.DisplayName, have > 0 ? $"{have:N0} in your bank" : "", item.Icon);
            }

            foreach (var skill in skills)
            {
                foreach (var action in skill.Actions.Concat(session.Secrets.KnownOf(skill)))
                    if (action != null && action.IsUnlocked(session.Skills))
                        Add(SearchGroup.Recipes, action.Id, action.DisplayName, $"{skill.DisplayName}, level {action.RequiredLevel}", action.Item != null ? action.Item.Icon : skill.Icon, skill.Id);
                foreach (var crop in skill.Crops)
                    if (crop != null && session.Skills.GetLevel(skill.Id) >= crop.RequiredLevel)
                        Add(SearchGroup.Recipes, crop.Id, crop.DisplayName, $"{skill.DisplayName}, level {crop.RequiredLevel}", crop.ProduceItem != null ? crop.ProduceItem.Icon : skill.Icon, skill.Id);
            }

            var met = new HashSet<string>();
            foreach (var place in session.Book.Places)
                foreach (var enemy in place.Enemies)
                    if (met.Add(enemy.Id)) Add(SearchGroup.Monsters, enemy.Id, enemy.DisplayName, $"Level {enemy.Level}{(enemy.IsBoss ? " boss" : "")}, {place.Name}", enemy.Icon);

            foreach (var area in database.CombatAreas)
                if (area != null) Add(SearchGroup.Areas, area.Id, area.DisplayName, $"From level {area.RequiredLevel}", area.Enemies.FirstOrDefault(e => e != null)?.Icon);
            foreach (var dungeon in database.Dungeons)
                if (dungeon != null) Add(SearchGroup.Dungeons, dungeon.Id, dungeon.DisplayName, $"Dungeon, from level {dungeon.RecommendedLevel}", dungeon.Chest != null ? dungeon.Chest.Icon : null);
            Add(SearchGroup.Dungeons, "tower", "The Endless Tower", $"From level {TowerCatalog.MinimumLevel}", null, "tower");
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                Add(SearchGroup.Dungeons, boss.Id, boss.Name, boss.IsGiant ? "Weekend giant" : $"Weekend raid, level {boss.Level}", null, "raid");

            foreach (var quest in session.Quests.Shown)
                Add(SearchGroup.Quests, quest.Id, quest.Title, $"Act {quest.ActNumber}, {quest.ActTitle}", null);
            if (StorySwitch.IsOn) foreach (var scene in session.Fire.All.Where(session.Fire.HasCome))
                Add(SearchGroup.Quests, scene.Id, scene.Title, $"{scene.Kind}, act {scene.Act}", null, FireKey);
            foreach (var building in TownCatalog.Buildings)
                Add(SearchGroup.Town, building.Id, building.Name, $"Level {session.Town.GetLevel(building.Id)}{(TownConditions.Holding(session, building.Id) is { } waits ? $", next needs {waits.Short(session)}" : "")}", null);

            foreach (var offer in ShopCatalog.GetOffers(database))
                if (offer?.Item != null) Add(SearchGroup.Shop, offer.Item.Id, offer.Item.DisplayName, $"{offer.UnitsPerPurchase:N0} for {offer.GoldCost:N0} gold", offer.Item.Icon, ShopTabs.KeyFor(offer));
            foreach (var upgrade in ToolUpgrades.All(database))
                Add(SearchGroup.Shop, upgrade.Id, upgrade.FullName, session.Tools.Owns(upgrade.Id) ? "Upgrade, you have it" : $"Upgrade, {upgrade.GoldCost:N0} gold", database.Get(upgrade.SkillId)?.Icon, "upgrade");
            Add(SearchGroup.Shop, "bankspace", "Bank space", $"{session.Inventory.Capacity} slots now", null, "bankspace");
            foreach (var look in Wardrobe.HunterItems)
                Add(SearchGroup.Shop, look.Id, look.Name, $"{(look.IsDye ? "Dye" : "Outfit")}, {(session.Wardrobe.Owns(look.Id) ? "yours" : "for contract marks")}", null, "outfit");
            foreach (var (skillId, dye) in LevelGoalCatalog.Dyes)
                Add(SearchGroup.Shop, dye.Id, dye.Name, session.Wardrobe.Owns(dye.Id) ? "Dye, yours" : $"Dye, for level 75 in {database.Get(skillId)?.DisplayName}", null, "outfit");
            foreach (var look in Wardrobe.Items)
                Add(SearchGroup.Shop, look.Id, look.Name, session.Wardrobe.Owns(look.Id) ? $"{(look.IsDye ? "Dye" : "Outfit")}, yours" : $"{(look.IsDye ? "Dye" : "Outfit")}, {look.GoldCost:N0} gold", null, "outfit");
            foreach (var page in GamePages.All.Where(p => StorySwitch.IsOn || p.Id != GamePages.People))
                entries.Add(new SearchEntry { Group = SearchGroup.Pages, Id = page.Id, Name = page.Name, Note = page.Note, Words = page.Words });
        }

        private void Add(SearchGroup group, string id, string name, string note, Texture2D icon, string extra = "")
        {
            if (!string.IsNullOrEmpty(name)) entries.Add(new SearchEntry { Group = group, Id = id, Name = name, Note = note, Icon = icon, Extra = extra });
        }

        /// <summary>Items with no other way to get them than a fight, which the player has not found yet.</summary>
        public static HashSet<string> SecretItems(GameSession session, SkillDatabase database)
        {
            var dropped = new HashSet<string>();
            void Drop(ItemDefinition item) { if (item != null) dropped.Add(item.Id); }
            foreach (var area in database.CombatAreas) if (area != null) foreach (var enemy in area.Enemies) if (enemy != null) foreach (var drop in enemy.Drops) Drop(drop?.Item);
            foreach (var dungeon in database.Dungeons)
            {
                if (dungeon == null) continue;
                foreach (var wave in dungeon.Waves) if (wave?.Enemy != null) foreach (var drop in wave.Enemy.Drops) Drop(drop?.Item);
                foreach (var drop in dungeon.ChestDrops) Drop(drop?.Item);
            }
            foreach (var item in RaidCatalog.RewardItems(database)) Drop(item);

            void Known(ItemDefinition item) { if (item != null) dropped.Remove(item.Id); }
            foreach (var skill in database.Skills)
            {
                if (skill == null) continue;
                foreach (var action in skill.Actions)
                {
                    if (action == null) continue;
                    Known(action.Item);
                    foreach (var extra in action.Byproducts) Known(extra.item);
                    foreach (var extra in action.ChanceDrops) Known(extra.item);
                    foreach (var table in action.RodTables) if (table?.catches != null) foreach (var entry in table.catches) Known(entry.item);
                }
                foreach (var crop in skill.Crops) { Known(crop?.ProduceItem); Known(crop?.SeedItem); }
            }
            foreach (var offer in ShopCatalog.GetOffers(database)) Known(offer?.Item);
            foreach (var quest in session.Quests.Definitions) foreach (var (item, _) in session.Quests.GetResolvedRewards(quest)) Known(item);
            dropped.ExceptWith(session.Statistics.FoundItemIds);
            dropped.RemoveWhere(id => session.Inventory.Count(id) > 0 || session.Equipment.Wears(id));
            return dropped;
        }

        /// <summary>
        /// Everything whose name has all the words typed, in groups. Names that begin with them come first, and the group with
        /// the best find is on top. A group shows five, or all of it when it is <paramref name="whole"/>.
        /// </summary>
        public SearchResults Find(string text, ICollection<SearchGroup> whole = null)
        {
            var results = new SearchResults();
            text = AsTheGameSpells((text ?? "").Trim());
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return results;
            var found = new List<(SearchEntry entry, int rank)>();
            foreach (var entry in entries)
            {
                int rank = Rank(entry.Name, text, words);
                if (rank < 0 && entry.Words.Length > 0 && Rank(entry.Words, text, words) is >= 0 and < 3) rank = 4;
                if (rank >= 0) found.Add((entry, rank));
            }
            foreach (var group in found.GroupBy(f => f.entry.Group).OrderBy(g => g.Min(f => f.rank)).ThenBy(g => g.Key))
            {
                var sorted = group.OrderBy(f => f.rank).ThenBy(f => f.entry.Name, StringComparer.CurrentCultureIgnoreCase).Select(f => f.entry).ToList();
                int shown = whole != null && whole.Contains(group.Key) ? sorted.Count : Math.Min(MostPerGroup, sorted.Count);
                results.Groups.Add((group.Key, sorted.Take(shown).ToList(), sorted.Count - shown));
            }
            return results;
        }

        // Whoever knows the game from before, or writes British English, finds the same things.
        private static readonly (string british, string american)[] Spellings = { ("defenc", "defens"), ("armour", "armor"), ("sabre", "saber"), ("plough", "plow"), ("catalogue", "catalog") };
        private static string AsTheGameSpells(string text)
        {
            foreach (var (british, american) in Spellings) text = text.Replace(british, american, StringComparison.OrdinalIgnoreCase);
            return text;
        }

        // 0: the whole name, 1: the name begins with it, 2: every word begins a word of the name, 3: somewhere in it, -1: no.
        private static int Rank(string name, string text, string[] words)
        {
            if (string.Equals(name, text, StringComparison.CurrentCultureIgnoreCase)) return 0;
            if (name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)) return 1;
            int rank = 2;
            foreach (string word in words)
            {
                int at = name.IndexOf(word, StringComparison.CurrentCultureIgnoreCase);
                if (at < 0) return -1;
                while (at > 0 && char.IsLetterOrDigit(name[at - 1]))
                {
                    at = at + 1 < name.Length ? name.IndexOf(word, at + 1, StringComparison.CurrentCultureIgnoreCase) : -1;
                    if (at < 0) { rank = 3; break; }
                }
            }
            return rank;
        }
    }
}
