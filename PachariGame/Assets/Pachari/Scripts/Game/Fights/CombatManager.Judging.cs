using System;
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
        public bool KnowsLastFight(ItemDefinition potion) => WithNext(() => KnowsLast(potion));
        private bool KnowsLast(ItemDefinition potion)
        {
            var (style, _, dungeon) = LastFight;
            bool Knows(ItemDefinition kind) => kind == null || IsStrongEnoughSoon(kind, dungeon, style) != null;
            return dungeon == null || Knows(RunPotion) && Knows(potion);
        }

        /// <summary><see cref="OnlyWeakPotion"/> is known for the last fight.</summary>
        public bool KnowsOnlyWeakPotion => WithNext(() => KnowsWeakPotion);
        private bool KnowsWeakPotion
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
        public bool KnowsLastFightsArmour => WithNext(() => KnowsArmour);
        private bool KnowsArmour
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
        private bool isMissing, hasWorked;

        // From here on answers that take long may stay out: whoever asks works on them for so many milliseconds and looks at isMissing at the end.
        // Without any time, as for the last ones of many cards in one picture, nothing new is worked out at all.
        private void Hurry(double milliseconds) =>
            (hurry, hurryMilliseconds, isMissing, hasWorked) = (System.Diagnostics.Stopwatch.StartNew(), milliseconds, false, milliseconds <= 0);

        // With any time one answer is worked out however late it is, or a slow PC would never come to the end.
        private bool MustWait()
        {
            if (hurry == null) return false;
            if (hasWorked && hurry.Elapsed.TotalMilliseconds >= hurryMilliseconds) return isMissing = true;
            hasWorked = true;
            return false;
        }

        /// <summary>
        /// As <see cref="ReadAtOnce{T}"/>, for a line that stands there already and may stay as it is for a few pictures more: works on it for so many milliseconds. False while it is
        /// not known; then ask again with the next picture.
        /// </summary>
        public bool ReadSoon<T>(Func<T> read, out T value, double milliseconds = PatienceInTheFight)
        {
            bool isFirst = hurry == null;
            if (isFirst) Hurry(milliseconds);
            try
            {
                value = ReadAtOnce(read);
                return !isMissing;
            }
            finally { if (isFirst) hurry = null; }
        }

        /// <summary>How safe a run of this dungeon is is known, also which kind of the bank would do better.</summary>
        public bool KnowsRun(DungeonDefinition dungeon)
        {
            WhatToBringSoon(dungeon, ActiveSkillId, out bool isKnown);
            return isKnown;
        }
    }
}
