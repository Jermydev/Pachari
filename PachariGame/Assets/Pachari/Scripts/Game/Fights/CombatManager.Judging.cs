using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Whether a potion is strong enough for a dungeon takes hundreds of tried runs to know. Nobody waits for that in one picture:
    /// these answer whether it is known, and work on it for a moment when it is not. Once they say yes, the usual questions
    /// (<see cref="SuitsLastFight"/>, <see cref="WhatToBring(DungeonDefinition, string)"/>) answer at once.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>What a screen says until the answer is known.</summary>
        public const string TryingOutText = "Trying out how safe you are here…";

        /// <summary>How this kind and the one in the slot do in the last fight is known.</summary>
        public bool KnowsLastFight(ItemDefinition potion)
        {
            var (style, _, dungeon) = LastFight;
            bool Knows(ItemDefinition kind) => kind == null || IsStrongEnoughSoon(kind, dungeon, style) != null;
            return dungeon == null || Knows(RunPotion) && Knows(potion);
        }

        /// <summary><see cref="OnlyWeakPotion"/> is known for the last fight.</summary>
        public bool KnowsOnlyWeakPotion
        {
            get
            {
                var (style, _, dungeon) = LastFight;
                if (dungeon == null) return true;
                foreach (var (potion, _) in PotionsInOrder())
                {
                    var strong = IsStrongEnoughSoon(potion, dungeon, style);
                    if (strong != false) return strong == true;
                }
                return true;
            }
        }

        /// <summary><see cref="IsLastFightLostByOldArmour"/> is known.</summary>
        public bool KnowsLastFightsArmour
        {
            get
            {
                var (style, _, dungeon) = LastFight;
                if (dungeon == null || !IsArmourTooOld(dungeon, style) || NextPotion is not { } next) return true;
                foreach (var potion in PotionKinds)
                {
                    if (potion != next && inventory.Count(potion.Id) <= 0) continue;
                    var strong = IsStrongEnoughSoon(potion, dungeon, style);
                    if (strong != false) return strong == true;
                }
                return true;
            }
        }

        private System.Diagnostics.Stopwatch hurry;
        private double hurryMilliseconds;
        private bool isMissing;

        /// <summary>How safe a run of this dungeon is is known, also which kind of the bank would do better.</summary>
        public bool KnowsRun(DungeonDefinition dungeon)
        {
            WhatToBringSoon(dungeon, ActiveSkillId, out bool isKnown);
            return isKnown;
        }
    }
}
