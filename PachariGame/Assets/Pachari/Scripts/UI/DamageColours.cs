using Pachari.Skills;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>The two colors of each element, in fights and on its sign. They are the ones of the bosses' moves, so fire looks like fire everywhere.</summary>
    internal static class DamageColours
    {
        /// <summary>Hits have no color of their own: parchment, as the numbers in a fight.</summary>
        private static readonly Color Plain = new(1f, .925f, .745f);

        public static (Color first, Color second) Of(CombatDamageType type) => type switch
        {
            CombatDamageType.Fire => BossMoveFx.ColoursOf(Pachari.Game.MoveLook.Fire),
            CombatDamageType.Water => BossMoveFx.ColoursOf(Pachari.Game.MoveLook.Water),
            CombatDamageType.Ice => BossMoveFx.ColoursOf(Pachari.Game.MoveLook.Frost),
            CombatDamageType.Earth => BossMoveFx.ColoursOf(Pachari.Game.MoveLook.Quake),
            CombatDamageType.Lightning => BossMoveFx.ColoursOf(Pachari.Game.MoveLook.Light),
            CombatDamageType.Wind => (new Color(.3f, .95f, .75f), new Color(.93f, .97f, 1f)),
            _ => (Plain, Plain)
        };

        /// <summary>For words on the dark pages and numbers over a picture: deep blue alone is too dark to read there.</summary>
        public static Color ForWords(CombatDamageType type)
        {
            var (first, second) = Of(type);
            return type is CombatDamageType.Water or CombatDamageType.Earth ? Color.Lerp(first, second, .4f) : first;
        }
    }
}
