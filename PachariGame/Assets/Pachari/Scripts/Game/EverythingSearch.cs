using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    public enum SearchGroup { Journal, Skills, Items, Recipes, Monsters, Areas, Dungeons, Quests, Town, Shop, Pages }

    /// <summary>One thing the search box can find. <see cref="Id"/> and <see cref="Extra"/> say what to open.</summary>
    public sealed class SearchEntry
    {
        public SearchGroup Group;
        public string Id = "", Extra = "", Name = "", Note = "";
        /// <summary>The fighting style the page opens in; empty for the one the player fights with.</summary>
        public string Style = "";
        /// <summary>Other words that find it too, when nothing is called by them.</summary>
        public string Words = "";
        /// <summary>Only for a thing the player has not found: its name, which finds it but is never shown. <see cref="Name"/> is "???" then.</summary>
        public string HiddenName = "";
        public bool IsHidden => HiddenName.Length > 0;
        /// <summary>What it is called on its own page.</summary>
        public string RealName => IsHidden ? HiddenName : Name;
        public Texture2D Icon;
    }

    public sealed class SearchResults
    {
        public readonly List<(SearchGroup group, List<SearchEntry> entries, int more)> Groups = new();
        public int Count => Groups.Sum(g => g.entries.Count + g.more);
    }

    /// <summary>
    /// Finds anything in the game by name, for the search of the journal. It never gives away what the player has not come across
    /// (<see cref="Finds"/>): such a thing is found, but as "???" without a picture. Recipes above the player's level are left out.
    /// </summary>
    public sealed class EverythingSearch
    {
        public const int MostPerGroup = 5;
        public const string FireKey = "fire"; // a quest entry that is a night at the fire
        public const string SetKey = "set", StoryKey = "story", PersonKey = "person"; // what a page of the journal is

        private readonly List<SearchEntry> entries = new();
        public IReadOnlyList<SearchEntry> All => entries;

        public static string GroupName(SearchGroup group) => group switch
        {
            SearchGroup.Journal => "Your journal",
            SearchGroup.Recipes => "Recipes and gathering",
            SearchGroup.Areas => "Places to fight",
            SearchGroup.Dungeons => "Dungeons and raids",
            SearchGroup.Town => "Town buildings",
            SearchGroup.Pages => "Pages and settings",
            _ => group.ToString(),
        };

        public EverythingSearch(GameSession session, SkillDatabase database)
        {
            if (session == null || database == null) return;
            var skills = database.Skills.Where(s => s != null).ToList();
            var finds = session.Finds;
            var elsewhere = new HashSet<string>(); // unknown items that a recipe or an offer stands for
            AddJournal(session);
            foreach (var skill in skills)
            {
                Add(SearchGroup.Skills, skill.Id, skill.DisplayName, $"Level {session.Skills.GetLevel(skill.Id)}", skill.Icon);
                if (skill.Id switch { "melee" => "melee combat fight", "ranged" => "ranged archer combat fight", "magic" => "magic wizard combat fight", "defence" => "combat fight", _ => "" } is { Length: > 0 } words)
                    entries[^1].Words = words;
            }

            foreach (var item in database.AllItems)
            {
                if (!finds.IsKnown(item)) continue;
                long have = session.Inventory.Count(item.Id);
                Add(SearchGroup.Items, item.Id, item.DisplayName, have > 0 ? $"{have:N0} in your bank" : "", item.Icon);
            }

            foreach (var skill in skills)
            {
                foreach (var action in skill.Actions.Concat(session.Secrets.KnownOf(skill)))
                    if (action != null && action.IsUnlocked(session.Skills))
                        AddFor(action.Item, SearchGroup.Recipes, action.Id, action.DisplayName, $"{skill.DisplayName}, level {action.RequiredLevel}", action.Item != null ? action.Item.Icon : skill.Icon, skill.Id);
                foreach (var crop in skill.Crops)
                    if (crop != null && session.Skills.GetLevel(skill.Id) >= crop.RequiredLevel)
                        AddFor(crop.ProduceItem, SearchGroup.Recipes, crop.Id, crop.DisplayName, $"{skill.DisplayName}, level {crop.RequiredLevel}", crop.ProduceItem != null ? crop.ProduceItem.Icon : skill.Icon, skill.Id);
            }

            var met = new HashSet<string>();
            foreach (var place in session.Book.Places)
                foreach (var enemy in place.Enemies)
                    if (met.Add(enemy.Id)) AddOne(finds.IsMet(enemy.Id), SearchGroup.Monsters, enemy.Id, enemy.DisplayName, $"Level {enemy.Level}{(enemy.IsBoss ? " boss" : "")}, {place.Name}", enemy.Icon);

            foreach (var area in database.CombatAreas)
                if (area != null) Add(SearchGroup.Areas, area.Id, area.DisplayName, $"From level {area.RequiredLevel}", area.Enemies.FirstOrDefault(e => e != null && finds.IsMet(e.Id))?.Icon);
            foreach (var dungeon in database.Dungeons)
                if (dungeon != null) Add(SearchGroup.Dungeons, dungeon.Id, dungeon.DisplayName, $"Dungeon, from level {dungeon.RecommendedLevel}", finds.IsKnown(dungeon.Chest) ? dungeon.Chest.Icon : null);
            Add(SearchGroup.Dungeons, "tower", "The Endless Tower", $"From level {TowerCatalog.MinimumLevel}", null, "tower");
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                Add(SearchGroup.Dungeons, boss.Id, boss.Name, boss.IsGiant ? "Weekend giant" : $"Weekend raid, level {boss.MinimumLevel}", null, "raid");

            foreach (var quest in session.Quests.Shown)
                Add(SearchGroup.Quests, quest.Id, quest.Title, $"Act {quest.ActNumber}, {quest.ActTitle}", null);
            if (StorySwitch.IsOn) foreach (var scene in session.Fire.All.Where(session.Fire.HasCome))
                Add(SearchGroup.Quests, scene.Id, scene.Title, $"{scene.Kind}, act {scene.Act}", null, FireKey);
            foreach (var building in TownCatalog.Buildings)
                Add(SearchGroup.Town, building.Id, building.Name, $"Level {session.Town.GetLevel(building.Id)}{(TownConditions.Holding(session, building.Id) is { } waits ? $", next needs {waits.Short(session)}" : "")}", null);

            foreach (var offer in ShopCatalog.GetOffers(database))
                if (offer?.Item != null) AddFor(offer.Item, SearchGroup.Shop, offer.Item.Id, offer.Item.DisplayName, $"{offer.UnitsPerPurchase:N0} for {offer.GoldCost:N0} gold", offer.Item.Icon, ShopTabs.KeyFor(offer));
            foreach (var upgrade in ToolUpgrades.All(database))
                Add(SearchGroup.Shop, upgrade.Id, upgrade.FullName, session.Tools.Owns(upgrade.Id) ? "Upgrade, you have it" : $"Upgrade, {upgrade.GoldCost:N0} gold", database.Get(upgrade.SkillId)?.Icon, "upgrade");
            Add(SearchGroup.Shop, "bankspace", "Bank space", $"{session.Inventory.Capacity} slots now", null, "bankspace");
            foreach (var look in Wardrobe.HunterItems)
                Add(SearchGroup.Shop, look.Id, look.Name, $"{(look.IsDye ? "Dye" : "Outfit")}, {(session.Wardrobe.Owns(look.Id) ? "yours" : "for contract marks")}", null, "outfit");
            foreach (var (skillId, dye) in LevelGoalCatalog.Dyes)
                Add(SearchGroup.Shop, dye.Id, dye.Name, session.Wardrobe.Owns(dye.Id) ? "Dye, yours" : $"Dye, for level {LevelGoalCatalog.GoalOfLook(dye.Id).Level} {CombatManager.InSkill(database.Get(skillId))}", null, "outfit");
            foreach (var look in Wardrobe.Items)
                Add(SearchGroup.Shop, look.Id, look.Name, session.Wardrobe.Owns(look.Id) ? $"{(look.IsDye ? "Dye" : "Outfit")}, yours" : $"{(look.IsDye ? "Dye" : "Outfit")}, {look.GoldCost:N0} gold", null, "outfit");
            foreach (var page in GamePages.All.Where(GamePages.IsHere))
                entries.Add(new SearchEntry { Group = SearchGroup.Pages, Id = page.Id, Name = page.Name, Note = page.Note, Words = GamePages.WordsFor(page) });

            // An unknown item is one line: where it is made or sold if the player can go there, else that it exists.
            foreach (var item in database.AllItems)
                if (item != null && !finds.IsKnown(item) && !elsewhere.Contains(item.Id))
                    AddOne(false, SearchGroup.Items, item.Id, item.DisplayName, finds.HintFor(item) is { Length: > 0 } hint ? hint : "Not found yet", null);

            void AddFor(ItemDefinition item, SearchGroup group, string id, string name, string note, Texture2D icon, string extra)
            {
                bool known = item == null || finds.IsKnown(item);
                if (!known && name.Contains(item.DisplayName)) elsewhere.Add(item.Id); // "Tan boar hide" would not be found by the name of the leather
                AddOne(known, group, id, name, note, icon, extra);
            }
        }

        // The pages of the journal itself: its sets, its stories and the people met. Their names are no secret there.
        private void AddJournal(GameSession session)
        {
            foreach (var set in session.ItemSets.All.Where(s => s.Kind != SetKind.Pages)) // a story is found as the story
                Add(SearchGroup.Journal, set.Id, set.Name, $"Set, {session.ItemSets.FoundIn(set)} of {set.Pieces.Count}", null, SetKey);
            foreach (var story in Stories.All)
                Add(SearchGroup.Journal, story.Id, story.Name, $"Story, {session.Stories.CountOf(story)} of {story.Pages.Count} pages", null, StoryKey);
            if (StorySwitch.IsOn) foreach (var person in session.People.Met)
                Add(SearchGroup.Journal, person.Id, person.Name, "Someone you met", null, PersonKey);
        }

        private void Add(SearchGroup group, string id, string name, string note, Texture2D icon, string extra = "")
        {
            if (!string.IsNullOrEmpty(name)) entries.Add(new SearchEntry { Group = group, Id = id, Name = name, Note = note, Icon = icon, Extra = extra });
        }

        private void AddOne(bool known, SearchGroup group, string id, string name, string note, Texture2D icon, string extra = "")
        {
            if (known) Add(group, id, name, note, icon, extra);
            else if (!string.IsNullOrEmpty(name)) entries.Add(new SearchEntry { Group = group, Id = id, Name = Finds.Unknown, HiddenName = name, Note = note, Extra = extra });
        }

        /// <summary>
        /// Everything whose name has all the words typed, in groups. Names that begin with them come first, and the group with
        /// the best find is on top. A group shows five, or all of it when it is <paramref name="whole"/>. What is unknown stands at the
        /// end of its group, and not in the order of its names.
        /// </summary>
        /// <param name="top">The group that comes first whatever is found: the one of the page the player looks at.</param>
        public SearchResults Find(string text, ICollection<SearchGroup> whole = null, SearchGroup? top = null)
        {
            var results = new SearchResults();
            text = AsTheGameSpells((text ?? "").Trim());
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return results;
            var found = new List<(SearchEntry entry, int rank)>();
            foreach (var entry in entries)
            {
                int rank = Rank(entry.RealName, text, words);
                if (rank < 0 && entry.Words.Length > 0 && Rank(entry.Words, text, words) is >= 0 and < 3) rank = 4;
                if (rank >= 0) found.Add((entry, rank));
            }
            foreach (var group in found.GroupBy(f => f.entry.Group).OrderBy(g => g.Key == top ? 0 : 1).ThenBy(g => g.Min(f => f.rank)).ThenBy(g => g.Key))
            {
                var sorted = group.OrderBy(f => f.entry.IsHidden).ThenBy(f => f.entry.IsHidden ? 0 : f.rank).ThenBy(f => f.entry.IsHidden ? "" : f.entry.Name, StringComparer.CurrentCultureIgnoreCase).Select(f => f.entry).ToList();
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
