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
    /// chest. They tell how Pachari was lost and who its bosses were. Nothing can be missed: a page stays where it is until it
    /// is found, and the book says where to look.
    /// </summary>
    public sealed class Stories
    {
        /// <summary>Work in the right skill or place until its page turns up, on average.</summary>
        public const double HoursPerPage = .75;

        public static readonly IReadOnlyList<Story> All = new[]
        {
            new Story("fall_of_pachari", "The Fall of Pachari", "Keeper of the Fire",
                new StoryPage(PageSource.Skill, "woodcutting", 0, "Cut wood. Something was carved into an old tree.",
                    "Here stood the first house of Pachari. We have cut signs into the trees, so that nobody gets lost in the snow. Follow them down to the valley. Whoever comes gets soup, and nobody asks where you come from. That is our only law. We could not agree on a second one."),
                new StoryPage(PageSource.Skill, "mining", 0, "Mine. The old miners left a note.",
                    "In the hungry winter the queen sent us flour, forty sacks, with her thorns on every one. She came along herself and asked each of us for our names. My hands were black, and she shook them. We have dug up a crystal for her, as big as a loaf. She has put it in her window."),
                new StoryPage(PageSource.Skill, "herbalism", 0, "Pick herbs. A garden book lies in the grass.",
                    "After the hungry winter the soil was as tired as we were. My mother boils flowers into a tonic that wakes it up. I wrote down how she does it, in case somebody needs it after us. She laughed at me for that. After us? she said. We are not going anywhere."),
                new StoryPage(PageSource.Town, "", 5, "Build up the town by 5 levels. There is something behind an old wall.",
                    "There is a board on the well now. It says to whom we may not give water. We thought that it was a mistake, and somebody wrote her a letter. The answer came after three days, and it was very friendly. Tonight the first carts are leaving. Nobody has lit a lamp."),
                new StoryPage(PageSource.Skill, "fishing", 0, "Fish. A bottle drifts in the water.",
                    "We are the last boat. They did not burn anything. They only took the fire out of the stoves, and asked if we were warm enough. I have left the key in the door, and dry wood beside the hearth. I hope that somebody goes back one day and lights it.")),

            new Story("five_keepers", "What They Wanted", "Hearer of Wishes",
                new StoryPage(PageSource.Dungeon, "ashen_sanctum", 0, "Clear Ashen Sanctum. Karn left his notes there.",
                    "She has ordered three hundred breastplates, and every one of them has to be good. I burned my hands so often that I made tongs for the hot work, and they are the best thing I ever made. Since yesterday nothing burns me any more. I hold the iron in my bare hand. That frightens me. Karn."),
                new StoryPage(PageSource.Dungeon, "tidal_court", 0, "Clear Tidal Court. Somebody wrote it on the wall of a boat.",
                    "I have run this ferry for eleven years, and I have never left anybody standing on the shore. A lady in a very fine coat came on board tonight. She asked me what I was most afraid of. That somebody goes without me, I said. She held my hand for a moment. How cold hers was!"),
                new StoryPage(PageSource.Dungeon, "spiritwood_hollow", 0, "Clear Spiritwood Hollow. Look under the roots.",
                    "I am the hunter here, and I have never shot at the white one. Today men from the castle caught him. They tried something out on him and let him run. He has not lain down since. I have carved a flute from a fallen branch, and I play for him in the evening. Sometimes he walks then."),
                new StoryPage(PageSource.Dungeon, "void_citadel", 0, "Clear the Citadel of the Black Sun. The queen kept a diary.",
                    "I don’t sleep any more, so I’ve begun to write letters. People are so pleased when somebody asks after them. Today a kitchen girl dropped a cup, and for a moment she was really afraid of me. It’s the first thing that I’ve felt since I was ill. I must find out how that works."),
                new StoryPage(PageSource.Dungeon, "starfall_raid", 0, "Clear the Starfall Nest. Somebody hid a sheet of paper under a plate.",
                    "There are nine of us, and for once we are all of one opinion. The wall is too expensive, and the lists have to stop. Somebody must say it to her face, and tonight we will. The treasurer is going to begin. She has invited us to supper, so perhaps she knows it already. It smells of fish.")),

            new Story("old_road", "The Old Road", "Walker of the Old Road",
                new StoryPage(PageSource.Dungeon, "hobgoblin_camp", 0, "Clear Ghelbak's Camp. Their chief collects paper.",
                    "Day 1. We left Pachari with nine carts and my aunt’s goose. The hobgoblins at the edge of the forest wanted a toll. Their chief, a Ghelbak, took the fish soup and gave us back the spoon. I think that is polite for a hobgoblin."),
                new StoryPage(PageSource.Area, "bandit_trail", 0, "Fight on the Bandit Trail. A traveler lost a diary.",
                    "Day 4. The bandits on this road were guards of the queen once. Nobody pays them any more, so now everybody does. One of them helped us mend a wheel. Then he took the wheel."),
                new StoryPage(PageSource.Dungeon, "sunken_mine", 0, "Clear Sunken Mine. The warden kept things in his pockets.",
                    "Day 9. The road goes through the old mine, and the mine is full of water. A man with a lantern showed us the way and would not come out with us. He said he would keep the light on until everyone was through. I looked back, and he was still standing there."),
                new StoryPage(PageSource.Area, "misty_marsh", 0, "Fight in the Misty Marsh. Something sticks out of the mud.",
                    "Day 15. In the marsh we took turns on night watch. My aunt baked a pie for the watch, and it kept our hands steady and our eyes open until morning. I am writing the recipe on the back of this page. The goose will not go near the water."),
                new StoryPage(PageSource.Treasure, "", 0, "Dig up a treasure. A traveler hid the last page with it.",
                    "Day 30. We are safe, and I have buried what we could not carry. I drew maps and tore them up, so no one thief can find it all. If you are reading this, you went back. Please light the fires, and say hello to the man with the lantern.")),

            new Story("great_beasts", "The Great Beasts", "Teller of Beasts",
                new StoryPage(PageSource.Raid, "mirejaw", 2, "Beat Mirejaw in a raid, or finish 2 contracts for Garrick Thorn.",
                    "Garrick’s notes, first page. Mirejaw was a small marsh beast when the first carts came through. It ate what they left behind, and then it ate the carts. Its plates are mud, bones and wagon boards. Some of the boards still have names on them."),
                new StoryPage(PageSource.Raid, "tidemother", 6, "Beat the Tidemother in a raid, or finish 6 contracts for Garrick Thorn.",
                    "Second page. Before the sea took the ruins, the temple there rang its bells for the Tidemother every evening. Now the crabs ring them, always at the wrong time. She comes up to see who it is. She is not angry at you, she is looking for her people."),
                new StoryPage(PageSource.Raid, "cinderhorn", 12, "Beat Cinderhorn in a raid, or finish 12 contracts for Garrick Thorn.",
                    "Third page. Karn built a giant of black glass to carry the iron up to the castle, because no mule would go there. He called it Cinderhorn and gave it a furnace for a heart. It did the job well. Nobody ever told it that the job was over."),
                new StoryPage(PageSource.Raid, "nightmaw", 20, "Beat Nightmaw in a raid, or finish 20 contracts for Garrick Thorn.",
                    "Fourth page. Once somebody lit a lamp beside every road, and something in the dark had never seen one before. It swallowed the first. That was Nightmaw. It has been hungry ever since, because light does not fill you up. Keep your lamp behind your back."),
                new StoryPage(PageSource.Raid, "weekend_giant", 4, "Beat Old Grumblestone, or finish 4 contracts for Garrick Thorn.",
                    "Last page. Old Grumblestone is a hill. He slept well until they broke stones out of him for the wall, and badly ever since, so on weekends he goes for a walk. I asked him what he wants, and he said quiet. Then he sat down on my tent.")),

            new Story("forgotten_crowns", "The Forgotten Crowns", "Finder of Crowns",
                new StoryPage(PageSource.Dungeon, "clockwork_cellar", 0, "Clear The Clockmaker's Cellar. Old Tock writes everything down.",
                    "Monday. The child has a fever, and the doctor will not say for how long. Tuesday. No better. Wednesday. The queen was here herself. I asked her for one more hour, and she said that this was really not much to ask. Thursday. I have wound up the clock. It is still Wednesday."),
                new StoryPage(PageSource.Dungeon, "frostbound_crypt", 0, "Clear The Frostbound Crypt. There is a letter in the ice.",
                    "To the queen in the north. You ask for my soldiers, and you ask so politely. The answer is no. They have children, and you have soldiers enough. If you would like to fetch them all the same, there is only one road. I shall lie down across it. Hroth."),
                new StoryPage(PageSource.Dungeon, "buried_sun", 0, "Clear the Temple of the Buried Sun. A prayer is cut into the gold.",
                    "Whoever reads this, do not be sorry for me, and do not open it. It was no bigger than a plum stone, and it was good to me, until I was no longer good to others. I have counted the bolts. Be so kind and count them once more before you go. Neferis."),
                new StoryPage(PageSource.Tower, "", 10, "Beat floor 10 of the Endless Tower. Somebody scratched the wall.",
                    "The queen would like a tower from which she can see everybody. We asked how high it should be. Higher, she said, and brought us tea. That was some years ago. My wife writes that the little one can walk now. I have written back that it is nearly finished."),
                new StoryPage(PageSource.Dungeon, "hollow_throne", 0, "Clear The Hollow Throne. A child wrote the last page.",
                    "Father says that I must write something every day. We have a house on the top of the mountain, and in the window there is a lamp, and I may light it myself. He always comes back before it burns down. When I am big I shall have a house with a hundred windows, and a lamp in every one. Veyra, seven years old.")),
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
