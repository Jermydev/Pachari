using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// One of the party in a raid or a dungeon together, on a computer: the fighter of their class, standing beside the enemy and turned to it, with the name
    /// below. It strikes, shoots or casts when the fight counts their damage. Who has fallen lies on the ground.
    /// </summary>
    internal sealed class PartyFighter
    {
        /// <summary>How far away the next blow can seem to be. A fighter whose damage comes late waits with the weapon raised.</summary>
        private const float Waits = .15f, Usual = 1.4f, Quickest = .7f, Slowest = 4f, StandsAfter = 5f;
        private static readonly Color Lit = new(.96f, .91f, .88f), Fallen = new(.5f, .44f, .5f);

        public readonly VisualElement Root = new() { pickingMode = PickingMode.Ignore };
        private readonly VisualElement ground = new() { pickingMode = PickingMode.Ignore };
        private readonly Image picture = new() { name = "party-fighter-picture", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
        private readonly Label name = new() { pickingMode = PickingMode.Ignore };
        private readonly FighterFigure figure;
        private readonly FighterMotion motion = new();
        private readonly float offset;
        private string player, style;
        private double damage;
        private float sinceHit, every = Usual;

        public bool IsDown { get; private set; }
        public Texture Picture => picture.image;

        /// <param name="place">1 and 2 stand in front, left and right of the enemy, 3 and 4 behind them.</param>
        public PartyFighter(int place)
        {
            Root.AddToClassList("party-fighter");
            Root.AddToClassList("party-fighter--" + place);
            Root.EnableInClassList("party-fighter--right", place % 2 == 0); // the pictures look to the right
            ground.AddToClassList("party-fighter__figure");
            picture.AddToClassList("party-fighter__picture");
            name.AddToClassList("party-fighter__name");
            ground.Add(picture);
            ground.RegisterCallback<GeometryChangedEvent>(e => Stand(e.newRect.size));
            Root.Add(ground);
            Root.Add(name);
            offset = place * 1.7f;
            figure = new FighterFigure(picture);
        }

        /// <summary>The picture is as large as there is room for, and its feet are always just above the name.</summary>
        private void Stand(Vector2 room)
        {
            float side = Mathf.Floor(Mathf.Min(room.x, room.y));
            if (float.IsNaN(side) || side <= 0) return;
            picture.style.width = picture.style.height = side;
            picture.style.left = (room.x - side) * .5f;
        }

        public void Show(string who, string says, string fights, double done, bool down, bool own)
        {
            if (player != who || style != fights)
            {
                (player, style, damage, sinceHit, every) = (who, fights, done, StandsAfter, Usual);
                motion.Rest();
                figure.Dress(fights, false, fights, _ => null, null);
            }
            if (name.text != says) name.text = says;
            name.EnableInClassList("party-fighter__name--own", own);
            if (done > damage)
            {
                if (sinceHit < Slowest) every = Mathf.Clamp(sinceHit, Quickest, Slowest);
                sinceHit = 0;
                motion.Hit();
            }
            damage = done;
            if (IsDown != down) motion.Rest();
            IsDown = down;
            Root.EnableInClassList("party-fighter--down", down);
        }

        /// <param name="moves">False when the settings want it still.</param>
        public void Move(float time, float delta, bool moves)
        {
            if (style == null) return;
            sinceHit += delta;
            if (IsDown || !moves)
            {
                motion.Rest();
                figure.Show(FighterMotion.Still(figure.Kind), 0, 0, Vector2.zero, IsDown ? Fallen : Lit, new Scale(Vector2.one));
                return;
            }
            motion.Tick(delta, every, sinceHit < StandsAfter ? Mathf.Max(Waits, every - sinceHit) : -1);
            var frame = motion.Now(figure.Kind, true);
            float breath = Mathf.Sin(time * 2.3f + offset) * .5f + .5f;
            frame.Lean += Mathf.Sin(time * 1.15f + offset) * .55f * frame.Calm;
            figure.Show(frame, 0, 0, Vector2.zero, Lit, new Scale(new Vector2(1 + breath * .006f * frame.Calm, 1 + breath * .014f * frame.Calm)));
        }
    }
}
