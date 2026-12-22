using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The 40 names from the lore round: in the assets and in the generators, none of the old ones left where a player reads, and the spell books keep their ids.</summary>
    public class NewNamesTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private const string Editor = "Assets/Pachari/Editor/";

        // Id, old name, new name, the generator that writes it down (the same new name stands in it).
        private static readonly (string id, string old, string name, string generator)[] Items =
        {
            ("mining_tool_kit", "Geode Pick", "Wren's Geode Pick", "ProgressionContentGenerator.cs"),
            ("fishing_tool_kit", "Moonlit Rod", "Bramble's Moonlit Rod", "ProgressionContentGenerator.cs"),
            ("woodworking_tool_kit", "Whisperwood Chisel", "Bram's Whisperwood Chisel", "ProgressionContentGenerator.cs"),
            ("cooking_tool_kit", "Copperleaf Frying Pan", "Tobin's Copperleaf Pan", "ProgressionContentGenerator.cs"),
            ("smithing_tool_kit", "Masterwork Hammer", "Marla's Masterwork Hammer", "ProgressionContentGenerator.cs"),
            ("weaving_tool_kit", "Silver Shuttle", "Idda's Silver Shuttle", "ProgressionContentGenerator.cs"),
            ("alchemy_tool_kit", "Moonphase Mortar", "Ysolde's Moonphase Mortar", "ProgressionContentGenerator.cs"),
            ("fishermans_chowder", "Fisherman's Chowder", "Fish Soup for Eighteen", "CraftingProgressionGenerator.cs"),
            ("smoked_fillet_platter", "Smoked Fillet Platter", "Sea Court Fish Platter", "CookingFilletsContent.cs"),
            ("coral_fillet_stew", "Coral Fillet Stew", "Drowned Bells Fish Stew", "CookingFilletsContent.cs"),
            ("royal_fillet_banquet", "Royal Fillet Banquet", "Long Table Fish Banquet", "CookingFilletsContent.cs"),
            ("starfall_banquet", "Starfall Banquet", "Banquet of the Free Sky", "CraftingProgressionGenerator.cs"),
            ("turkey_supper", "Stuffed Turkey", "Homecoming Turkey", "FrontierContentGenerator.cs"),
            ("goose_supper", "Goose Stew", "Old Road Goose Stew", "FrontierContentGenerator.cs"),
            ("lynx_supper", "Trail Chili", "Lynx Trail Chili", "FrontierContentGenerator.cs"),
            ("old_coin", "Old Coin", "King's Old Coin", "FishingContentGenerator.cs"),
            ("apprentice_spell_book", "Apprentice Spell Book", "Lamplighter's Spell Primer", "MageGearGenerator.cs"),
            ("tome_of_the_deep_tide", "Tome of the Deep Tide", "Sea Court Tide Tome", "MageGearGenerator.cs"),
            ("book_of_thorns", "Book of Thorns", "Hunter's Book of Thorns", "MageGearGenerator.cs"),
            ("voidbound_grimoire", "Voidbound Grimoire", "Grimoire of Unsent Letters", "MageGearGenerator.cs"),
            ("cloak_of_the_night_king", "Cloak of the Night King", "Cloak of the Sleepless King", "WorkGear.txt"),
            ("soldier_tag_necklace", "Soldier Tag Necklace", "Road Guard's Tag Necklace", "WorkGear.txt"),
            ("traveler_wool_cloak", "Traveler Wool Cloak", "Nine Carts Wool Cloak", "WorkGear.txt"),
            ("tidecaller_ring", "Tidecaller Ring", "Sea Court Ring", "FishingContentGenerator.cs"),
            ("crown_of_the_deep_king", "Crown of the Deep King", "Crown of the Sea Court", "WorkGear.txt"),
            ("kilnblade", "Kilnheart Blade", "Karn's Kilnblade", "FrontierContentGenerator.cs"),
            ("pyre_staff", "Staff of Embers", "Karn's Ember Staff", "FrontierContentGenerator.cs"),
            ("coral_bow", "Tidecall", "Tidecall Bow", "FrontierContentGenerator.cs"),
            ("mainspring_sabre", "Mainspring Sabre", "Tock's Mainspring Sabre", "FightContentGenerator.cs"),
            ("winterbite", "Winterbite", "Hroth's Winter Axe", "FightContentGenerator.cs"),
            ("eclipse_fang", "Eclipse Fang", "Veyra's Eclipse Blade", "FrontierContentGenerator.cs"),
            ("hunters_compass", "Hunter's Compass", "Garrick's Compass", "FightContentGenerator.cs"),
            ("trophy_necklace", "Trophy Necklace", "Garrick's Trophy Necklace", "FightContentGenerator.cs"),
        };

        // Dungeons and enemies: id, old name, new name, generator.
        private static readonly (string id, string old, string name, string generator)[] Places =
        {
            ("starfall_raid", "Starfall Raid", "Starfall Nest", "ProgressionContentGenerator.cs"),
            ("void_citadel", "Void Citadel", "Citadel of the Black Sun", "ProgressionContentGenerator.cs"),
            ("hobgoblin_camp", "Hobgoblin Camp", "Ghelbak's Camp", "ProgressionContentGenerator.cs"),
        };

        private static readonly (string id, string old, string name, string generator)[] Enemies =
        {
            ("briar_ranger", "Briar Ranger", "Ranger of the White Stag", "FrontierContentGenerator.cs"),
            ("blackguard", "Obsidian Blackguard", "Veyra's Blackguard", "ProgressionContentGenerator.cs"),
            ("star_sentinel", "Astral Sentinel", "Throne Sentinel", "FrontierContentGenerator.cs"),
            ("tide_guard", "Tideguard", "Sea Court Guard", "FrontierContentGenerator.cs"),
        };

        // Old names that a player could still read; the plurals are searched too.
        private static readonly string[] OldNames =
            Items.Concat(Places).Concat(Enemies).Select(n => n.old).Where(o => o != "Tidecall" && o != "Old Coin" && o != "Goose Stew" && o != "Winterbite").Concat(new[] { "Obsidian Blackguards", "Astral Sentinels", "Briar Rangers", "Tideguards", "Void Citadel", "Starfall Raid", "Hobgoblin Camp", "Night King" }).Distinct().ToArray();

        private static string Source(string file) => File.ReadAllText(Editor + file);

        private IEnumerable<string> EnemyNames(string id) => database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.Id == id).Select(e => e.DisplayName).Distinct();

        [Test]
        public void EveryNewNameStandsInTheAssetsAndInItsGenerator()
        {
            foreach (var (id, _, name, generator) in Items)
            {
                Assert.AreEqual(name, database.FindItem(id).DisplayName, id);
                StringAssert.Contains(name, Source(generator), $"{id} in {generator}");
            }
            foreach (var (id, _, name, generator) in Places)
            {
                Assert.AreEqual(name, database.Dungeons.Single(d => d.Id == id).DisplayName, id);
                StringAssert.Contains(name, Source(generator), $"{id} in {generator}");
            }
            foreach (var (id, _, name, generator) in Enemies)
            {
                CollectionAssert.AreEqual(new[] { name }, EnemyNames(id).ToArray(), id);
                StringAssert.Contains(name, Source(generator), $"{id} in {generator}");
            }
        }

        [Test]
        public void TheRecipesCarryTheNewNames()
        {
            foreach (var (id, _, name, _) in Items)
            {
                var recipe = database.FindSourceAction(id);
                if (recipe == null || recipe.Ingredients.Count == 0) continue; // found while gathering, not made
                StringAssert.EndsWith(name, recipe.DisplayName, $"recipe of {id}");
            }
            Assert.AreEqual("Forge Wren's Geode Pick", database.FindSourceAction("mining_tool_kit").DisplayName);
            Assert.AreEqual("Prepare Fish Soup for Eighteen", database.FindSourceAction("fishermans_chowder").DisplayName);
            Assert.AreEqual("Bind Lamplighter's Spell Primer", database.FindSourceAction("apprentice_spell_book").DisplayName);
        }

        [Test]
        public void NoOldNameStandsInAnyTextAPlayerSees()
        {
            var seen = new List<string>();
            foreach (var item in database.AllItems) { seen.Add(item.DisplayName); seen.Add(item.Description); }
            foreach (var skill in database.Skills) foreach (var action in skill.Actions) if (action != null) seen.Add(action.DisplayName);
            foreach (var area in database.CombatAreas) { seen.Add(area.DisplayName); seen.Add(area.Description); foreach (var e in area.Enemies) seen.Add(e.DisplayName); }
            foreach (var d in database.Dungeons) { seen.Add(d.DisplayName); seen.Add(d.Description); foreach (var w in d.Waves) seen.Add(w.Enemy.DisplayName); }
            foreach (var act in StoryTexts.Acts.Values) { seen.Add(act.title); seen.Add(act.opening); seen.Add(act.ending); }
            foreach (var quest in StoryTexts.Quests.Values) { seen.Add(quest.title); seen.Add(quest.text); }
            foreach (var story in Stories.All) foreach (var page in story.Pages) { seen.Add(page.Hint); seen.Add(page.Text); }
            foreach (var page in PeoplePages.All) seen.Add(page.text);
            seen = seen.Select(t => t?.Replace('’', '\'')).ToList(); // the story's own apostrophe, the names have the plain one
            // Many new names keep the old one inside ("Wren's Geode Pick"): those are taken out before the search.
            var names = Items.Concat(Places).Concat(Enemies).Select(n => n.name).OrderByDescending(n => n.Length).ToList();
            seen = seen.Where(t => !string.IsNullOrEmpty(t)).Select(t => names.Aggregate(t, (text, name) => text.Replace(name, ""))).ToList();
            foreach (var old in OldNames)
                foreach (string text in seen)
                    StringAssert.DoesNotContain(old, text, $"old name \"{old}\"");
        }

        [Test]
        public void TheSpellBooksKeepTheirIdsAndFilesSoTheGeneratorMakesNoSecondBook()
        {
            var books = (System.Collections.IEnumerable)typeof(Pachari.Editor.MageGearGenerator).GetField("Books", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var seen = new List<string>();
            foreach (object row in books)
            {
                var fields = row.GetType().GetFields();
                string id = (string)fields[0].GetValue(row), name = (string)fields[1].GetValue(row), file = (string)fields[2].GetValue(row);
                var book = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Pachari/Data/Equipment/magic/{file}.asset");
                Assert.IsNotNull(book, $"{id}: the generator finds its file by the old name");
                Assert.AreEqual(id, book.Id);
                Assert.AreEqual(Pachari.Game.ShownNames.Of(name), book.DisplayName); // the generator says the old word of the two top materials
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SkillAction>($"Assets/Pachari/Data/Actions/Weaving/Bind {file}.asset"), $"{id}: its recipe file");
                Assert.AreEqual("weaving." + id, database.FindSourceAction(id).Id);
                seen.Add(id);
            }
            CollectionAssert.AreEquivalent(seen, database.AllItems.Where(i => i.IsSpellBook()).Select(i => i.Id), "no book without a row, no row without a book");
        }
    }
}
