using System;
using System.Collections.Generic;
using System.Linq;
using static Pachari.Skills.CombatDamageType;

namespace Pachari.Skills
{
    /// <summary>
    /// The element of every enemy, the kinds of hit that are right and wrong for it, how well it dodges, and one short line for each why. The one place for all of it:
    /// areas, dungeons and all pages look an enemy up here by its id. Which spells are right follows from the element (<see cref="DamageTypes.WhatBeats"/>). At most
    /// one kind of hit is wrong. In the Goblin Forest none is, not even bare fists, and neither is the fire a mage begins with.
    /// </summary>
    public static partial class WeakSpots
    {
        /// <summary>How well enemies dodge: big ones that can not move, heavy ones, the usual ones, quick ones, and small or flying ones.</summary>
        public const int Rooted = 5, Heavy = 10, Usual = 15, Quick = 20, Flying = 25;

        private static readonly Dictionary<string, WeakSpot> table = Table();

        public static WeakSpot Of(string enemyId) => enemyId != null && (EnemiesDodge.IsOn ? table : before).TryGetValue(enemyId, out var spot) ? spot : WeakSpot.None;
        public static bool Knows(string enemyId) => enemyId != null && table.ContainsKey(enemyId) && before.ContainsKey(enemyId);

        private static Dictionary<string, WeakSpot> Table()
        {
            var all = new Dictionary<string, WeakSpot>(StringComparer.Ordinal);
            CombatDamageType[] Kinds(params CombatDamageType[] types) => types;
            void Add(string id, CombatDamageType element, int dodge, string why, CombatDamageType[] right, string whyWrong, params CombatDamageType[] wrong) =>
                all.Add(id, WeakSpot.With(element, dodge, right, wrong, why, whyWrong));

            // Goblin Forest
            Add("goblin_scout", Earth, Heavy, "Soft skin and rags.", Kinds(Piercing, Slashing), "The forest floor is his home.");
            Add("duskcap", Earth, Rooted, "Its spores blow away.", Kinds(Piercing, Slashing), "It grows straight out of the ground.");
            Add("mind_goblin", Earth, Heavy, "His cloak catches the wind.", Kinds(Piercing), "The forest floor is his home.");
            Add("thorn_boar", Earth, Heavy, "Thick hide.", Kinds(Piercing), "He digs in the dirt all day.");
            Add("moss_beetle", Earth, Rooted, "The wind dries out its moss.", Kinds(Slashing, Blunt), "It lives in the ground.");
            // Blight Acres
            Add("bristlecomb", Lightning, Quick, "It runs and cannot fly: the ground holds its feet.", Kinds(Piercing), "It is as quick as lightning.");
            Add("gloam_ox", Earth, Rooted, "Thick hide.", Kinds(Piercing), "It stands firm on its ground, and blows do not move it.", Blunt);
            Add("veil_crow", Wind, Quick, "Ice makes its feathers heavy.", Kinds(Slashing), "It flies: heavy blows are too slow, and the ground is far away.", Blunt);
            Add("pale_goose", Water, Heavy, "Feathers, and a lot of them.", Kinds(Piercing), "Water runs off its feathers, and its down softens blows.", Blunt);
            Add("night_ram", Ice, Heavy, "Under the wool it is only a sheep.", Kinds(Blunt), "Thick wool stops blades and keeps the cold out.", Slashing);
            // Bandit Trail
            Add("bandit_scout", Earth, Quick, "His own scarf blows over his eyes.", Kinds(Slashing), "He is quicker than a heavy weapon, and he sleeps on the bare ground.", Blunt);
            Add("trail_archer", Wind, Usual, "Her fingers get too cold to shoot.", Kinds(Slashing), "She knows arrows, and the forest is her home.", Piercing);
            Add("iron_hound", Fire, Usual, "Iron spikes rust.", Kinds(Piercing), "Blades catch in the spikes, and iron from the forge is used to fire.", Slashing);
            Add("hobgoblin_brute", Fire, Rooted, "Iron plates rust.", Kinds(Piercing, Blunt), "Blades slide off the plates, and iron from the forge is used to fire.", Slashing);
            Add("scarlet_duelist", Lightning, Quick, "Cloth.", Kinds(Slashing), "He is quicker than a heavy weapon, and as fast as lightning.", Blunt);
            // Misty Marsh
            Add("marsh_wolf", Water, Quick, "Wet fur.", Kinds(Piercing), "He lives in the marsh, and he is quicker than a heavy weapon.", Blunt);
            Add("ember_wisp", Fire, Flying, "Nothing but flame.", Kinds(Slashing), "A point flies right through it, and it is fire itself.", Piercing);
            Add("bloodwing", Wind, Flying, "Insects hate the cold.", Kinds(Slashing), "It flies: heavy blows are too slow, and the ground is far away.", Blunt);
            Add("boglurker", Water, Heavy, "Lives in water.", Kinds(Piercing), "Blades slide off his back, and water is his home.", Slashing);
            Add("mire_toad", Water, Heavy, "Soft and slow.", Kinds(Blunt), "Blades slide off the slime, and water is its home.", Slashing);
            // Ancient Caves
            Add("echo_bat", Wind, Flying, "It falls asleep in the cold.", Kinds(Slashing), "It flies: heavy blows are too slow, and the ground is far away.", Blunt);
            Add("cave_troll", Earth, Rooted, "Even stone cracks.", Kinds(Blunt), "Skin like stone: points break on it, and earth does nothing to him.", Piercing);
            Add("garnet_sting", Earth, Heavy, "Hard shells crack.", Kinds(Blunt), "Blades slide off the shell, and it was born between the rocks.", Slashing);
            Add("crystal_golem", Ice, Rooted, "Heat cracks crystal.", Kinds(Piercing, Blunt), "Blades slide off crystal, and it is as cold as ice.", Slashing);
            Add("blind_maw", Water, Heavy, "Wet through and through.", Kinds(Piercing), "Soft as dough: it swallows blows, and it is always wet.", Blunt);
            // Ember Crater
            Add("cinder_ram", Fire, Heavy, "Horns and crust.", Kinds(Blunt), "Blades slide off the crust, and there is fire inside it.", Slashing);
            Add("ash_drake", Fire, Usual, "Hot scales: cold water cracks them.", Kinds(Piercing), "Blades slide off the scales, and it breathes fire.", Slashing);
            Add("kilnback", Fire, Rooted, "Hot embers between the plates.", Kinds(Piercing, Blunt), "Blades slide off the plates, and there is fire inside it.", Slashing);
            Add("ash_elemental", Fire, Usual, "It burns.", Kinds(Slashing, Blunt), "A point goes right through the ash, and it is fire itself.", Piercing);
            Add("ash_harpy", Fire, Quick, "Feathers and wide wings.", Kinds(Slashing), "Heavy blows are too slow for her, and her wings are on fire.", Blunt);
            // Sunken Ruins
            Add("bell_crab", Water, Rooted, "Shells crack.", Kinds(Blunt), "Blades slide off the shell, and water is its home.", Slashing);
            Add("reef_marauder", Water, Heavy, "Wet cloth.", Kinds(Slashing), "Points get stuck in his coat, and he has been under water for years.", Piercing);
            Add("veil_jelly", Water, Heavy, "A bag of water.", Kinds(Piercing), "It gives way to every blow, and it is water itself.", Blunt);
            Add("tide_serpent", Water, Usual, "Wet scales.", Kinds(Slashing, Piercing), "It winds out of the way of heavy blows, and water is its home.", Blunt);
            Add("tide_guard", Water, Usual, "Lives in water.", Kinds(Slashing), "His trident is longer than your points, and water is his home.", Piercing);
            // Spiritwood
            Add("dusk_bloom", Earth, Rooted, "Big petals: the wind tears them.", Kinds(Piercing, Slashing), "It springs back from blows, and its roots love the earth.", Blunt);
            Add("thorn_treant", Earth, Rooted, "Old wood: a storm breaks it.", Kinds(Blunt), "Blades get stuck in the wood, and its roots love the earth.", Slashing);
            Add("briar_ranger", Earth, Quick, "Cloak and long hair.", Kinds(Slashing), "She knows arrows, and the forest is her home.", Piercing);
            Add("moon_stag", Ice, Quick, "A coat full of ice.", Kinds(Slashing, Piercing), "It jumps away from heavy blows, and it runs with the wind.", Blunt);
            Add("frost_owl", Ice, Flying, "Feathers full of ice.", Kinds(Piercing), "Its feathers soften blows, and it is at home in the cold.", Blunt);
            // Obsidian Citadel
            Add("obsidian_golem", Lightning, Rooted, "Glass breaks.", Kinds(Blunt), "Points break on black glass, and lightning runs through its cracks.", Piercing);
            Add("basalt_gargoyle", Earth, Heavy, "The wind wears down old stone.", Kinds(Slashing, Blunt), "Points break on stone, and it is stone itself.", Piercing);
            Add("blackguard", Fire, Heavy, "Iron plates rust.", Kinds(Piercing, Blunt), "Blades slide off the plates, and iron from the forge is used to fire.", Slashing);
            Add("dusk_wraith", Water, Flying, "Nothing but wet cloth.", Kinds(Slashing), "A point goes right through, and wet cloth does not burn.", Piercing);
            Add("brass_bull", Fire, Rooted, "Brass bends.", Kinds(Blunt), "Points get stuck between the wheels, and there is a fire in its belly.", Piercing);
            // Voidreach
            Add("rift_eye", Lightning, Usual, "Sand in the eye.", Kinds(Piercing), "Its arms catch every blow, and it feeds on lightning.", Blunt);
            Add("void_stalker", Lightning, Flying, "A big cat: its paws sink into soft ground.", Kinds(Slashing, Piercing), "It is quicker than a heavy weapon, and lightning runs over its fur.", Blunt);
            Add("veil_magus", Lightning, Usual, "Robe and hood.", Kinds(Slashing), "Points get lost in the wide robe, and he calls the lightning himself.", Piercing);
            Add("night_drake", Wind, Usual, "Scales: cold makes it slow.", Kinds(Piercing), "Blades slide off the scales, and it rides on the wind.", Slashing);
            Add("void_weaver", Wind, Quick, "Hard shells crack.", Kinds(Blunt), "Blades slide off the shell, and no wind tears its web.", Slashing);
            // Starfall Summit
            Add("dawn_griffin", Wind, Quick, "Feathers and wide wings.", Kinds(Slashing, Piercing), "Heavy blows are too slow for it, and the ground is far away.", Blunt);
            Add("star_tyrant", Water, Heavy, "Metal plates draw the lightning.", Kinds(Piercing, Blunt), "Blades slide off the plates, and fire does not get through them.", Slashing);
            Add("star_sentinel", Ice, Usual, "Its long ribbons burn.", Kinds(Piercing), "It is quicker than a heavy weapon, and the wind carries it.", Blunt);
            Add("stellar_colossus", Lightning, Rooted, "Stone and crystal break.", Kinds(Blunt), "Points break on crystal, and lightning only makes it shine.", Piercing);
            Add("ancient_dragon", Fire, Heavy, "Hot scales: cold water cracks them.", Kinds(Piercing), "Its thick scales take every blow, and it breathes fire.", Blunt);
            // Dungeons
            Add("hobgoblin_chief", Earth, Heavy, "Soft belly, fur coat.", Kinds(Slashing), "His belly softens blows, and he is as heavy as a rock.", Blunt);
            Add("geode_warden", Ice, Rooted, "Stone and crystal break.", Kinds(Blunt), "Points break on crystal, and it is as cold as ice.", Piercing);
            Add("kiln_king", Fire, Heavy, "Made of embers.", Kinds(Piercing), "Hot ash gives way to every blow, and he is fire itself.", Blunt);
            Add("drowned_crown", Water, Heavy, "Lives in water.", Kinds(Piercing), "Soft as dough: it swallows blows, and water is its home.", Blunt);
            Add("windup_mouse", Earth, Flying, "Tin bends, and wind blows dust into its wheels.", Kinds(Blunt), "Blades slide off the tin, and tin comes out of the ground.", Slashing);
            Add("tin_soldier", Earth, Usual, "Tin bends, and one gust knocks him over.", Kinds(Blunt), "One small hole does not stop him, and his tin comes out of the ground.", Piercing);
            Add("cuckoo_sentry", Wind, Usual, "Its door freezes shut.", Kinds(Slashing), "Points get stuck in the wood, and it is quick with its door in any wind.", Piercing);
            Add("music_box_dancer", Lightning, Quick, "China: one shake is enough.", Kinds(Piercing, Blunt), "Blades slide off china, and it spins as fast as lightning.", Slashing);
            Add("clock_king", Fire, Heavy, "Brass and glass.", Kinds(Blunt), "Points get stuck between the wheels, and it was cast in fire.", Piercing);
            Add("white_stag", Earth, Quick, "Loose bones: the wind blows them apart.", Kinds(Slashing, Piercing), "It jumps away from heavy blows, and its feet are roots.", Blunt);
            Add("antler_saint", Ice, Heavy, "Old bone breaks.", Kinds(Slashing, Blunt), "Points slip between the bones, and the dead do not feel the cold.", Piercing);
            Add("snow_shade", Ice, Flying, "Snow melts.", Kinds(Piercing, Slashing), "Snow gives way to every blow, and it is made of winter.", Blunt);
            Add("frozen_squire", Ice, Heavy, "Ice breaks.", Kinds(Blunt), "Blades slide off the ice, and he is frozen already.", Slashing);
            Add("icebone_archer", Ice, Usual, "Old bone breaks.", Kinds(Slashing, Blunt), "Points slip between the bones, and he is frozen already.", Piercing);
            Add("glacier_golem", Ice, Rooted, "Ice melts.", Kinds(Piercing, Blunt), "Blades slide off the ice, and it is ice itself.", Slashing);
            Add("winter_king", Ice, Heavy, "Fur and ice.", Kinds(Slashing, Blunt), "Points get stuck in the fur, and winter is his own.", Piercing);
            Add("eclipse_queen", Fire, Heavy, "He burns.", Kinds(Piercing), "His thick coat softens blows, and he burns already.", Blunt);
            Add("sun_scarab", Fire, Heavy, "It carries a small, hot sun.", Kinds(Piercing, Blunt), "Blades slide off the shell, and it carries fire on its back.", Slashing);
            Add("dune_viper", Wind, Quick, "Scales: cold makes it slow.", Kinds(Slashing, Piercing), "It winds out of the way of heavy blows, and it is as fast as the wind.", Blunt);
            Add("linen_guardian", Earth, Heavy, "Dry linen.", Kinds(Slashing), "Points get stuck in the linen, and he lay in the ground for ages.", Piercing);
            Add("jackal_lancer", Lightning, Quick, "A fast runner: the ground holds his feet.", Kinds(Piercing), "He is quicker than a heavy weapon, and he runs as fast as lightning.", Blunt);
            Add("sun_queen", Fire, Usual, "Cloth.", Kinds(Slashing), "Points get lost in the wide robe, and the sun is hers.", Piercing);
            Add("astral_hydra", Water, Heavy, "Wet scales: one bolt reaches all three heads.", Kinds(Piercing), "Three heads see every heavy blow coming, and water is its home.", Blunt);
            Add("hollow_sovereign", Ice, Heavy, "She is all winter.", Kinds(Slashing), "Points get lost in the wide cloak, and winter is her own.", Piercing);
            return all;
        }
    }
}
