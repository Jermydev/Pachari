using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The player's own figure in a fight. Its class picture wears armour and holds a weapon, so it is only shown to a player who
    /// has both on. Everybody else is a plain figure in a shirt, with just the pieces on it that are really worn.
    /// </summary>
    public sealed partial class CombatPanel
    {
        /// <summary>The poses of the plain figure: Resources Pachari/Frontier/plain_0 to plain_3.</summary>
        internal const string PlainFigure = "plain";

        private FighterFigure fighter;
        private readonly FighterMotion motion = new();
        private Texture2D[] guardPoses;
        private string shownStyle;
        private float enemyAt;      // how far from the figure the enemy stands, in the figure's squares; 0 before the page was laid out

        /// <summary>Which pictures show this player: the class ones when a weapon and body armour are worn, the plain ones when not.</summary>
        internal static string FigureFor(CombatManager combat, string style) =>
            string.IsNullOrEmpty(combat.GetEquippedItemId(style, EquipmentSlot.Tool)) || string.IsNullOrEmpty(combat.GetEquippedItemId(style, EquipmentSlot.Chest))
                ? PlainFigure : style;

        // With every refresh of the page: the right pictures for the style and for what is worn.
        private void DressFigure(string style)
        {
            fighter ??= new FighterFigure(playerPortrait);
            if (shownStyle != style) motion.Rest();
            shownStyle = style;
            string figure = FigureFor(combat, style);
            bool hasShield = style == "melee" && !combat.BothHandsTaken(style);
            fighter.Dress(figure, figure == PlainFigure, style, slot => database?.FindItem(combat.GetEquippedItemId(style, slot)),
                hasShield ? database?.FindItem(combat.GetEquippedItemId("defence", EquipmentSlot.Tool)) : null);
        }

        /// <summary>A block is drawn with the shield up, so only for a player in armour who has one.</summary>
        private bool HasGuardPose => !fighter.IsPlain && shownStyle == "melee" && !string.IsNullOrEmpty(combat.GetEquippedItemId("defence", EquipmentSlot.Tool));

        private static readonly Color UsualTint = new(.96f, .91f, .88f), GuardTint = new(.54f, .88f, 1f);
        private const float DodgeStep = -5.8f, DodgeDip = 1.3f; // squares of the figure

        /// <summary>Every frame while the stage is on screen.</summary>
        /// <param name="moves">False when the settings want it still.</param>
        private void MoveFighter(float time, float deltaTime, bool moves)
        {
            if (fighter == null) return;
            if (enemyAt > 0) fighter.Reach = enemyAt;
            float guard = moves ? Mathf.Clamp01(blockRemaining / BlockDuration) : 0f, dodge = DodgePart(deltaTime);
            var colour = effects.Flash(Color.Lerp(UsualTint, GuardTint, guard * guard), deltaTime);
            var aside = new Vector2(DodgeStep, DodgeDip) * dodge;
            if (!moves)
            {
                motion.Rest();
                fighter.Show(FighterMotion.Still(fighter.Kind), 0, 0, aside, colour, new Scale(Vector2.one));
                return;
            }
            float every = combat.AttackSeconds;
            motion.Tick(deltaTime, every, combat.IsActive && !combat.IsEnemyDefeated ? (1 - combat.AttackProgress) * every : -1);
            var frame = motion.Now(fighter.Kind, !fighter.IsPlain);
            // Breathing: the chest goes up and down, the figure sways, the weapon a little later than both.
            float breath = Mathf.Sin(time * 2.3f) * .5f + .5f;
            var scale = new Scale(new Vector2(1 + breath * .006f * frame.Calm, 1 + breath * .014f * frame.Calm));
            frame.Lean += Mathf.Sin(time * 1.15f) * .55f * frame.Calm;
            float raised = Mathf.Sin(guard * Mathf.PI);
            if (guard > 0 && HasGuardPose)
            {
                int pose = Mathf.Min(3, (int)((1 - guard) * 4));
                fighter.ShowGuard(guardPoses ??= SkillPoses.Load("defence"), pose, colour, new Translate(Length.Percent(-1.5f * raised), 0), new Rotate(-1.5f * raised), scale);
                return;
            }
            frame.Lean -= raised;
            fighter.Show(frame, Mathf.Sin(time * 2.3f - .7f) * 1.6f * frame.Calm, raised, aside, colour, scale);
        }
    }
}
