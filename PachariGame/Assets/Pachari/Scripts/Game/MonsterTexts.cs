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
            ["goblin_scout"] = "He only wants to know what is in the pot.",
            ["duskcap"] = "It grew in one night, under a tree that remembers better light. Do not sit on it.",
            ["mind_goblin"] = "It guesses what you think. Mostly it guesses soup, and mostly it is right.",
            ["thorn_boar"] = "It walked through the briars once and decided to keep them.",
            ["hobgoblin_brute"] = "He carries the big pot when the camp moves. That is where the arms come from.",
            ["hobgoblin_chief"] = "Every chief is called Ghelbak. It saves work.",
            ["bristlecomb"] = "The summer fields never had a rest. Neither had the chickens.",
            ["gloam_ox"] = "It pulled a plow for sixty summers. It does not want to talk about it.",
            ["veil_crow"] = "It sat on every scarecrow in the fields and learned to look like one.",
            ["pale_goose"] = "It is not that goose. It only knows her.",

            // Bandit Trail
            ["bandit_scout"] = "He still wears the badge of the king's road, on the inside.",
            ["moss_beetle"] = "Carts used to stop for it. It still crosses the road as if they would.",
            ["trail_archer"] = "She was paid to watch the road. Nobody told her to stop, and nobody paid her either.",
            ["iron_hound"] = "It guarded a toll gate. The gate is gone, and it took the bars along.",
            ["scarlet_duelist"] = "He taught the king's guards to bow before a fight. He still waits for you to bow.",

            // Misty Marsh
            ["marsh_wolf"] = "It follows lost people at a distance. Sometimes that is meant kindly.",
            ["night_ram"] = "It came down from the hills when the sky went dark, and it blames everybody.",
            ["ember_wisp"] = "The light that ran into the ground comes up here at night. It would like company.",
            ["bloodwing"] = "It drinks a little, says sorry to nobody, and is home before dawn.",
            ["boglurker"] = "Half of it is mud. It has forgotten which half.",
            ["mire_toad"] = "It sits on a sunken wagon and thinks that it is the driver.",

            // Ancient Caves and Sunken Mine
            ["echo_bat"] = "It gives back the last word you said. Think about what that should be.",
            ["cave_troll"] = "He moved in when the miners moved out. He kept one helmet, for best.",
            ["garnet_sting"] = "The stones on its back are real. So is the other end.",
            ["geode_warden"] = "He has counted everyone who went through. He is still two short.",
            ["crystal_golem"] = "The light ran into the stone, and one day the stone got up.",
            ["blind_maw"] = "It never saw the star, so it misses nothing. It only hears you walk.",

            // Ember Crater
            ["cinder_ram"] = "It sharpens its horns on a door that is still too hot to open.",
            ["ash_drake"] = "It sleeps in the warm ash and wakes up in a bad mood, like everyone who sleeps too warm.",
            ["kilnback"] = "The smith built his ovens out of clay. One of them walked away.",
            ["ash_elemental"] = "What a fire leaves when nobody puts it out. It has been waiting for the bucket.",
            ["ash_harpy"] = "She nests over the forge because it never cools down. The eggs do not mind.",
            ["kiln_king"] = "He was a smith, and no king. He picked up something that he could not put down again.",

            // Sunken Ruins
            ["bell_crab"] = "The bells of the drowned court still ring every evening. Somebody has to ring them.",
            ["reef_marauder"] = "He dives for the silver of the Sea Court and never comes up with a whole set.",
            ["veil_jelly"] = "It drifts through the great hall like a guest who came too late for the dance.",
            ["tide_serpent"] = "It lies around the cellar with the wine. It does not drink, it only likes the bottles.",
            ["tide_guard"] = "He keeps the door of a hall that has no roof any more.",
            ["drowned_crown"] = "She was always late, so they rang the bells for her. She has forgotten who they rang for.",

            // The Clockmaker's Cellar
            ["windup_mouse"] = "Tock made it to keep the cat busy. It outlived the cat.",
            ["tin_soldier"] = "One of a box of twelve. He still asks about the other eleven.",
            ["cuckoo_sentry"] = "It comes out every hour to say that nobody is here. You have spoiled its record.",
            ["music_box_dancer"] = "She turns to the same tune each time. Hum along, and she misses a step.",
            ["clock_king"] = "He built a clock for a king and was afraid of it. He winds it every evening all the same.",

            // Spiritwood
            ["dusk_bloom"] = "It opens for music. Nobody has played here for a long time.",
            ["thorn_treant"] = "It lets deer through. For everybody else it closes the path.",
            ["briar_ranger"] = "Look at the arrows. They all stick in the ground in front of you.",
            ["moon_stag"] = "It walks one step behind a bigger stag that is not there.",
            ["frost_owl"] = "It came from a land where the summer stopped. It finds this wood too warm.",
            ["antler_saint"] = "He was given a light to carry, because a stag wants no throne. He is very tired.",

            // Obsidian Citadel
            ["obsidian_golem"] = "Built to turn people round, not to hurt them. It has forgotten the difference.",
            ["basalt_gargoyle"] = "It looks inward, at the castle, and not at the road. Nobody asks it why.",
            ["blackguard"] = "They swore to keep one man out. You are not that man. Listen for a moment: none of them breathes.",
            ["dusk_wraith"] = "Someone who stood guard so long that only the guarding is left.",
            ["brass_bull"] = "It was a present for the queen's gate. Nobody read the note that came with it.",

            // The Frostbound Crypt
            ["snow_shade"] = "It leaves no footprints and looks back to check.",
            ["frozen_squire"] = "He was told to wake the king when summer comes. He is still standing beside the bed.",
            ["icebone_archer"] = "His fingers froze around the string. He would let go if he could.",
            ["glacier_golem"] = "It moves one step a year. This is the year.",
            ["winter_king"] = "He would send no soldiers to guard a throne. Then he lay down to wait for summer.",

            // Voidreach
            ["rift_eye"] = "It looks for a light that used to be hidden here.",
            ["void_stalker"] = "It hunts whatever carries a lamp. It is not angry, only cold.",
            ["veil_magus"] = "He reads letters that were meant for somebody else, and he answers them.",
            ["night_drake"] = "It hatched after the star went out. It thinks that this is what a sky looks like.",
            ["void_weaver"] = "It mends the holes in the dark. You came in through one of them.",
            ["eclipse_queen"] = "She was the youngest of five, and she held on longest. She will ask you if you are cold. She would really like to know.",

            // Temple of the Buried Sun
            ["sun_scarab"] = "It rolls a small gold ball toward the door each morning. In the evening it is back.",
            ["dune_viper"] = "It keeps the only warm step in the temple. You were about to sit on it.",
            ["linen_guardian"] = "Wrapped with great care, by people who thought that they would be back tomorrow.",
            ["jackal_lancer"] = "He was told: wake her at sunrise. He has watched the sand every night since.",
            ["sun_queen"] = "The sky went dark, and she said: then I will be the sun. Be kind when you tell her the time.",

            // Starfall Summit and The Hollow Throne
            ["dawn_griffin"] = "They circle the place where the star stood. They think that it is only late.",
            ["star_tyrant"] = "It guards the empty place on the summit. Nobody asked it to, and nobody dares to say so.",
            ["star_sentinel"] = "They built the throne. Nobody ever told them that they could go home.",
            ["stellar_colossus"] = "It carried the stones of the throne up the mountain. It would like to put them back.",
            ["astral_hydra"] = "Many heads and one light sleeper. They all lie curled around the same small glow.",
            ["ancient_dragon"] = "It has seen four stars come and go. It liked the second one.",
            ["hollow_sovereign"] = "He wears the crowns of all the others. Under them there is still somebody.",
        };

        public static IReadOnlyCollection<string> Ids => texts.Keys;

        /// <summary>The text for this enemy as it reads at this point of the story; "" when there is none.</summary>
        public static string Of(string enemyId, QuestJournal quests = null) =>
            enemyId == null || !texts.TryGetValue(enemyId, out string text) ? ""
            : LaterTexts.Or(enemyId, PachariLocalization.Get($"monster.{enemyId}.text", text), quests);
    }
}
