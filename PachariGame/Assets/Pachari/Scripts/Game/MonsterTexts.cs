using System;
using System.Collections.Generic;
using Pachari.Localization;

namespace Pachari.Game
{
    /// <summary>
    /// What people tell about a monster: one or two sentences for its page in the monster book. They live here and not in the
    /// combat data, so building that data again never loses them. Raid bosses have theirs in <see cref="RaidCatalog"/>.
    /// No text may give away a turn of the main story; what is only told after an act stands in <see cref="LaterTexts"/>.
    /// </summary>
    public static class MonsterTexts
    {
        /// <summary>The most characters the place in the monster book is made for.</summary>
        public const int Longest = 140;

        private static readonly Dictionary<string, string> texts = new(StringComparer.Ordinal)
        {
            // Goblin Forest and Blight Acres
            ["goblin_scout"] = "He just wants to know what's in the pot.",
            ["duskcap"] = "It grew overnight, beside a road nobody takes anymore. Don't sit on it.",
            ["mind_goblin"] = "It guesses what you're thinking. Mostly it guesses soup, and mostly it's right.",
            ["thorn_boar"] = "It walked through the briars once and decided to keep them.",
            ["hobgoblin_brute"] = "He carries the big pot when the camp moves. That's where he got those arms.",
            ["hobgoblin_chief"] = "Every chief is called Ghelbak. It saves work.",
            ["bristlecomb"] = "Everybody left in one night. Nobody told the chickens why.",
            ["gloam_ox"] = "It pulled a plow for twenty summers. It doesn't want to talk about it.",
            ["veil_crow"] = "It sat on every scarecrow in the fields and learned to look like one.",
            ["pale_goose"] = "It's not that goose. It just knows her.",

            // Bandit Trail
            ["bandit_scout"] = "He still wears the badge of the road guard, on the inside.",
            ["moss_beetle"] = "Carts used to stop for it. It still crosses the road as if they would.",
            ["trail_archer"] = "She was paid to watch the road. Nobody told her to stop, and nobody kept paying her, either.",
            ["iron_hound"] = "It used to guard a toll gate. The gate is gone, and it took the bars with it.",
            ["scarlet_duelist"] = "He taught the queen's guards to bow before a fight. He's still waiting for you to bow.",

            // Misty Marsh
            ["marsh_wolf"] = "It follows lost people at a distance. Sometimes it means well.",
            ["night_ram"] = "It came down from the hills one cold night, and it blames everybody.",
            ["ember_wisp"] = "Somebody put out a lamp here once. It comes up at night and asks why. It would like some company.",
            ["bloodwing"] = "It drinks a little, apologizes to nobody, and is home before dawn.",
            ["boglurker"] = "Half of it is mud. It has forgotten which half.",
            ["mire_toad"] = "It sits on a sunken wagon and thinks it's the driver.",

            // Ancient Caves and Sunken Mine
            ["echo_bat"] = "It repeats the last word you said. Think about what that should be.",
            ["cave_troll"] = "He moved in when the miners moved out. He kept one helmet for special occasions.",
            ["garnet_sting"] = "The stones on its back are real. So is the other end.",
            ["geode_warden"] = "He has counted everybody who went through. He's still two short.",
            ["crystal_golem"] = "The miners left a lamp burning in front of it. After a few years the stone got up to see who was there.",
            ["blind_maw"] = "It has never seen a light, so it doesn't miss any. It just hears you walking.",

            // Ember Crater
            ["cinder_ram"] = "It sharpens its horns on a door that is still too hot to open.",
            ["ash_drake"] = "It sleeps in the warm ash and wakes up in a bad mood, like anybody who sleeps too hot.",
            ["kilnback"] = "The smith built his ovens out of clay. One of them walked away.",
            ["ash_elemental"] = "What a fire leaves behind when nobody puts it out. It's been waiting for the bucket.",
            ["ash_harpy"] = "She nests over the forge because it never cools down. The eggs don't mind.",
            ["kiln_king"] = "He's a smith, not a king. He just wants to finish this one piece.",

            // Sunken Ruins
            ["bell_crab"] = "The bells of the drowned court still ring every evening. Somebody has to ring them.",
            ["reef_marauder"] = "He dives for the silver of the Sea Court and never comes up with a whole set.",
            ["veil_jelly"] = "It drifts through the great hall like a guest who came too late for the dance.",
            ["tide_serpent"] = "It lies curled up in the wine cellar. It doesn't drink, it just likes the bottles.",
            ["tide_guard"] = "He guards the door of a hall that doesn't have a roof anymore.",
            ["drowned_crown"] = "She ran the ferry and never left anybody standing on the shore. One evening the boat left without her.",

            // The Clockmaker's Cellar
            ["windup_mouse"] = "Tock made it to keep the cat busy. It outlived the cat.",
            ["tin_soldier"] = "One of a box of twelve. He still asks about the other eleven.",
            ["cuckoo_sentry"] = "It comes out every hour to say that nobody's here. You've ruined its record.",
            ["music_box_dancer"] = "She turns to the same tune every time. Hum along, and she misses a step.",
            ["clock_king"] = "He asked for one more hour with his daughter. He winds it up again every evening.",

            // Spiritwood
            ["dusk_bloom"] = "It opens for music. Nobody has played here in a long time.",
            ["thorn_treant"] = "It lets deer through. It closes the path to everybody else.",
            ["briar_ranger"] = "Look at the arrows. They're all stuck in the ground in front of you.",
            ["moon_stag"] = "It runs behind the white stag. It never learned anything else.",
            ["frost_owl"] = "It came down from the pass, where it's always winter. It finds these woods too warm.",
            ["white_stag"] = "Somebody tried it out on a stag first. He hasn't lain down since. He's very tired.",
            ["antler_saint"] = "Somebody taught him everything, and he does it half a breath sooner. He's waiting for her to come home.",

            // Obsidian Citadel
            ["obsidian_golem"] = "Built to turn people back, not to hurt them. It has forgotten the difference.",
            ["basalt_gargoyle"] = "It looks inward, at the castle, not out at the road. Nobody asks it why.",
            ["blackguard"] = "They swore to stand here until somebody relieves them. Listen for a moment: none of them is breathing.",
            ["dusk_wraith"] = "Somebody who stood guard so long that only the guarding is left.",
            ["brass_bull"] = "It was a present for the queen's gate. Nobody read the note that came with it.",

            // The Frostbound Crypt
            ["snow_shade"] = "It leaves no footprints and looks back to check.",
            ["frozen_squire"] = "He was told to wake the king when summer came. He's still standing beside the bed.",
            ["icebone_archer"] = "His fingers froze around the string. He would let go if he could.",
            ["glacier_golem"] = "It moves one step a year. This is the year.",
            ["winter_king"] = "He wouldn't send her his soldiers. He lay down across the road instead.",

            // Voidreach
            ["rift_eye"] = "It floats from one old campfire to the next, looking for a lamp.",
            ["void_stalker"] = "It hunts anything that carries a lamp. It isn't angry, just cold.",
            ["veil_magus"] = "He reads letters that were meant for somebody else, and then he answers them.",
            ["night_drake"] = "It follows travelers from dune to dune and waits for one of them to get tired.",
            ["void_weaver"] = "It mends the holes in the dark. You came in through one of them.",
            ["eclipse_queen"] = "He's as warm as a stove. He goes from one guest to the next and asks if everybody's comfortable.",

            // Temple of the Buried Sun
            ["sun_scarab"] = "It rolls a small gold ball toward the door every morning. In the evening it's back.",
            ["dune_viper"] = "It keeps the only warm step in the temple. You were about to sit on it.",
            ["linen_guardian"] = "Wrapped with great care, by people who wanted to be very sure.",
            ["jackal_lancer"] = "He was told that nobody opens this door. He has watched the sand every night since.",
            ["sun_queen"] = "She had herself buried in gold, and she counted the bolts herself. From the inside.",

            // Starfall Summit and The Hollow Throne
            ["dawn_griffin"] = "Their nests are behind the gate. They think it's only closed for today.",
            ["star_tyrant"] = "He was a lord, and he came to pay his respects. She said he need not get up on her account.",
            ["star_sentinel"] = "They built the house on the summit. Nobody ever told them they could go home.",
            ["stellar_colossus"] = "It carried the beams of the great gate up the mountain. It would like to put them back.",
            ["astral_hydra"] = "Nine heads and only one opinion. It used to be a council.",
            ["ancient_dragon"] = "It has seen four kingdoms come and go. It liked the second one.",
            ["hollow_sovereign"] = "She has set the table and moved the forks four times. She is looking forward to seeing you.",
        };

        public static IReadOnlyCollection<string> Ids => texts.Keys;

        /// <summary>The text for this enemy as it reads at this point of the story; "" when there is none.</summary>
        public static string Of(string enemyId, QuestJournal quests = null) =>
            enemyId == null || !texts.TryGetValue(enemyId, out string text) ? ""
            : LaterTexts.Or(enemyId, PachariLocalization.Get($"monster.{enemyId}.text", text), quests);
    }
}
