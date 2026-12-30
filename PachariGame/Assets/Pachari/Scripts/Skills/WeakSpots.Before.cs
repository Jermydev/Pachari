using System;
using System.Collections.Generic;
using System.Linq;
using static Pachari.Skills.CombatDamageType;

namespace Pachari.Skills
{
    /// <summary>
    /// The enemies as they are while they do not dodge (<see cref="EnemiesDodge"/>): what does more damage and how much more. Nothing misses and nothing is wrong.
    /// Strong is the weak spot an enemy always had. Small ones came with the kinds of damage, so that every enemy has something for every class.
    /// This file can go once enemies dodge in the game.
    /// </summary>
    public static partial class WeakSpots
    {
        /// <summary>How much more the right kind does without misses: on the weak spot an enemy always had, and on the new ones.</summary>
        public const int Strong = 30, Small = 20;

        private static readonly Dictionary<string, WeakSpot> before = TableBefore();

        private static (CombatDamageType, int)[] More(int percent, params CombatDamageType[] types) => types.Select(t => (t, percent)).ToArray();

        /// <summary>A part of a raid or a floor of the tower without misses: all of it alike.</summary>
        internal static WeakSpot StrongTo(params CombatDamageType[] types) => new(More(Strong, types));

        private static Dictionary<string, WeakSpot> TableBefore()
        {
            var all = new Dictionary<string, WeakSpot>(StringComparer.Ordinal);
            void Add(string id, string why, params (CombatDamageType, int)[][] weakTo) => all.Add(id, new WeakSpot(weakTo.SelectMany(w => w).ToArray(), why));
            (CombatDamageType, int)[] Strong(params CombatDamageType[] types) => More(WeakSpots.Strong, types);
            (CombatDamageType, int)[] Small(params CombatDamageType[] types) => More(WeakSpots.Small, types);
            var AnyMagic = Strong(DamageTypes.Elements.ToArray());

            Add("goblin_scout", "Soft skin and rags.", AnyMagic, Small(Slashing));
            Add("duskcap", "A plant: it burns.", Strong(Piercing), Small(Slashing, Fire));
            Add("mind_goblin", "His cloak catches the wind.", Strong(Piercing), Small(Wind));
            Add("thorn_boar", "Thick hide.", AnyMagic, Small(Piercing));
            Add("moss_beetle", "Insects hate the cold.", Strong(Slashing), Small(Blunt, Ice));
            Add("bristlecomb", "It runs and cannot fly: the ground holds its feet.", Strong(Piercing), Small(Earth));
            Add("gloam_ox", "Thick hide.", AnyMagic, Small(Piercing));
            Add("veil_crow", "Feathers: blown out of the sky.", Strong(Slashing), Small(Wind));
            Add("pale_goose", "Feathers, and a lot of them.", Strong(Piercing), Small(Wind));
            Add("night_ram", "Thick wool stops blades.", AnyMagic, Small(Blunt));
            Add("bandit_scout", "His own scarf blows over his eyes.", Strong(Slashing), Small(Wind));
            Add("trail_archer", "A wet bowstring does not shoot.", Strong(Slashing), Small(Water));
            Add("iron_hound", "Iron spikes draw the lightning.", Strong(Piercing), Small(Lightning));
            Add("hobgoblin_brute", "Iron plates draw the lightning.", Strong(Piercing), Small(Blunt, Lightning));
            Add("scarlet_duelist", "Cloth.", AnyMagic, Small(Slashing));
            Add("marsh_wolf", "Fur.", Strong(Piercing), Small(Fire));
            Add("ember_wisp", "Nothing but flame.", Strong(Slashing), Small(Water));
            Add("bloodwing", "Insects hate the cold.", Strong(Slashing), Small(Ice));
            Add("boglurker", "Lives in water.", Small(Piercing, Lightning));
            Add("mire_toad", "Blades slide off the slime.", AnyMagic, Small(Blunt));
            Add("echo_bat", "Fur.", Strong(Slashing), Small(Fire));
            Add("cave_troll", "Skin like stone.", AnyMagic, Small(Blunt));
            Add("garnet_sting", "Hard shell.", AnyMagic, Small(Blunt));
            Add("crystal_golem", "A falling rock breaks crystal.", Strong(Piercing), Small(Blunt, Earth));
            Add("blind_maw", "Wet through and through.", Strong(Piercing), Small(Lightning));
            Add("cinder_ram", "Horns and crust.", AnyMagic, Small(Blunt));
            Add("ash_drake", "Scales: cold makes it slow.", Strong(Piercing), Small(Ice));
            Add("kilnback", "Hot embers between the plates.", Strong(Piercing), Small(Blunt, Water));
            Add("ash_elemental", "It burns.", Strong(Slashing), Small(Blunt, Water));
            Add("ash_harpy", "Feathers and wide wings.", Strong(Slashing), Small(Wind));
            Add("bell_crab", "Shell.", AnyMagic, Small(Blunt));
            Add("reef_marauder", "Wet cloth.", AnyMagic, Small(Slashing));
            Add("veil_jelly", "A bag of water.", Strong(Piercing), Small(Lightning));
            Add("tide_serpent", "Scales: cold makes it slow.", Strong(Slashing), Small(Piercing, Ice));
            Add("tide_guard", "Lives in water.", Strong(Slashing), Small(Lightning));
            Add("dusk_bloom", "A plant: it burns.", Strong(Piercing), Small(Slashing, Fire));
            Add("thorn_treant", "Old, dry wood.", Small(Blunt, Fire));
            Add("briar_ranger", "Cloak and long hair.", Strong(Slashing), Small(Wind));
            Add("moon_stag", "Slim legs: the ground holds them.", Strong(Slashing), Small(Piercing, Earth));
            Add("frost_owl", "Feathers full of ice.", Strong(Piercing), Small(Fire));
            Add("obsidian_golem", "Black glass.", AnyMagic, Small(Blunt));
            Add("basalt_gargoyle", "Ice splits stone.", Strong(Slashing), Small(Blunt, Ice));
            Add("blackguard", "Iron plates draw the lightning.", Strong(Piercing), Small(Blunt, Lightning));
            Add("dusk_wraith", "Nothing but cloth.", Small(Slashing, Wind));
            Add("brass_bull", "Brass.", AnyMagic, Small(Blunt));
            Add("rift_eye", "Sand in the eye.", Strong(Piercing), Small(Earth));
            Add("void_stalker", "A big cat: hates getting wet.", Strong(Slashing), Small(Piercing, Water));
            Add("veil_magus", "Robe and hood.", Strong(Slashing), Small(Wind));
            Add("night_drake", "Scales: cold makes it slow.", Strong(Piercing), Small(Ice));
            Add("void_weaver", "Hard shell.", AnyMagic, Small(Blunt));
            Add("dawn_griffin", "Feathers and wide wings.", Strong(Slashing), Small(Piercing, Wind));
            Add("star_tyrant", "Metal plates draw the lightning.", Strong(Piercing), Small(Blunt, Lightning));
            Add("star_sentinel", "Its long ribbons burn.", Strong(Piercing), Small(Fire));
            Add("stellar_colossus", "Stone and crystal.", AnyMagic, Small(Blunt));
            Add("ancient_dragon", "Scales: cold makes it slow.", Strong(Piercing), Small(Ice));
            Add("hobgoblin_chief", "Soft belly, fur coat.", AnyMagic, Small(Slashing));
            Add("geode_warden", "Stone and crystal.", AnyMagic, Small(Blunt));
            Add("kiln_king", "Made of embers.", Strong(Piercing), Small(Water));
            Add("drowned_crown", "Lives in water.", Strong(Piercing), Small(Lightning));
            Add("windup_mouse", "Tin.", AnyMagic, Small(Blunt));
            Add("tin_soldier", "Tin.", AnyMagic, Small(Blunt));
            Add("cuckoo_sentry", "Wet wood swells: its door stays shut.", Strong(Slashing), Small(Water));
            Add("music_box_dancer", "China: one shake is enough.", Strong(Piercing), Small(Blunt, Earth));
            Add("clock_king", "Brass and glass.", AnyMagic, Small(Blunt));
            Add("white_stag", "Slim legs: the ground holds them.", Strong(Slashing), Small(Piercing, Earth));
            Add("antler_saint", "Old bone breaks.", Strong(Slashing), Small(Blunt, Earth));
            Add("snow_shade", "Loose snow blows away.", Strong(Piercing), Small(Slashing, Wind));
            Add("frozen_squire", "Ice.", AnyMagic, Small(Blunt));
            Add("icebone_archer", "Old bone breaks.", Strong(Slashing), Small(Blunt, Earth));
            Add("glacier_golem", "Ice melts.", Strong(Piercing), Small(Blunt, Fire));
            Add("winter_king", "Fur and ice.", Strong(Slashing), Small(Blunt, Fire));
            Add("eclipse_queen", "He burns.", Strong(Piercing), Small(Water));
            Add("sun_scarab", "It carries a small, hot sun.", Strong(Piercing), Small(Blunt, Water));
            Add("dune_viper", "Scales: cold makes it slow.", Strong(Slashing), Small(Piercing, Ice));
            Add("linen_guardian", "Dry linen.", AnyMagic, Small(Slashing));
            Add("jackal_lancer", "A fast runner: the ground holds his feet.", Strong(Piercing), Small(Earth));
            Add("sun_queen", "Cloth.", AnyMagic, Small(Slashing));
            Add("astral_hydra", "Scales: cold makes it slow.", Strong(Piercing), Small(Ice));
            Add("hollow_sovereign", "She is all winter.", Strong(Slashing), Small(Fire));
            return all;
        }
    }
}
