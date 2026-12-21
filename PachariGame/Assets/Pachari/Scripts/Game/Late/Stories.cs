using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    public enum PageSource
    {
        /// <summary>Turns up while working in a skill.</summary>
        Skill,
        /// <summary>Turns up while fighting in an area.</summary>
        Area,
        /// <summary>Lies at the end of a dungeon, alone or together.</summary>
        Dungeon,
        /// <summary>From a raid boss, or from Garrick Thorn after enough contracts, so nobody needs a party for it.</summary>
        Raid,
        /// <summary>In the first treasure chest.</summary>
        Treasure,
        Town, Tower,
    }

    /// <summary>One page of a story and where it lies.</summary>
    public sealed class StoryPage
    {
        /// <summary>"story.number", as it is saved.</summary>
        public string Id { get; internal set; }
        public Story Story { get; internal set; }
        public PageSource Source { get; }
        public string Target { get; }
        /// <summary>Contracts for a raid page, building levels for a town page, the floor for a tower page.</summary>
        public int Amount { get; }
        public string Hint { get; }
        public string Text { get; }

        public StoryPage(PageSource source, string target, int amount, string hint, string text)
        { Source = source; Target = target; Amount = amount; Hint = hint; Text = text; }
    }

    /// <summary>Five pages that belong together. All of them give a title.</summary>
    public sealed class Story
    {
        /// <summary>Also the name of its picture in Resources/Pachari/Stories.</summary>
        public string Id { get; }
        public string Name { get; }
        public string Title { get; }
        public IReadOnlyList<StoryPage> Pages { get; }

        public Story(string id, string name, string title, params StoryPage[] pages)
        {
            Id = id; Name = name; Title = title; Pages = pages;
            for (int i = 0; i < pages.Length; i++) { pages[i].Story = this; pages[i].Id = $"{id}.{i + 1}"; }
        }
    }

    /// <summary>
    /// The story pages: short texts found while working, in dungeons, from the great beasts, in the town and in a treasure
    /// chest. They tell why Pachari was lost and who its bosses were. Nothing can be missed: a page stays where it is until it
    /// is found, and the book says where to look.
    /// </summary>
    public sealed class Stories
    {
        /// <summary>Work in the right skill or place until its page turns up, on average.</summary>
        public const double HoursPerPage = .75;

        public static readonly IReadOnlyList<Story> All = new[]
        {
            new Story("fall_of_pachari", "The Fall of Pachari", "Keeper of the Star",
                new StoryPage(PageSource.Skill, "woodcutting", 0, "Cut wood. Something was carved into an old tree.",
                    "When this tree was young, a star stood still above our valley. We called it Pachari, and the town we built under it took the same name. The star never moved and never set. Nobody here was afraid of the dark."),
                new StoryPage(PageSource.Skill, "mining", 0, "Mine. The old miners left a note.",
                    "We dig by starlight, even in the deepest shaft. The light goes through stone the way water goes through cloth. Every crystal keeps a little of it. That is why they glow when you hold them."),
                new StoryPage(PageSource.Skill, "herbalism", 0, "Pick herbs. A garden book lies in the grass.",
                    "Under the star our gardens bloom in the snow. My mother boils the flowers into a tonic that wakes up tired soil. I wrote down how she does it, in case the light ever leaves us. She laughed at me for that."),
                new StoryPage(PageSource.Town, "", 5, "Build up the town by 5 levels. There is something behind an old wall.",
                    "The king has built a throne on the summit, to catch the starlight for himself alone. Five keepers went up to stop him. Tonight the sky is dark for the first time. People are packing their carts."),
                new StoryPage(PageSource.Skill, "fishing", 0, "Fish. A bottle drifts in the water.",
                    "Without the light the wells froze in summer and no bread would grow. So we took the last boat down the river. As we rowed, a small splinter of the star fell into the valley behind us. I hope somebody goes back one day and lights a fire beside it.")),

            new Story("five_keepers", "The Five Keepers", "Reader of Seals",
                new StoryPage(PageSource.Dungeon, "ashen_sanctum", 0, "Clear Ashen Sanctum. Karn left his notes there.",
                    "I am Karn, a smith, and no king. Five of us broke the star’s light into five seals, so that the man on the summit could not have it. Mine burns. I made tongs to hold it, and they are the best thing I ever made. By now I no longer need them, and that frightens me."),
                new StoryPage(PageSource.Dungeon, "tidal_court", 0, "Clear Tidal Court. Something is written on the wall there.",
                    "She carried the second seal to the court by the sea and swore to guard it. The sea came to look at the light, and it did not go back. Her people drowned, and she did not feel the water. She would not let go. They call her the Drowned Crown now, and she does not remember her name."),
                new StoryPage(PageSource.Dungeon, "spiritwood_hollow", 0, "Clear Spiritwood Hollow. Look under the roots.",
                    "The third keeper was a hunter who spoke with animals. He gave his seal to a white stag, because a stag wants no throne. The seal ate the stag from the inside and left the horns standing. The hunter carved a flute from a fallen branch and played for it every night, until he was gone too."),
                new StoryPage(PageSource.Dungeon, "void_citadel", 0, "Clear the Citadel of the Black Sun. The queen kept a diary.",
                    "I, Veyra, am the youngest of the five. First I could not put the light down. Then my hands stopped feeling the cold, and I was glad. With my own hand I burnt my star into a servant girl’s cheek today, so that she remembers where she belongs. I looked into the mirror afterwards. Somebody there was smiling. I must find out who that is."),
                new StoryPage(PageSource.Dungeon, "starfall_raid", 0, "Clear the Starfall Nest. The last keeper was there.",
                    "The fifth keeper took her seal back up to the summit, to the place where the star once stood. She thought it would be lonely. Something else came down to it first, with many heads, and it has slept around the light ever since. If someone breaks all five seals, the light will be free. But the king is still up there, waiting for it.")),

            new Story("old_road", "The Old Road", "Walker of the Old Road",
                new StoryPage(PageSource.Dungeon, "hobgoblin_camp", 0, "Clear Ghelbak's Camp. Their chief collects paper.",
                    "Day 1. We left Pachari with nine carts and my aunt’s goose. The hobgoblins at the edge of the forest wanted a toll. Their chief, a Ghelbak, took the fish soup and gave us back the spoon. I think that is polite for a hobgoblin."),
                new StoryPage(PageSource.Area, "bandit_trail", 0, "Fight on the Bandit Trail. A traveler lost a diary.",
                    "Day 4. The bandits on this road were guards of the king once. Nobody pays them any more, so now everybody does. One of them helped us mend a wheel. Then he took the wheel."),
                new StoryPage(PageSource.Dungeon, "sunken_mine", 0, "Clear Sunken Mine. The warden kept things in his pockets.",
                    "Day 9. The road goes through the old mine, and the mine is full of water. A man with a lantern showed us the way and would not come out with us. He said he would keep the light on until everyone was through. I looked back, and he was still standing there."),
                new StoryPage(PageSource.Area, "misty_marsh", 0, "Fight in the Misty Marsh. Something sticks out of the mud.",
                    "Day 15. In the marsh we took turns on night watch. My aunt baked a pie for the watch, and it kept our hands steady and our eyes open until morning. I am writing the recipe on the back of this page. The goose will not go near the water."),
                new StoryPage(PageSource.Treasure, "", 0, "Dig up a treasure. A traveler hid the last page with it.",
                    "Day 30. We are safe, and I have buried what we could not carry. I drew maps and tore them up, so no one thief can find it all. If you are reading this, you went back. Please light the fires, and say hello to the man with the lantern.")),

            new Story("great_beasts", "The Great Beasts", "Teller of Beasts",
                new StoryPage(PageSource.Raid, "mirejaw", 2, "Beat Mirejaw in a raid, or finish 2 contracts for Garrick Thorn.",
                    "Garrick’s notes, first page. Mirejaw was a small marsh beast when the star went out. It ate what the carts left behind, and then it ate the carts. Its plates are mud, bones and wagon boards. Some of the boards still have names on them."),
                new StoryPage(PageSource.Raid, "tidemother", 6, "Beat the Tidemother in a raid, or finish 6 contracts for Garrick Thorn.",
                    "Second page. Before the sea took the ruins, the temple there rang its bells for the Tidemother every evening. Now the crabs ring them, always at the wrong time. She comes up to see who it is. She is not angry at you, she is looking for her people."),
                new StoryPage(PageSource.Raid, "cinderhorn", 12, "Beat Cinderhorn in a raid, or finish 12 contracts for Garrick Thorn.",
                    "Third page. Karn built a giant of black glass to carry his seal when his own hands began to burn. He called it Cinderhorn and gave it a furnace for a heart. It did the job well. Nobody ever told it that the job was over."),
                new StoryPage(PageSource.Raid, "nightmaw", 20, "Beat Nightmaw in a raid, or finish 20 contracts for Garrick Thorn.",
                    "Fourth page. When the star broke, many sparks fell at night, and something in the dark caught one in its mouth. That was Nightmaw. It has been hungry ever since, because light does not fill you up. Keep your lamp behind your back."),
                new StoryPage(PageSource.Raid, "weekend_giant", 4, "Beat Old Grumblestone, or finish 4 contracts for Garrick Thorn.",
                    "Last page. Old Grumblestone is a hill. He slept well while the star was shining and badly ever since, so on weekends he goes for a walk. I asked him what he wants, and he said quiet. Then he sat down on my tent.")),

            new Story("forgotten_crowns", "The Forgotten Crowns", "Finder of Crowns",
                new StoryPage(PageSource.Dungeon, "clockwork_cellar", 0, "Clear The Clockmaker's Cellar. Old Tock writes everything down.",
                    "The king asked me for a clock that could tell when the star would set. It never sets, I told him, and he said to build it anyway. So I, Tock, made a clock with one hand that never moves. One evening it moved, and I have not dared to open the door since."),
                new StoryPage(PageSource.Dungeon, "frostbound_crypt", 0, "Clear The Frostbound Crypt. There is a letter in the ice.",
                    "To my brother on the summit. You asked for my soldiers to guard your throne, and I said no. Now my land has no summer, and I think you know why. We will lie down here and wait until the light comes back. Hroth."),
                new StoryPage(PageSource.Dungeon, "buried_sun", 0, "Clear the Temple of the Buried Sun. A prayer is cut into the gold.",
                    "Queen Neferis saw the star go out from her desert. She said: then I will be the sun. She had herself covered in gold and carried under the sand, so she could rise in the morning. Morning has not come for her yet. Be kind when you tell her."),
                new StoryPage(PageSource.Tower, "", 10, "Beat floor 10 of the Endless Tower. Somebody scratched the wall.",
                    "The king had this tower built to reach the star if the throne should fail. The builders were never told to stop. So they built on, and after a while there were floors nobody had built. I am on my way down. I have been on my way down for a long time."),
                new StoryPage(PageSource.Dungeon, "hollow_throne", 0, "Clear The Hollow Throne. The king wrote the last page himself.",
                    "I only wanted to hold it once. When the seals broke, the light came to my throne after all, and it filled me until there was no room left for me. So this is what a star is: something that cannot be owned. Thank you for letting it go. Tell them the sky is free again.")),
        };

        private static readonly Dictionary<string, StoryPage> ById = All.SelectMany(s => s.Pages).ToDictionary(p => p.Id, StringComparer.Ordinal);
        public static StoryPage FindPage(string id) => id != null && ById.TryGetValue(id, out var page) ? page : null;
        public static Story FindStory(string id) => All.FirstOrDefault(s => s.Id == id);
        public static int PageCount => ById.Count;

        /// <summary>What to open to look for a page.</summary>
        public static SearchEntry PlaceOf(StoryPage page) => page.Source switch
        {
            PageSource.Skill => new SearchEntry { Group = SearchGroup.Skills, Id = page.Target },
            PageSource.Area => new SearchEntry { Group = SearchGroup.Areas, Id = page.Target },
            PageSource.Dungeon => new SearchEntry { Group = SearchGroup.Dungeons, Id = page.Target },
            PageSource.Tower => new SearchEntry { Group = SearchGroup.Dungeons, Id = "tower", Extra = "tower" },
            PageSource.Treasure => new SearchEntry { Group = SearchGroup.Pages, Id = "journal.map" },
            PageSource.Raid => new SearchEntry { Group = SearchGroup.Pages, Id = "contracts" },
            _ => new SearchEntry { Group = SearchGroup.Pages, Id = "town" },
        };

        private readonly GameSession session;
        private readonly HashSet<string> found = new(StringComparer.Ordinal);
        /// <summary>Tests can swap in seeded dice.</summary>
        public Random Dice { get; set; } = new();

        /// <summary>A page was found.</summary>
        public event Action<StoryPage> Found;

        public int FoundCount => found.Count;
        public bool Has(StoryPage page) => page != null && found.Contains(page.Id);
        public int CountOf(Story story) => story?.Pages.Count(Has) ?? 0;
        public bool IsWhole(Story story) => story != null && story.Pages.All(Has);

        public Stories(GameSession session) => this.session = session;

        public bool Find(StoryPage page)
        {
            if (page == null || !found.Add(page.Id)) return false;
            Found?.Invoke(page);
            return true;
        }

        // ---- Where they come from ----

        /// <summary>Time worked. The chance follows the time, so one long stretch is worth as much as many short ones.</summary>
        public void Work(string skillId, string placeId, double seconds)
        {
            if (seconds <= 0 || found.Count == ById.Count) return;
            foreach (var story in All)
                foreach (var page in story.Pages)
                {
                    bool here = page.Source == PageSource.Skill && page.Target == skillId || page.Source == PageSource.Area && page.Target == placeId;
                    if (here && !Has(page) && Dice.NextDouble() < 1 - Math.Exp(-seconds / (HoursPerPage * 3600))) Find(page);
                }
        }

        public void DungeonCleared(string dungeonId) => Find(ById.Values.FirstOrDefault(p => p.Source == PageSource.Dungeon && p.Target == dungeonId));

        public void BossBeaten(string bossId) => Find(ById.Values.FirstOrDefault(p => p.Source == PageSource.Raid && p.Target == bossId));

        internal StoryPage FromTreasure()
        {
            var page = ById.Values.FirstOrDefault(p => p.Source == PageSource.Treasure && !Has(p));
            return Find(page) ? page : null;
        }

        /// <summary>The pages that follow from what the player has done: raids and contracts, the town and the tower. Called about once a second.</summary>
        public void Check()
        {
            if (found.Count == ById.Count) return;
            foreach (var page in ById.Values) if (!Has(page) && IsEarned(page)) Find(page);
        }

        private bool IsEarned(StoryPage page) => page.Source switch
        {
            PageSource.Raid => session.Contracts.DoneCount >= page.Amount || session.Raids.HasTrophy(page.Target),
            PageSource.Town => session.Stats.Get(GameStats.TownUpgrades) >= page.Amount,
            PageSource.Tower => session.Tower.BestFloor >= page.Amount,
            _ => false,
        };

        // ---- Saving ----

        public void Save(SaveData data) => data.storyPages = found.OrderBy(id => id, StringComparer.Ordinal).ToList();

        public void Restore(SaveData data)
        {
            found.Clear();
            foreach (string id in data?.storyPages ?? new List<string>()) if (FindPage(id) != null) found.Add(id);
        }

        /// <summary>An older profile gets the pages it has earned already without a message for each; returns how many.</summary>
        internal int CatchUp()
        {
            int before = found.Count;
            foreach (var page in ById.Values) if (IsEarned(page)) found.Add(page.Id);
            return found.Count - before;
        }
    }
}
