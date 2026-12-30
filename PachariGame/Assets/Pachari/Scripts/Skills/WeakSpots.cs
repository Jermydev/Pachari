using System;
using System.Collections.Generic;
using System.Linq;
using static Pachari.Skills.CombatDamageType;

namespace Pachari.Skills
{
    /// <summary>
    /// What is right and what is wrong for every enemy, how well it dodges, and one short line why. The one place for it: areas, dungeons and all pages look an
    /// enemy up here by its id. Everybody has something right for every class. Wrong are one kind of hit and two elements at most. In the Goblin Forest no hit is
    /// wrong at all, not even with bare fists, and neither is the fire a mage begins with.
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
            // All elements but the wrong ones, and this kind of hit.
            CombatDamageType[] Magic(CombatDamageType hit, params CombatDamageType[] but) => DamageTypes.Elements.Except(but).Prepend(hit).ToArray();
            void Add(string id, int dodge, string why, CombatDamageType[] right, string whyWrong, params CombatDamageType[] wrong) =>
                all.Add(id, new WeakSpot(dodge, right, wrong, why, whyWrong));

            // Goblin Forest
            Add("goblin_scout", Heavy, "Soft skin and rags.", Magic(Slashing, Earth).Prepend(Piercing).ToArray(), "The forest floor is his home.", Earth);
            Add("duskcap", Rooted, "A plant: it burns.", Kinds(Piercing, Slashing, Fire), "It loves the rain.", Water);
            Add("mind_goblin", Heavy, "His cloak catches the wind.", Kinds(Piercing, Wind), "The forest floor is his home.", Earth);
            Add("thorn_boar", Heavy, "Thick hide.", Magic(Piercing, Water), "He bathes in every puddle.", Water);
            Add("moss_beetle", Rooted, "Insects hate the cold.", Kinds(Slashing, Blunt, Ice), "Its moss drinks the water.", Water);
            // Blight Acres
            Add("bristlecomb", Quick, "It runs and cannot fly: the ground holds its feet.", Kinds(Piercing, Earth), "It cannot fly, so no wind carries it off.", Wind);
            Add("gloam_ox", Rooted, "Thick hide.", Magic(Piercing, Earth), "It stands firm on its ground, and blows do not move it.", Blunt, Earth);
            Add("veil_crow", Quick, "Feathers: blown out of the sky.", Kinds(Slashing, Wind), "It flies: heavy blows are too slow, and the ground is far away.", Blunt, Earth);
            Add("pale_goose", Heavy, "Feathers, and a lot of them.", Kinds(Piercing, Wind), "Water runs off its feathers, and its down softens blows.", Blunt, Water);
            Add("night_ram", Heavy, "Under the wool it is only a sheep.", Magic(Blunt, Ice), "Thick wool stops blades and keeps the cold out.", Slashing, Ice);
            // Bandit Trail
            Add("bandit_scout", Quick, "His own scarf blows over his eyes.", Kinds(Slashing, Wind), "He is quicker than a heavy weapon.", Blunt);
            Add("trail_archer", Usual, "A wet bowstring does not shoot.", Kinds(Slashing, Water), "He knows arrows, and the forest is his home.", Piercing, Earth);
            Add("iron_hound", Usual, "Iron spikes draw the lightning.", Kinds(Piercing, Lightning), "Blades catch in the spikes, and iron from the forge is used to fire.", Slashing, Fire);
            Add("hobgoblin_brute", Rooted, "Iron plates draw the lightning.", Kinds(Piercing, Blunt, Lightning), "Blades slide off the plates, and no wind moves him.", Slashing, Wind);
            Add("scarlet_duelist", Quick, "Cloth.", Magic(Slashing), "She is quicker than a heavy weapon.", Blunt);
            // Misty Marsh
            Add("marsh_wolf", Quick, "Fur.", Kinds(Piercing, Fire), "He lives in the marsh, and he is quicker than a heavy weapon.", Blunt, Water);
            Add("ember_wisp", Flying, "Nothing but flame.", Kinds(Slashing, Water), "A point flies right through it, and it is fire itself.", Piercing, Fire);
            Add("bloodwing", Flying, "Insects hate the cold.", Kinds(Slashing, Ice), "It flies: heavy blows are too slow, and the ground is far away.", Blunt, Earth);
            Add("boglurker", Heavy, "Lives in water.", Kinds(Piercing, Lightning), "Blades slide off his back, and water is his home.", Slashing, Water);
            Add("mire_toad", Heavy, "Soft and slow.", Magic(Blunt, Water), "Blades slide off the slime, and water is its home.", Slashing, Water);
            // Ancient Caves
            Add("echo_bat", Flying, "Fur.", Kinds(Slashing, Fire), "It flies: heavy blows are too slow, and the ground is far away.", Blunt, Earth);
            Add("cave_troll", Rooted, "Even stone cracks.", Magic(Blunt, Earth), "Skin like stone: points break on it, and earth does nothing to him.", Piercing, Earth);
            Add("garnet_sting", Heavy, "Hard shells crack.", Magic(Blunt, Earth), "Blades slide off the shell, and it was born between the rocks.", Slashing, Earth);
            Add("crystal_golem", Rooted, "A falling rock breaks crystal.", Kinds(Piercing, Blunt, Earth), "Blades slide off crystal, and lightning only makes it shine.", Slashing, Lightning);
            Add("blind_maw", Heavy, "Wet through and through.", Kinds(Piercing, Lightning), "Soft as dough: it swallows blows, and it lives in the ground.", Blunt, Earth);
            // Ember Crater
            Add("cinder_ram", Heavy, "Horns and crust.", Magic(Blunt, Fire), "Blades slide off the crust, and there is fire inside it.", Slashing, Fire);
            Add("ash_drake", Usual, "Scales: cold makes it slow.", Kinds(Piercing, Ice), "Blades slide off the scales, and it breathes fire.", Slashing, Fire);
            Add("kilnback", Rooted, "Hot embers between the plates.", Kinds(Piercing, Blunt, Water), "Blades slide off the plates, and there is fire inside it.", Slashing, Fire);
            Add("ash_elemental", Usual, "It burns.", Kinds(Slashing, Blunt, Water), "A point goes right through the ash, and it is fire itself.", Piercing, Fire);
            Add("ash_harpy", Quick, "Feathers and wide wings.", Kinds(Slashing, Wind), "Heavy blows are too slow for her, and her wings are on fire.", Blunt, Fire);
            // Sunken Ruins
            Add("bell_crab", Rooted, "Shells crack.", Magic(Blunt, Water), "Blades slide off the shell, and water is its home.", Slashing, Water);
            Add("reef_marauder", Heavy, "Wet cloth.", Magic(Slashing, Water), "Points get stuck in his coat, and he has been under water for years.", Piercing, Water);
            Add("veil_jelly", Heavy, "A bag of water.", Kinds(Piercing, Lightning), "It gives way to every blow, and it is water itself.", Blunt, Water);
            Add("tide_serpent", Usual, "Scales: cold makes it slow.", Kinds(Slashing, Piercing, Ice), "It winds out of the way of heavy blows, and water is its home.", Blunt, Water);
            Add("tide_guard", Usual, "Lives in water.", Kinds(Slashing, Lightning), "His trident is longer than your points, and water is his home.", Piercing, Water);
            // Spiritwood
            Add("dusk_bloom", Rooted, "A plant: it burns.", Kinds(Piercing, Slashing, Fire), "It springs back from blows, and it loves the rain.", Blunt, Water);
            Add("thorn_treant", Rooted, "Old, dry wood.", Kinds(Blunt, Fire), "Blades get stuck in the wood, and its roots love the earth.", Slashing, Earth);
            Add("briar_ranger", Quick, "Cloak and long hair.", Kinds(Slashing, Wind), "She knows arrows, and the forest is her home.", Piercing, Earth);
            Add("moon_stag", Quick, "Slim legs: the ground holds them.", Kinds(Slashing, Piercing, Earth), "It jumps away from heavy blows, and it runs with the wind.", Blunt, Wind);
            Add("frost_owl", Flying, "Feathers full of ice.", Kinds(Piercing, Fire), "Its feathers soften blows, and it is at home in the cold.", Blunt, Ice);
            // Obsidian Citadel
            Add("obsidian_golem", Rooted, "Glass breaks.", Magic(Blunt, Fire), "Points break on black glass, and it was born in fire.", Piercing, Fire);
            Add("basalt_gargoyle", Heavy, "Heat and cold crack stone.", Kinds(Slashing, Blunt, Fire, Ice), "Points break on stone, and it is stone itself.", Piercing, Earth);
            Add("blackguard", Heavy, "Iron plates draw the lightning.", Kinds(Piercing, Blunt, Lightning), "Blades slide off the plates, and iron from the forge is used to fire.", Slashing, Fire);
            Add("dusk_wraith", Flying, "Nothing but cloth.", Kinds(Slashing, Fire, Wind), "A point goes right through, and the dead do not feel the cold.", Piercing, Ice);
            Add("brass_bull", Rooted, "Brass bends.", Magic(Blunt, Fire), "Points get stuck between the wheels, and there is a fire in its belly.", Piercing, Fire);
            // Voidreach
            Add("rift_eye", Usual, "Sand in the eye.", Kinds(Piercing, Earth), "Its arms catch every blow, and it feeds on lightning.", Blunt, Lightning);
            Add("void_stalker", Flying, "A big cat: hates getting wet.", Kinds(Slashing, Piercing, Water), "It is quicker than a heavy weapon, and lightning runs over its fur.", Blunt, Lightning);
            Add("veil_magus", Usual, "Robe and hood.", Kinds(Slashing, Wind), "Points get lost in the wide robe, and he calls the lightning himself.", Piercing, Lightning);
            Add("night_drake", Usual, "Scales: cold makes it slow.", Kinds(Piercing, Ice), "Blades slide off the scales, and it rides on the wind.", Slashing, Wind);
            Add("void_weaver", Quick, "Hard shells crack.", Magic(Blunt, Wind), "Blades slide off the shell, and no wind tears its web.", Slashing, Wind);
            // Starfall Summit
            Add("dawn_griffin", Quick, "Feathers and wide wings.", Kinds(Slashing, Piercing, Wind), "Heavy blows are too slow for it, and the ground is far away.", Blunt, Earth);
            Add("star_tyrant", Heavy, "Metal plates draw the lightning.", Kinds(Piercing, Blunt, Lightning), "Blades slide off the plates, and among the stars it is colder than ice.", Slashing, Ice);
            Add("star_sentinel", Usual, "Its long ribbons burn.", Kinds(Piercing, Fire), "It is quicker than a heavy weapon, and the wind carries it.", Blunt, Wind);
            Add("stellar_colossus", Rooted, "Stone and crystal break.", Magic(Blunt, Lightning), "Points break on crystal, and lightning only makes it shine.", Piercing, Lightning);
            Add("ancient_dragon", Heavy, "Scales: cold makes it slow.", Kinds(Piercing, Ice), "Its thick scales take every blow, and it breathes fire.", Blunt, Fire);
            // Dungeons
            Add("hobgoblin_chief", Heavy, "Soft belly, fur coat.", Magic(Slashing), "His belly softens blows.", Blunt);
            Add("geode_warden", Rooted, "Stone and crystal break.", Magic(Blunt, Earth), "Points break on crystal, and it is stone itself.", Piercing, Earth);
            Add("kiln_king", Heavy, "Made of embers.", Kinds(Piercing, Water), "Hot ash gives way to every blow, and he is fire itself.", Blunt, Fire);
            Add("drowned_crown", Heavy, "Lives in water.", Kinds(Piercing, Lightning), "Soft as dough: it swallows blows, and water is its home.", Blunt, Water);
            Add("windup_mouse", Flying, "Tin bends.", Magic(Blunt, Wind), "Blades slide off the tin, and it is too low for the wind.", Slashing, Wind);
            Add("tin_soldier", Usual, "Tin bends.", Magic(Blunt, Wind), "One small hole does not stop him, and he stands still in every wind.", Piercing, Wind);
            Add("cuckoo_sentry", Usual, "Wet wood swells: its door stays shut.", Kinds(Slashing, Water), "Points get stuck in the wood, and it is quick with its door in any wind.", Piercing, Wind);
            Add("music_box_dancer", Quick, "China: one shake is enough.", Kinds(Piercing, Blunt, Earth), "Blades slide off china, and it was baked in fire.", Slashing, Fire);
            Add("clock_king", Heavy, "Brass and glass.", Magic(Blunt, Fire), "Points get stuck between the wheels, and it was cast in fire.", Piercing, Fire);
            Add("white_stag", Quick, "Slim legs: the ground holds them.", Kinds(Slashing, Piercing, Earth), "It jumps away from heavy blows, and moss loves the rain.", Blunt, Water);
            Add("antler_saint", Heavy, "Old bone breaks.", Kinds(Slashing, Blunt, Earth), "Points slip between the bones, and the dead do not feel the cold.", Piercing, Ice);
            Add("snow_shade", Flying, "Loose snow blows away.", Kinds(Piercing, Slashing, Wind), "Snow gives way to every blow, and it is made of winter.", Blunt, Ice);
            Add("frozen_squire", Heavy, "Ice breaks.", Magic(Blunt, Ice), "Blades slide off the ice, and he is frozen already.", Slashing, Ice);
            Add("icebone_archer", Usual, "Old bone breaks.", Kinds(Slashing, Blunt, Earth), "Points slip between the bones, and he is frozen already.", Piercing, Ice);
            Add("glacier_golem", Rooted, "Ice melts.", Kinds(Piercing, Blunt, Fire), "Blades slide off the ice, and it is ice itself.", Slashing, Ice);
            Add("winter_king", Heavy, "Fur and ice.", Kinds(Slashing, Blunt, Fire), "Points get stuck in the fur, and winter is his own.", Piercing, Ice);
            Add("eclipse_queen", Heavy, "He burns.", Kinds(Piercing, Water), "His thick coat softens blows, and he burns already.", Blunt, Fire);
            Add("sun_scarab", Heavy, "It carries a small, hot sun.", Kinds(Piercing, Blunt, Water), "Blades slide off the shell, and it carries fire on its back.", Slashing, Fire);
            Add("dune_viper", Quick, "Scales: cold makes it slow.", Kinds(Slashing, Piercing, Ice), "It winds out of the way of heavy blows, and it lives in the hot sand.", Blunt, Fire);
            Add("linen_guardian", Heavy, "Dry linen.", Magic(Slashing, Earth), "Points get stuck in the linen, and he lay in the ground for ages.", Piercing, Earth);
            Add("jackal_lancer", Quick, "A fast runner: the ground holds his feet.", Kinds(Piercing, Earth), "He is quicker than a heavy weapon, and the desert taught him heat.", Blunt, Fire);
            Add("sun_queen", Usual, "Cloth.", Magic(Slashing, Fire), "Points get lost in the wide robe, and the sun is hers.", Piercing, Fire);
            Add("astral_hydra", Heavy, "Scales: cold makes it slow.", Kinds(Piercing, Ice), "Three heads see every heavy blow coming, and lightning only wakes them.", Blunt, Lightning);
            Add("hollow_sovereign", Heavy, "She is all winter.", Kinds(Slashing, Fire), "Points get lost in the wide cloak, and winter is her own.", Piercing, Ice);
            return all;
        }
    }
}
