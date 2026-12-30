using System.Collections.Generic;

namespace Pachari.Items
{
    /// <summary>
    /// The shields that are forged, the weakest first: one within every ten levels, never at a level where a set of armour is new. The one place for
    /// their numbers. How often a shield blocks belongs to the shield, not to its level, so the levels can move alone. After a change here run
    /// "Pachari/Shields From The Table": it writes level and armour into the items.
    /// </summary>
    public static class Shields
    {
        public readonly struct Forged
        {
            public readonly string Id;
            /// <summary>The Knight level it asks for.</summary>
            public readonly int Level;
            /// <summary>Extra chance to block a hit, in percent.</summary>
            public readonly int Block;
            public readonly int Armour;
            public Forged(string id, int level, int block, int armour) => (Id, Level, Block, Armour) = (id, level, block, armour);
        }

        public static readonly Forged[] All =
        {
            new("copper_shield", 5, 11, 1),
            new("defence_tool_kit", 16, 12, 2), // the Bulwark Shield, of iron
            new("steel_shield", 27, 13, 3),
            new("silver_shield", 35, 14, 5),
            new("obsidian_shield", 42, 15, 6),
            new("bloodstone_shield", 57, 16, 7),
            new("cobalt_shield", 65, 17, 9),
            new("starmetal_shield", 78, 18, 11),
            new("aetherite_shield", 86, 19, 12),
            new("worldheart_shield", 93, 20, 14), // the Nightfall Shield
        };

        /// <summary>The armour of the shields that are won or found. They block as often as the best forged one of their level.</summary>
        public static readonly Dictionary<string, int> ArmourOfRare = new()
        {
            ["mirejaw_shield"] = 10, ["rootwall"] = 10, ["elite_rootwall"] = 14, ["galeshriek_shield"] = 25, ["cinderhorn_shield"] = 31,
            ["wyrmshield"] = 17, ["elite_wyrmshield"] = 21, ["duskwyrm_shield"] = 50, ["mine_door_shield"] = 4, ["tidemother_shield"] = 18, ["nightmaw_shield"] = 40,
        };

        private static readonly Dictionary<string, int> blocks = new();
        static Shields()
        {
            foreach (var shield in All) blocks.Add(shield.Id, shield.Block);
        }

        // One percent more block saves as much health as three more armour at level 20 and thirteen at 99: eight is the middle.
        private const int ArmourPerBlock = 8;

        /// <summary>How good a shield is beside others: for "Better gear" and for the one that comes back into a free hand.</summary>
        public static int WorthOf(ItemDefinition shield) => BlockOf(shield) * ArmourPerBlock + shield.CombatGuard;

        /// <summary>How often this shield blocks, in percent.</summary>
        public static int BlockOf(ItemDefinition shield)
        {
            if (blocks.TryGetValue(shield.Id, out int block)) return block;
            block = All[0].Block;
            foreach (var forged in All) if (forged.Level <= shield.RequiredSkillLevel) block = forged.Block;
            return block;
        }
    }
}
