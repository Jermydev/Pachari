using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>One card of a help window: a heading, one or two sentences and the pictures beside them.</summary>
    public sealed class HelpCard
    {
        public string Title => Now.title;
        public string Text => dodge != null && Skills.EnemiesDodge.IsOn ? dodge : mauls != null && Skills.NewMauls.IsOn && Skills.NewMaces.IsOn ? mauls : maces != null && Skills.NewMaces.IsOn ? maces : Now.text;
        private readonly (string title, string text) told;
        private (string title, string text)? plain;
        private string maces, mauls, dodge;
        private (string title, string text) Now => StorySwitch.IsOn || plain == null ? told : plain.Value;
        /// <summary>What to draw, as "item:pine_logs", "skill:mining", "nav:bank" or "boss:mirejaw". The screen finds the pictures.</summary>
        public readonly string[] Pictures;
        public HelpCard(string title, string text, params string[] pictures) { told = (title, text); Pictures = pictures; }
        /// <summary>What it says once there are maces (see <see cref="Skills.NewMaces"/>).</summary>
        internal HelpCard WithMaces(string text) { maces = text; return this; }
        /// <summary>What it says once there are mauls as well (see <see cref="Skills.NewMauls"/>).</summary>
        internal HelpCard WithMauls(string text) { mauls = text; return this; }
        /// <summary>What it says once enemies dodge (see <see cref="Skills.EnemiesDodge"/>).</summary>
        internal HelpCard WithDodge(string text) { dodge = text; return this; }
        /// <summary>What it says while the story is switched off.</summary>
        internal HelpCard WithoutStory(string title, string text) { plain = (title, text); return this; }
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
        /// <summary>Only on a computer.</summary>
        public const string BesideWork = "desk";

        public static readonly IReadOnlyList<HelpPage> Pages = new[]
        {
            new HelpPage("next", "What to do next",
                new HelpCard("Follow the arrow", "The box \"What next\" under the skill list always has one good idea for you. Click it and you are there.", "nav:quests"),
                new HelpCard("Quests show the way", "The Quest Board leads you through the whole game and pays gold, XP and items. The next quest begins by itself.", "nav:quests", "nav:shop"),
                new HelpCard("Grow in turns", "Gather materials, craft better gear from them, then fight stronger enemies. They drop what the next gear needs.", "item:iron_ore", "item:iron_bar", "item:iron_sword"),
                new HelpCard("See how far you came", "Click the book with the percent at the top, then Progress. Every day you play has its own bar.", "skill:mining")),
            new HelpPage("gathering", "Gathering",
                new HelpCard("One click, then it runs", "Click a card to start: it goes on by itself, even with the game closed, for up to 48 hours. The card marked Best XP pays the most XP, and Stop after ends the work at an amount or a level.", "item:pine_logs", "item:copper_ore", "item:chamomile"),
                new HelpCard("Geodes and hollow logs", "Mining sometimes turns up a geode, woodcutting a hollow log. Open them from your bank: there is gold inside, and now and then a special piece of gear.", "item:crystal_geode", "item:mossy_hollow_log"),
                new HelpCard("Dress for the work", "Every skill has its own tool and clothes. Press Equipment to wear them: you work faster and get more out of it.", "item:deep_shaft_pick", "item:harbor_hand_coat", "item:meadow_keeper_bonnet"),
                new HelpCard("Mastery", "Some levels give a bonus, a title or a dye that you keep, and at some you choose one of two bonuses. Press Mastery to see them all.", "skill:mining")),
            new HelpPage("crafting", "Crafting",
                new HelpCard("Pick a recipe", "Click a recipe to see what it needs, then press Make: it goes on until the materials run out. The Hide button at the top of a list folds the old recipes away.", "item:copper_ore", "item:copper_bar", "item:copper_sword"),
                new HelpCard("Something is missing?", "The Make button then takes you to where it is found. Click a material to see every place it comes from.", "item:iron_ore", "nav:bank"),
                new HelpCard("Use what you make", "Wear gear, eat meals for a bonus and drink potions in fights. Sell the rest for gold.", "item:minor_health_potion", "nav:shop"),
                new HelpCard("Only as many as you want", "Press Stop after, pick an amount or a level, then press Make. The work ends there by itself, even while you are away.", "item:copper_bar")),
            new HelpPage("alchemy", "Alchemy",
                new HelpCard("Two ways to brew", "A cauldron takes everything at once and then brews alone, even with the game closed. Brew by hand as well, and all your cauldrons are twice as fast.", "skill:alchemy", "item:minor_health_potion"),
                new HelpCard("Bottles and water", "Every potion needs a bottle and a Bucket of Water from Herbalism. Dig sand with Mining, then make it into glass and bottles with Smithing.", "item:sand_bucket", "item:small_empty_vial", "item:water_bucket"),
                new HelpCard("Brews that help", "Some brews make you faster at work or stronger in fights for an hour or more. Drink one for work and one for fights from your bank; in raids, the tower and dungeons with friends they wait.", "item:miners_brew", "item:brew_of_strength"),
                new HelpCard("More and bigger", "The Shop sells more cauldrons, bigger ones and a better fire. Each step opens the next.", "nav:shop")),
            new HelpPage("farming", "Farming",
                new HelpCard("It grows by itself", "Plant seeds on a free plot. The crop grows while you do anything else, even with the game closed.", "skill:farming"),
                new HelpCard("Harvest and plant again", "A ripe crop waits for you and never goes bad. Harvest it, then plant the empty plot again with new seeds.", "nav:bank"),
                new HelpCard("Seeds", "A plot takes 5 seeds, and missing ones are bought from the Shop when you plant. Higher farming levels open more plots and better crops.", "nav:shop"),
                new HelpCard("Mastery", "Some levels give a bonus, a title or a dye that you keep, and at some you choose one of two bonuses. Press Mastery to see them all.", "skill:farming")),
            new HelpPage("combat", "How fighting works",
                new HelpCard("Use its weakness", "Every enemy is weak to a kind of hit and to a kind of magic, and the right one does 20 or 30% more damage. The wrong one costs you nothing.", "skill:melee", "skill:ranged", "skill:magic")
                    .WithDodge("Every enemy can dodge, but the right type of damage hits 15% more often and does 10% more. The wrong type hits 15% less often and does 10% less."),
                new HelpCard("Staying alive", "Metal and a shield block whole hits, leather dodges them. Robes have a magic barrier that takes the first damage.", "slot:Shield", "slot:Chest"),
                new HelpCard("Potions", "Put a health potion in the potion slot. Whenever your health gets low, you drink one, as long as you have some.", "item:minor_health_potion"),
                new HelpCard("Why did I lose?", "Your potions ran out, your armor is too weak, or the enemy is far above your Defense. A fall costs some XP and, from level 15 on, sometimes a piece of gear, but never a legendary one.", "skill:defence"),
                new HelpCard("Running away", "Press Run Away and you keep the health you have left, but the enemy is back at full health next time. After a fall you stand up with a quarter of your health.", "item:minor_health_potion")),
            new HelpPage("damage", "Kinds of damage",
                new HelpCard("Knight", "Your weapon decides: swords and greatswords slash, spears pierce. \"Take my best\" on the card of an enemy finds the right one in your bank.", "item:steel_sword", "item:steel_greatsword", "item:maple_spear")
                    .WithMaces("Your weapon decides: swords and greatswords slash, spears pierce, maces are blunt. \"Take my best\" on the card of an enemy finds the right one in your bank.")
                    .WithMauls("Your weapon decides: swords and greatswords slash, spears pierce, maces and mauls are blunt. \"Take my best\" on the card of an enemy finds the right one in your bank."),
                new HelpCard("Ranger and Mage", "A Ranger picks the points for all arrows, a Mage the element for all spells. It costs nothing, but do it before the fight.", "item:oak_bow", "item:oak_staff"),
                new HelpCard("Arrows and bolts", "A bow needs arrows and a crossbow needs bolts, and better ones add damage. When you run out, you shoot makeshift ones for half the damage.", "item:wood_arrow", "item:pine_bolts"),
                new HelpCard("Which hit?", "Slash skin, cloth and plants, and pierce hide, feathers and scales. Blunt hits break shells, stone and metal.", "item:marsh_wolf_pelt", "item:obsidian"),
                new HelpCard("Which magic?", "Fire for fur, plants and ice, water for flames, ice for scales and insects, earth for crystal and bones, lightning for metal and sea creatures, wind for feathers and cloth.", "skill:magic")),
            new HelpPage("specials", "Special attacks and heavy blows",
                new HelpCard("Two that go off by themselves", "Each class has six special attacks, and you bring two. They charge while you fight and go off on their own, even while the game is closed.", "special:heavy_blow", "special:aimed_shot", "special:firebrand")
                    .WithDodge("Each class has six special attacks, and you bring two. They charge while you fight, go off on their own and never miss, even while the game is closed."),
                new HelpCard("Choose your two", "Click the two pictures under your gear, or in a fight, to change them. New ones open at levels 5, 20, 35, 50, 70 and 90.", "special:flurry", "special:shield_wall"),
                new HelpCard("Heavy blows", "A bar fills up before one lands. Press Stance: Attack trains your weapon, Guard withstands a part of it and trains Defense, and from Defense 20 on you can guard heavy blows only.", "boss:mirejaw", "slot:Shield"),
                new HelpCard("Every dungeon boss has a rule", "The dungeon's page says what it is and what helps. Get that ready before you go in, or the fight takes longer and costs more potions.", "slot:Helmet", "skill:defence", "item:medium_health_potion")),
            new HelpPage("hunting", "Golden enemies and contracts",
                new HelpCard("Golden enemies", "Now and then an enemy is golden, at every place but never in a dungeon. It is no stronger, but it carries 10 times the gold and often something rare.", "skill:melee"),
                new HelpCard("Contracts", "The notice board in the town has one job at a time for you, from Garrick Thorn: beat this many of one monster. It counts while the game is closed too, and pays by itself.", "item:hunters_compass"),
                new HelpCard("Contract marks", "Every contract also pays marks. They buy things gold can't: more golden enemies, a second pair of special attacks, charms and looks.", "item:trophy_necklace")),
            new HelpPage("journal", "Your journal",
                new HelpCard("Find anything", "Type a name in the box at the top to find items, recipes, monsters, quests, pages and settings. Three question marks stand for what you have not found yet.", "journal:journal"),
                new HelpCard("Treasure maps", "Four map pieces make a map, and they turn up while you gather or fight. Read the riddle and pick a place: right on the first try pays a quarter more gold, and a wrong one is free.", "journal:map_piece", "journal:treasure"),
                new HelpCard("Stories and people", "Old pages turn up at work, in dungeons and in the town, and five of one story give you a title. People tells of everyone you met, and a dot on the Journal button means there is more.", "journal:story_page")
                    .WithoutStory("Old pages", "Old pages turn up at work, in dungeons and in the town, and five that belong together give you a title. The journal says where to look for each."),
                new HelpCard("Secret recipes", "Twelve recipes are hidden: on story pages, in treasure chests and behind levels. The journal has a hint for each, and a found one is in its skill, under Secret.", "journal:secret_recipe")),
            new HelpPage("sets", "Sets",
                new HelpCard("Finish a set", "All logs, a tier of armor, the pages of a story: each is a set. When you have found every piece, claim your reward in the journal under Sets.", "journal:journal", "item:pine_logs"),
                new HelpCard("What is missing?", "Three question marks are a piece you have not found yet. Point at it to read where to look for it.", "item:copper_ore")),
            new HelpPage("trophies", "Trophies",
                new HelpCard("Where they come from", "Beat a dungeon boss or a raid boss, finish a big set, reach level 99 or do a great deed. Each gives you a trophy for good.", "boss:mirejaw", "skill:mining"),
                new HelpCard("Show them at your camp", "Pick one of the three places, then click a trophy to put it there. Take down makes the place empty again.", "nav:camp"),
                new HelpCard("For your friends, too", "Friends who sit at your fire see what you put up. At a friend's camp you see theirs.", "friend:together")),
            new HelpPage("companions", "Companions",
                new HelpCard("They join you", "Now and then one joins you while you train. From then on it helps you in its own skill, all by itself.", "pet:mining", "pet:fishing"),
                new HelpCard("They grow", "Each one grows while you train its skill, even while the game is closed. After 50 hours it is full grown and helps twice as much.", "pet:hunting", "pet:hunting_2", "pet:hunting_3"),
                new HelpCard("One sits at your camp", "On the Quest Board, under Companions, you pick who sits beside you at the fire. That is only for show: all of them go on helping you.", "nav:camp", "pet:farming")),
            new HelpPage("gear", "Gear and bonuses",
                new HelpCard("Every skill has its own", "Fighting gear and skill gear are worn apart, so you never have to change clothes. Click a slot to see what fits from your bank.", "slot:Helmet", "slot:Chest", "slot:Boots"),
                new HelpCard("Rarities", "Green is uncommon, blue is rare and gold is legendary. These pieces do special things, and most of them need no level.", "item:acorn_hood"),
                new HelpCard("Sets", "You can craft a set for every skill: 3 pieces give a bonus and all 6 a bigger one. Legendary sets give a bonus at 3 pieces and a big one at 5.", "slot:Helmet", "slot:Legs", "slot:Boots"),
                new HelpCard("Where to find it", "Geodes, hollow logs, deep fishing spots, chests, raids and the tower, and most skills while you work. Right click a piece to see its places.", "item:crystal_geode", "item:mossy_hollow_log")),
            new HelpPage("fightgear", "Your fighting gear",
                new HelpCard("One hand or two", "Staves, bows, crossbows, greatswords and spears need both hands, and a wand leaves one for a spell book. Sword and shield is safest: greatswords and spears hit harder, but you block less.", "item:steel_greatsword", "item:oak_staff", "item:apprentice_spell_book")
                    .WithMaces("Staves, bows, crossbows, greatswords and spears need both hands, and a wand leaves one for a spell book. A sword or a mace with a shield is safest.")
                    .WithMauls("Staves, bows, crossbows, greatswords, mauls and spears need both hands, and a wand leaves one for a spell book. A sword or a mace with a shield is safest."),
                new HelpCard("Armor for your class", "Metal needs your Knight level, leather Ranger and cloth Mage. Enemies 20 levels above your armor hit much harder, and from 30 levels on one blow can take all your health.", "slot:Chest", "slot:Legs"),
                new HelpCard("Rings, necklaces and cloaks", "Special ones come from chests, raids and the tower. They fit all three classes.", "slot:Ring"),
                new HelpCard("What stays", "Your health stays as it is after a fight, and comes back in about an hour while you do not fight. Your weapon stays for the whole fight, and you can wear the same ring only once.", "item:minor_health_potion", "slot:Ring"),
                new HelpCard("All bonuses", "Press More under your gear, then All bonuses, to see everything that helps you in a fight and where it comes from.", "skill:melee")),
            new HelpPage("dungeons", "Choosing a fight",
                new HelpCard("Places", "Pick a place, then an enemy, and fight it for as long as you like. A closed place needs its level, and often wins over one enemy or a dungeon cleared: point at it to read which.", "skill:melee"),
                new HelpCard("Dungeon maps", "Some dungeons need a map too. The enemy the card names drops it, for sure after 1,000 wins, and the story gives it when a quest sends you to that boss.", "journal:map_piece"),
                new HelpCard("Dungeons", "A row of fights with a boss and a chest at the end. Open the chest from your bank, and bring potions and good armor.", "item:minor_health_potion", "nav:bank"),
                new HelpCard("Stop by itself, or again", "Press Stop after in the bar at the bottom to end a fight after that many enemies, or at a level. In a dungeon the same button is Run again: 3 or 10 times, or until your potions run low.", "skill:defence", "item:minor_health_potion")),
            new HelpPage("raids", "Weekend raids",
                new HelpCard("Saturday and Sunday", "One huge boss for 2 to 4 players in the same camp. Nobody can beat it alone.", "boss:mirejaw", "boss:tidemother"),
                new HelpCard("Supplies first", "The camp has to gather supplies before a raid can start. Everybody can give some from their own bank.", "nav:bank", "nav:camp"),
                new HelpCard("Choose before you start", "Class, weapon, points and element stay the same until the raid is over. The boss is weak to something else in each part, so it helps when everybody brings a different type.", "skill:melee", "skill:ranged", "skill:magic"),
                new HelpCard("Shards", "You win shards, and with luck a special piece. With enough shards you can make the piece you want.", "boss:nightmaw")),
            new HelpPage("party", "Playing as a party",
                new HelpCard("Dungeons together", "Go into a dungeon with 2 to 4 players from your camp, on any day. Everybody gets the full reward.", "nav:party"),
                new HelpCard("Ready", "The host picks the dungeon, everybody presses Ready, then the host starts.", "nav:camp"),
                new HelpCard("Pick a role", "A Protector, a Hunter and a Warder each give the whole group a small bonus. You can win without them.", "item:nightmaw_blade", "item:nightmaw_bow", "item:nightmaw_staff"),
                new HelpCard("If you fall", "You lose nothing, and the others fight on. Your other work waits meanwhile, and a fight of your own begins again afterward.", "skill:defence")),
            new HelpPage("tower", "The Endless Tower",
                new HelpCard("No end", "Every floor is a little harder than the one before. You climb until you fall or leave, and falling costs nothing.", "skill:melee"),
                new HelpCard("Rewards", "Every floor pays gold and XP. Every 5th floor has an extra reward the first time, and a boss waits on every 10th.", "nav:shop"),
                new HelpCard("Look ahead", "You always see the next floor and what it is weak to. Change your class, weapon, points or element in the short rest before it.", "skill:ranged", "skill:magic")),
            new HelpPage("bank", "Your bank",
                new HelpCard("Everything lands here", "Click an item to see what it does, where it comes from and what it is used for.", "nav:bank", "item:pine_logs"),
                new HelpCard("Selling", "Sell what you do not need by hand, with \"Sell automatically\", or all old gear at once with \"Sell spare work gear\". Press Sold lately to get something back for the same gold.", "item:stone"),
                new HelpCard("Keep it tidy and safe", "Press New tab to make a tab of your own, then drag items there or right click them. Lock an item and it can never be sold or traded by mistake.", "item:iron_sword"),
                new HelpCard("More room", "Every kind of item takes one slot. At level 20, 40, 60 and 80 most gathering and crafting skills sell 20 more slots in the Shop.", "nav:shop")),
            new HelpPage("shop", "The shop",
                new HelpCard("Upgrades stay", "An upgrade makes a skill better forever. The first ones cost 5,000 to 10,000 gold, the last ones many millions.", "nav:shop"),
                new HelpCard("Supplies", "Potions, seeds and starter gear are always here. The Gloam Peddler comes about once an hour, waits if your game is closed, and now and then brings a rare piece.", "item:minor_health_potion"),
                new HelpCard("Looks", "Outfits and dyes change how you look at the campfire. They do nothing else.", "look:golden_crown", "look:travel_cape")),
            new HelpPage("camp", "Your camp",
                new HelpCard("Play with friends", "Open the box Play with friends at your camp, press Host camp, then Invite friends. Up to 4 players sit at one fire.", "nav:camp"),
                new HelpCard("Better together", "While you work you also learn a little of what your friends train. Do the same skill at the same time and each friend gives you 5% more XP.", "skill:woodcutting", "skill:mining"),
                new HelpCard("Today's tasks", "Three small tasks a day, and each gives an XP bonus for a while. They count alone too: with friends they are bigger, and so is the reward.", "nav:quests"),
                new HelpCard("Trade and raid", "Press Trade beside a friend's name. The Party button opens dungeons and raids: alone you can look, with 2 players or more you can go.", "nav:party")),
            new HelpPage("requests", "Camp requests",
                new HelpCard("Ask for what you need", "Pick a material and how many you need. You can ask for 3 things at once, and a recipe has a button for what it is missing.", "friend:request_board"),
                new HelpCard("Give with one click", "What your friends need stands below. Give a part or all of it, straight from your bank.", "friend:gift"),
                new HelpCard("Fees", "Materials are free to give. For rare and valuable things the one who gets them pays the same fee as in a trade.", "nav:shop"),
                new HelpCard("Nothing gets lost", "If a friend leaves before your gift arrives, they get it the next time you play together.", "nav:bank")),
            new HelpPage("friends", "Looking at a friend",
                new HelpCard("Click a friend", "Click a player at the fire, a name under Trade and chat or a seat of the party. You see their levels, gear, companions and achievements.", "nav:camp", "nav:party"),
                new HelpCard("The skill on show", "Everybody shows one skill and the gear for it: pick yours on your own page. Point at a piece to see what it does.", "item:iron_sword", "slot:Chest"),
                new HelpCard("Friends who are away", "You see them as they were the last time you sat at the fire together.", "nav:quests"),
                new HelpCard("Big moments", "A golden message tells you when a friend reaches level 50 or 99, finds something legendary or a companion, or wins a big fight. You can turn it off in the settings.", "friend:big_moment")),
            new HelpPage(BesideWork, "While you do something else",
                new HelpCard("Windows messages", "When another window is in front, a small message tells you when your work stopped or something big was found. The switches are in the settings.", "nav:quests"),
                new HelpCard("Your level on the taskbar", "The game's icon shows the level of the skill that runs, and the ring around it fills with XP until the next level. The settings have a switch for it.", "nav:camp"),
                new HelpCard("Easy on your computer", "Behind other windows the game draws less, and minimized it draws nothing. Your work, the clock and the music go on as always, and the settings can mute the game there.", "skill:mining")),
            new HelpPage("town", "The town",
                new HelpCard("Visit the people", "A small scroll at a building: somebody there has a quest for you. A golden check mark: you can hand something in there, or on the Quest Board as before.", "nav:town", "nav:quests")
                    .WithoutStory("The buildings", "Click a building to see what it does for you and what its next level needs. Your quests are all on the Quest Board."),
                new HelpCard("Build it up", "Click a building to give gold and materials: every level has a bonus that stays and makes the whole town brighter. In a friend's camp you see the host's town, and you can give goods to it.", "nav:town"),
                new HelpCard("The Town Hall leads", "No building can be higher than the Town Hall, and the hall grows with the story. A ruin with red question marks waits for something: point at it to see for what, and visit its people anyway.", "nav:town")
                    .WithoutStory("The Town Hall leads", "No building can be higher than the Town Hall. A ruin with red question marks waits for something: point at it to see for what."),
                new HelpCard("Library and notice board", "The Library tells you what every item you know does and where it comes from. The notice board beside it has the jobs of Garrick Thorn, the monster hunter.", "item:pine_logs", "item:hunters_compass")),
            new HelpPage("trade", "Trading",
                new HelpCard("How it goes", "Ask a friend from your camp, and they see it on any page. When both of you press Accept, you swap.", "nav:camp"),
                new HelpCard("The fee", "Whoever gets an item pays a fee to the game. For special gear it is 100,000 gold for uncommon, 1.5 million for rare and 15 million for legendary.", "nav:shop"),
                new HelpCard("Strong potions", "If you can't brew a strong health potion yet, you pay the friend who gives it to you: at least 70% of the shop price. If you can brew it, it can be a gift.", "item:grand_health_potion"),
                new HelpCard("Not for trade", "Items you locked in the bank cannot be traded.", "nav:bank")),
            new HelpPage("quests", "Quests",
                new HelpCard("One at a time", "The main story has one quest for you at a time. Claim its reward, and the next one begins by itself.", "nav:quests"),
                new HelpCard("Later quests stay hidden", "You only see your current quest and the ones you have done. What you handed over stays given.", "nav:quests"),
                new HelpCard("Handing things over", "Hand over gives what your bank has of the goods a quest wants. What you wear or have locked stays, and the potions and arrows in your slots only go if you say yes.", "nav:bank"),
                new HelpCard("Bounties and levels", "Bounties are small jobs, new every day, on their own tab. A quest that needs a skill level has a button that takes you to that skill.", "skill:mining")),
            new HelpPage("sights", "Pictures and parties",
                new HelpCard("Moving pictures", "Leaves fall, water ripples and sparks fly on the pages of your skills. Screen effects in the settings switches that off.", "skill:fishing", "skill:smithing"),
                new HelpCard("The party for level 99", "Reach level 99 in a skill and there are fireworks and a card with your name. You can save the card as a picture, and see it again under You, Skills.", "skill:herbalism")),
        };

        public static HelpPage Find(string id) => Pages.FirstOrDefault(p => p.Id == id);
    }

    /// <summary>Which help was read already. Kept on the computer, not in a profile. The switch that stops tutorials is GameSettings.Tutorials.</summary>
    public static class HelpSeen
    {
        private const string SeenKey = "pachari.help.seen";
        private static HashSet<string> seen;

        private static HashSet<string> Seen => seen ??= new HashSet<string>(PlayerPrefs.GetString(SeenKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));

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
