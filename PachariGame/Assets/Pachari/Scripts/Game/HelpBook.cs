using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>One card of a help window: a heading, one or two sentences and the pictures beside them.</summary>
    public sealed class HelpCard
    {
        public readonly string Title, Text;
        /// <summary>What to draw, as "item:pine_logs", "skill:mining", "nav:bank" or "boss:mirejaw". The screen finds the pictures.</summary>
        public readonly string[] Pictures;
        public HelpCard(string title, string text, params string[] pictures) { Title = title; Text = text; Pictures = pictures; }
    }

    /// <summary>The help of one page: what the window is called and its two to four cards.</summary>
    public sealed class HelpPage
    {
        public readonly string Id, Name;
        public readonly IReadOnlyList<HelpCard> Cards;
        public HelpPage(string id, string name, params HelpCard[] cards) { Id = id; Name = name; Cards = cards; }
    }

    /// <summary>
    /// The short help behind the question marks. Everything that is explained is here, in plain words, so it can be read and
    /// corrected in one place. Which page shows what is decided by the screen (MainScreenController.Help).
    /// </summary>
    public static class HelpBook
    {
        public static readonly IReadOnlyList<HelpPage> Pages = new[]
        {
            new HelpPage("next", "What to do next",
                new HelpCard("Follow the arrow", "The box \"What next\" under the skill list always has one good idea for you. Click it and you are there.", "nav:quests"),
                new HelpCard("Quests show the way", "The Quest Board leads you through the whole game and pays gold, XP and items. Take every quest you can.", "nav:quests", "nav:shop"),
                new HelpCard("Grow in turns", "Gather materials, craft better gear from them, then fight stronger enemies. They drop what the next gear needs.", "item:iron_ore", "item:iron_bar", "item:iron_sword")),
            new HelpPage("gathering", "Gathering",
                new HelpCard("One click, then it runs", "Click a card to start. The work goes on by itself while you look at other pages, and for up to 48 hours with the game closed.", "item:pine_logs", "item:copper_ore", "item:chamomile"),
                new HelpCard("Geodes and hollow logs", "Mining sometimes turns up a geode, woodcutting a hollow log. Open them from your bank: there is gold inside, and now and then a special piece of gear.", "item:crystal_geode", "item:mossy_hollow_log"),
                new HelpCard("Dress for the work", "Every skill has its own tool and clothes. Press Equipment to wear them: you work faster and get more out of it.", "item:deep_shaft_pick", "item:harbor_hand_coat", "item:meadow_keeper_bonnet"),
                new HelpCard("Mastery and Bonuses", "Mastery shows what you get at certain levels. Bonuses adds up everything that helps you in this skill.", "skill:mining")),
            new HelpPage("crafting", "Crafting",
                new HelpCard("Pick a recipe", "Click a recipe to see what it needs, then press Make. It goes on until the materials run out.", "item:copper_ore", "item:copper_bar", "item:copper_sword"),
                new HelpCard("Something is missing?", "The Make button then takes you to where it is found. Click a material to see every place it comes from.", "item:iron_ore", "nav:bank"),
                new HelpCard("Use what you make", "Wear gear, eat meals for a bonus and drink potions in fights. Sell the rest for gold.", "item:minor_health_potion", "nav:shop")),
            new HelpPage("farming", "Farming",
                new HelpCard("It grows by itself", "Plant seeds on a free plot. Crops grow while you do anything else, also with the game closed.", "skill:farming"),
                new HelpCard("Again and again", "A plot plants the same crop again after each harvest, as long as you have seeds. You can switch that off on the plot.", "nav:bank"),
                new HelpCard("Seeds", "The Shop sells seeds. Higher farming levels open more plots and better crops.", "nav:shop")),
            new HelpPage("combat", "How fighting works",
                new HelpCard("Use its weakness", "Every enemy is weak to one style and strong against another. Look at \"Your enemy\" and hit it with what it is weak to.", "skill:melee", "skill:ranged", "skill:magic"),
                new HelpCard("Staying alive", "Metal and a shield block whole hits, leather dodges them. Robes have a magic barrier that takes the first damage.", "slot:Shield", "slot:Chest"),
                new HelpCard("Potions", "Put a health potion in the potion slot. It is drunk for you when your health gets low, as long as you have some.", "item:minor_health_potion"),
                new HelpCard("Why did I lose?", "Your potions ran out, your armor is too weak, or the enemy is far above your Defence. A fall costs some XP and, from level 15 on, sometimes a piece of gear, but never a legendary one.", "skill:defence")),
            new HelpPage("specials", "Special attacks and boss moves",
                new HelpCard("Two that go off by themselves", "Each fighting style has six special attacks, and you bring two. They charge while you fight and go off on their own, also while the game is closed.", "special:heavy_blow", "special:aimed_shot", "special:firebrand"),
                new HelpCard("Choose your two", "Click the two pictures in a fight to change them. New ones open at levels 5, 20, 35, 50, 70 and 90.", "special:flurry", "special:shield_wall"),
                new HelpCard("Bosses have moves", "A bar fills up before a boss uses one. Your class answers by itself: a shield blocks better, leather dodges better, and part of a mage's barrier comes back.", "boss:mirejaw", "slot:Shield")),
            new HelpPage("hunting", "Golden enemies and contracts",
                new HelpCard("Golden enemies", "Now and then an enemy in a combat area is golden. It is no stronger, but it carries 10 times the gold and often something rare.", "skill:melee"),
                new HelpCard("Contracts", "Garrick Thorn in the town gives one job at a time: beat this many of one monster. It counts while the game is closed too, and pays by itself.", "item:hunters_compass"),
                new HelpCard("Contract marks", "Every contract also pays marks. They buy things gold can't: more golden enemies, a second pair of special attacks, charms and looks.", "item:trophy_necklace")),
            new HelpPage("gear", "Gear and bonuses",
                new HelpCard("Every skill has its own", "Fighting gear and skill gear are worn apart, so you never have to change clothes. Click a slot to see what fits from your bank.", "slot:Helmet", "slot:Chest", "slot:Boots"),
                new HelpCard("Rarities", "Green is uncommon, blue is rare and gold is legendary. These pieces do special things, and most of them need no level.", "item:acorn_hood"),
                new HelpCard("Sets", "You can craft a set for every skill, 3 pieces give its bonus. Legendary sets give a bonus at 3 pieces and a big one at 5.", "slot:Helmet", "slot:Legs", "slot:Boots"),
                new HelpCard("Where to find it", "Geodes, hollow logs, deep fishing spots, chests, raids and the tower, and most skills while you work. Right click a piece to see its places.", "item:crystal_geode", "item:mossy_hollow_log")),
            new HelpPage("fightgear", "Your fighting gear",
                new HelpCard("One hand or two", "Staffs, bows and crossbows need both hands. A sword leaves one free for a shield, a wand leaves one for a spell book.", "item:oak_staff", "item:oak_wand", "item:apprentice_spell_book"),
                new HelpCard("Armor for your style", "Metal is for knights, leather for rangers and robes for mages. Each helps its own style most.", "slot:Chest", "slot:Legs"),
                new HelpCard("Rings, necklaces and cloaks", "Special ones come from chests, raids and the tower. They fit all three fighting styles.", "slot:Ring"),
                new HelpCard("All bonuses", "Press All bonuses to see everything that helps you in a fight, and where it comes from.", "skill:melee")),
            new HelpPage("dungeons", "Choosing a fight",
                new HelpCard("Combat areas", "Fight one kind of enemy for as long as you like. Higher areas open with your level, some of them only after you beat a boss.", "skill:melee"),
                new HelpCard("Dungeons", "A row of fights with a boss and a chest at the end. Bring potions and good armor.", "item:minor_health_potion"),
                new HelpCard("What is in it", "Open the chest from your bank. Chests and bosses are where the rarest gear comes from.", "nav:bank")),
            new HelpPage("raids", "Weekend raids",
                new HelpCard("Saturday and Sunday", "One huge boss for 2 to 4 players in the same camp. Nobody can beat it alone.", "boss:mirejaw", "boss:tidemother"),
                new HelpCard("Supplies first", "The camp has to gather supplies before a raid can start. Everybody can give some from their own bank.", "nav:bank", "nav:camp"),
                new HelpCard("Change your style", "The boss changes its weakness during the fight. Change with it, the green style is the best one.", "skill:melee", "skill:ranged", "skill:magic"),
                new HelpCard("Shards", "You win shards, and with luck a special piece. With enough shards you can make the piece you want.", "boss:nightmaw")),
            new HelpPage("party", "Playing as a party",
                new HelpCard("Dungeons together", "Go into a dungeon with 2 to 4 players from your camp, on any day. Everybody gets the full reward.", "nav:party"),
                new HelpCard("Ready", "The host picks the dungeon, everybody presses Ready, then the host starts.", "nav:camp"),
                new HelpCard("If you fall", "You lose nothing, and the others fight on. Your other work waits until the fight is over.", "skill:defence")),
            new HelpPage("tower", "The Endless Tower",
                new HelpCard("No end", "Every floor is a little harder than the one before. You climb until you fall or leave, and falling costs nothing.", "skill:melee"),
                new HelpCard("Rewards", "Every floor pays gold and XP. Every 5th floor has an extra reward the first time, and a boss waits on every 10th.", "nav:shop"),
                new HelpCard("Look ahead", "You always see the next floor and what it is weak to. Change your style in the short rest before it.", "skill:ranged", "skill:magic")),
            new HelpPage("bank", "Your bank",
                new HelpCard("Everything lands here", "Click an item to see what it does, where it comes from and what it is used for.", "nav:bank", "item:pine_logs"),
                new HelpCard("Selling", "Sell what you do not need. \"Sell automatically\" does it every time the item comes in.", "item:stone"),
                new HelpCard("Keep it safe", "Lock an item and it can never be sold or traded by mistake.", "item:iron_sword"),
                new HelpCard("More room", "Every kind of item takes one slot. At level 20, 40, 60 and 80 most gathering and crafting skills sell 20 more slots in the Shop.", "nav:shop")),
            new HelpPage("shop", "The shop",
                new HelpCard("Upgrades stay", "An upgrade makes a skill better forever. The first ones are cheap, the last ones cost millions.", "nav:shop"),
                new HelpCard("Supplies", "Potions, seeds and starter gear are always here. The traveling merchant comes now and then, and seldom brings a rare piece.", "item:minor_health_potion"),
                new HelpCard("Looks", "Outfits and dyes change how you look at the camp fire. They do nothing else.", "look:golden_crown", "look:travel_cape")),
            new HelpPage("camp", "Your camp",
                new HelpCard("Play with friends", "Press Host camp, then Invite friends. Up to 4 players sit at one fire.", "nav:camp"),
                new HelpCard("Better together", "While you work you also learn a little of what your friends train. If you train the same skill, both of you are faster.", "skill:woodcutting", "skill:mining"),
                new HelpCard("Today's tasks", "Three tasks a day for the whole camp: finish one together and everybody gets a bonus. Farming and fighting do not count.", "nav:quests"),
                new HelpCard("Trade and raid", "Click a friend to trade. With 2 players or more, the Party button opens dungeons and raids.", "nav:party")),
            new HelpPage("town", "The town",
                new HelpCard("Build it up", "Click a building, then give gold and materials. Every level has a bonus that stays.", "nav:town"),
                new HelpCard("The Library", "Read about every item you know: what it does and where it comes from.", "item:pine_logs"),
                new HelpCard("Garrick Thorn", "The monster hunter gives you jobs: beat this many of one monster for gold, XP and marks.", "item:hunters_compass")),
            new HelpPage("trade", "Trading",
                new HelpCard("How it goes", "Put items or gold on your side. When both of you press Accept, you swap.", "nav:camp"),
                new HelpCard("The fee", "Who gets an item pays a fee to the game. For special gear it is 100,000 gold for uncommon, 1.5 million for rare and 15 million for legendary.", "nav:shop"),
                new HelpCard("Not for trade", "Items you locked in the bank cannot be traded.", "nav:bank")),
            new HelpPage("quests", "Quests",
                new HelpCard("Take and finish", "Accept a quest, do what it asks, then come back for the reward. The next one opens after it.", "nav:quests"),
                new HelpCard("Bounties", "Small jobs that are new every day. They are on their own tab.", "nav:shop"),
                new HelpCard("Waiting for a level", "Some quests need a skill level first. The card has a button that takes you to that skill.", "skill:mining")),
        };

        public static HelpPage Find(string id) => Pages.FirstOrDefault(p => p.Id == id);
    }

    /// <summary>Which help was read already, and the switch that stops it from opening by itself. Kept on the computer, not in a profile.</summary>
    public static class HelpSeen
    {
        private const string SeenKey = "pachari.help.seen", OpensKey = "pachari.settings.help-opens";
        private static HashSet<string> seen;

        private static HashSet<string> Seen => seen ??= new HashSet<string>(PlayerPrefs.GetString(SeenKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Help opens by itself the first time a page is seen.</summary>
        public static bool OpensByItself
        {
            get => PlayerPrefs.GetInt(OpensKey, 1) == 1;
            set => PlayerPrefs.SetInt(OpensKey, value ? 1 : 0);
        }

        public static bool Has(string page) => Seen.Contains(page);

        public static void Add(string page)
        {
            if (string.IsNullOrEmpty(page) || !Seen.Add(page)) return;
            PlayerPrefs.SetString(SeenKey, string.Join(",", Seen.OrderBy(p => p, StringComparer.Ordinal)));
        }

        /// <summary>"Show beginner tips again" starts the help over as well.</summary>
        public static void Forget()
        {
            seen = null;
            PlayerPrefs.DeleteKey(SeenKey);
        }
    }
}
