using System;
using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Draws the player's own figure in a fight: its picture, and on the plain figure everything that is worn, from the back to
    /// the front. The weapon lies between the body and the fist: the arm is drawn once more over the handle, cut out of the same
    /// picture. The other hand of a weapon for two hands is the same arm again, behind the body. How the figure moves comes
    /// from FighterMotion, where a weapon is held from WeaponGrips.
    /// </summary>
    internal sealed class FighterFigure
    {
        /// <summary>The figure is drawn on 64 by 64 squares; every length here is in them.</summary>
        private const float Squares = 64f;

        // The plain figure, picture by picture: how far it leans, the fist that holds the weapon, and that arm.
        private static readonly float[] Leaning = { 0, -2, 3, 0 };
        private static readonly Vector2[] Fist = { new(48, 30), new(47, 30.5f), new(56, 27), new(49, 32) };
        private static readonly Rect[] Arm = { new(41, 26, 12, 12.5f), new(38, 26.5f, 14, 12.5f), new(43, 23, 18, 10), new(41, 28, 13, 11) };
        // In the second picture the near arm is drawn back.
        private static readonly Vector2 RearFist = new(19.6f, 25.6f);
        private static readonly Rect RearArm = new(14, 21.5f, 10.4f, 7.7f);
        // How far ahead of the first arm the second one may be: any further, and where it is cut comes out from behind the body.
        private static readonly float[] OtherArmAhead = { -.5f, 0, -2.5f, -.5f };
        // Only the fist and the wrist: beside them the string and the arrow run in front of the shoulder.
        private static readonly Rect RearHand = new(14, 21.5f, 8, 7.7f);
        // The front of the body, which hides what is behind it.
        private static readonly Rect Front = new(28, 24, 36, 40);
        // The class pictures were painted with the third one further to the left, to make room for the flash. This much keeps the feet where they are.
        private static readonly Dictionary<string, float> ThirdPicture = new() { { "melee", 7.6f }, { "ranged", 6.9f }, { "magic", 4.3f } };

        private const float ArrowLong = 34f, BoltLong = 13f;
        private const float HandComesFrom = 7f;
        // The painted arm points up by so many degrees, from the elbow to the fist.
        private const float ArmPointsUp = 27f;
        private static readonly Vector2 ShieldAt = new(46, 38);

        private sealed class Piece
        {
            public Image Picture;
            public EquipmentSlot Slot;
            public float X, Y, Size, LeanPart;
        }

        private readonly Image portrait;
        private readonly VisualElement layer;
        private readonly Image otherArm, front, arm, rearArm, shield, weapon;
        private readonly DrawnBow bow;
        private readonly ArrowPicture arrow;
        private readonly Piece[] pieces;
        private Texture2D[] poses;
        private int pose = -1;
        private bool rear;
        private string shape;       // plain, or the name of the class pictures
        private bool mage;
        private WeaponGrip grip;
        private float shieldSize = 20;
        private Color tint = Color.clear;

        /// <summary>Where the enemy stands, in squares from the left edge of the figure: an arrow flies that far.</summary>
        public float Reach = 92;

        public bool IsPlain { get; private set; }

        public FighterFigure(Image portrait)
        {
            this.portrait = portrait;
            layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.right = layer.style.top = layer.style.bottom = 0;
            Image Add(string name)
            {
                var picture = new Image { name = name, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                picture.style.position = Position.Absolute;
                picture.style.display = DisplayStyle.None;
                layer.Add(picture);
                return picture;
            }
            // Armour is painted looking to the left, and this figure looks to the right. His legs stand apart, so what they wear is wider.
            Piece Worn(EquipmentSlot slot, float x, float y, float size, float lean, float wide)
            {
                var picture = Add("worn-" + slot);
                Square(picture, size);
                picture.style.scale = new Scale(new Vector3(-wide, 1, 1));
                return new Piece { Picture = picture, Slot = slot, X = x, Y = y, Size = size, LeanPart = lean };
            }
            // From the back to the front.
            otherArm = Add("other-arm");
            shield = Add("worn-shield");
            front = Add("front");
            pieces = new[]
            {
                Worn(EquipmentSlot.Legs, 32.3f, 51, 24, .3f, 1.62f),
                Worn(EquipmentSlot.Boots, 34.2f, 55.8f, 18, 0, 2f),
                Worn(EquipmentSlot.Chest, 33, 34, 27, .8f, 1.05f),
                Worn(EquipmentSlot.Helmet, 34.6f, 13.2f, 28, 1, 1.1f)
            };
            weapon = Add("weapon");
            bow = new DrawnBow();
            layer.Add(bow);
            arrow = new ArrowPicture();
            layer.Add(arrow);
            arm = Add("arm");
            rearArm = Add("rear-arm");
            portrait.Add(layer);
        }

        private static void Square(VisualElement element, float size) => element.style.width = element.style.height = Length.Percent(size / Squares * 100);

        /// <summary>What the figure wears now. Null for nothing.</summary>
        /// <param name="figure">The name of the four pictures.</param>
        public void Dress(string figure, bool plain, string style, Func<EquipmentSlot, ItemDefinition> worn, ItemDefinition shieldWorn)
        {
            if (shape != figure)
            {
                shape = figure;
                poses = SkillPoses.Load(figure);
                pose = -1;
            }
            IsPlain = plain;
            layer.style.display = plain ? DisplayStyle.Flex : DisplayStyle.None;
            if (!plain) { grip = null; return; }
            if (mage != (style == "magic")) { mage = !mage; pose = -1; }
            foreach (var piece in pieces) Put(piece.Picture, worn(piece.Slot)?.Icon);
            Put(shield, shieldWorn?.Icon);
            if (shieldWorn != null) Square(shield, shieldSize = WeaponGrips.Of(shieldWorn.Icon).Size);
            var held = worn(EquipmentSlot.Tool)?.Icon;
            if (weapon.image != held || held != null && grip == null)
            {
                Put(weapon, held);
                grip = held == null ? null : WeaponGrips.Of(held);
                if (grip != null) Hold();
                else { SetDisplay(bow, false); SetDisplay(arrow, false); } // taken off with the string drawn: only a held weapon moves them
                pose = -1;
            }
            SetDisplay(front, shieldWorn != null || grip != null);
        }

        private static void Put(Image picture, Texture shown)
        {
            if (picture.image != shown) picture.image = shown;
            SetDisplay(picture, shown != null);
        }

        // The weapon turns around the hand, so that point of its picture is where it is moved from.
        private void Hold()
        {
            foreach (var held in new VisualElement[] { weapon, bow })
            {
                Square(held, grip.Size);
                held.style.left = Length.Percent(-grip.Hand.x * grip.Size / Squares * 100);
                held.style.top = Length.Percent(-grip.Hand.y * grip.Size / Squares * 100);
                held.style.transformOrigin = new TransformOrigin(Length.Percent(grip.Hand.x * 100), Length.Percent(grip.Hand.y * 100));
            }
            weapon.style.scale = new Scale(new Vector3(grip.Mirrored ? -1 : 1, 1, 1));
            bow.Take(weapon.image as Texture2D, grip);
            float length = grip.Kind == WeaponKind.Crossbow ? BoltLong : ArrowLong;
            arrow.style.width = Length.Percent(length / Squares * 100);
            arrow.style.height = Length.Percent(ArrowPicture.High / Squares * 100);
            arrow.Long = length;
        }

        /// <summary>The kind of blow this figure strikes.</summary>
        public WeaponKind Kind => IsPlain ? grip?.Kind ?? WeaponKind.Sword : shape == "ranged" ? WeaponKind.Bow : shape == "magic" ? WeaponKind.Staff : WeaponKind.Sword;

        /// <summary>The picture for the four poses of a block, instead of the usual one.</summary>
        public void ShowGuard(Texture2D[] guard, int which, Color colour, Translate at, Rotate lean, Scale breath)
        {
            pose = -1;
            if (portrait.image != guard[which]) portrait.image = guard[which];
            Tint(colour);
            portrait.style.translate = at;
            portrait.style.rotate = lean;
            portrait.style.scale = breath;
        }

        /// <param name="sway">Turns the weapon a little, in degrees.</param>
        /// <param name="guard">How far the shield is held up, 0 to 1.</param>
        /// <param name="aside">Moves the whole figure, in squares.</param>
        public void Show(in FighterFrame frame, float sway, float guard, Vector2 aside, Color colour, Scale breath)
        {
            if (poses == null) return;
            if (pose != frame.Pose || rear != frame.RearHand) Pose(frame.Pose, frame.RearHand);
            if (portrait.image != poses[pose]) portrait.image = poses[pose];
            Tint(colour);
            float x = aside.x + frame.Step + (!IsPlain && pose == 2 && ThirdPicture.TryGetValue(shape, out float back) ? back : 0);
            portrait.style.translate = new Translate(Length.Percent(x / Squares * 100), Length.Percent(aside.y / Squares * 100));
            portrait.style.rotate = new Rotate(frame.Lean);
            portrait.style.scale = breath;
            if (!IsPlain) return;
            if (shield.image != null) Move(shield, ShieldAt + new Vector2(Leaning[pose] * .5f + 2f * guard, -7f * guard), shieldSize);
            if (grip != null) MoveWeapon(frame, frame.Angle + sway);
        }

        // Things that are moved from their middle; and from the point they were put on.
        private static void Move(VisualElement element, Vector2 to, float size) =>
            element.style.translate = new Translate(Length.Percent((to.x / size - .5f) * 100), Length.Percent((to.y / size - .5f) * 100));
        private static void MoveHeld(VisualElement element, Vector2 to, float size, float turned)
        {
            element.style.translate = new Translate(Length.Percent(to.x / size * 100), Length.Percent(to.y / size * 100));
            element.style.rotate = new Rotate(turned);
        }

        private void MoveWeapon(in FighterFrame frame, float angle)
        {
            Vector2 ahead = new(Mathf.Cos(angle * Mathf.Deg2Rad), -Mathf.Sin(angle * Mathf.Deg2Rad));
            Vector2 hand = rear ? RearFist : Fist[pose], at = hand + ahead * frame.Slide;
            float turned = grip.PaintedAngle - angle;
            bool drawn = grip.HasString && frame.Draw > .001f;
            SetDisplay(weapon, !drawn);
            SetDisplay(bow, drawn);
            MoveHeld(weapon, at, grip.Size, turned);
            if (grip.ForTwoHands && pose != 1)
            {
                // It is too short to come from the body to the front of a crossbow. So it lies along the weapon, and the first hand hides where it is cut.
                PutOtherArm(OtherArmBy(grip.Kind, pose, angle), grip.Kind == WeaponKind.Crossbow ? ArmPointsUp - angle : 0);
            }
            Vector2 tail = Vector2.zero;
            if (grip.HasString)
            {
                Vector2 middle = (grip.StringFrom + grip.StringTo) / 2, back = at + Turn((middle - grip.Hand) * grip.Size, turned);
                tail = Vector2.Lerp(back, RearFist, frame.Draw);
                // The hand comes out from behind the body, takes the string and draws it.
                bool reaches = pose == 0 && frame.Reach > .001f;
                SetDisplay(otherArm, reaches);
                if (reaches) PutOtherArm(tail - Fist[0] - new Vector2(HandComesFrom * (1 - frame.Reach), 0));
            }
            if (drawn)
            {
                bow.Draw(grip.Hand + Turn(tail - at, -turned) / grip.Size);
                MoveHeld(bow, at, grip.Size, turned);
            }
            bool flies = frame.Flight >= 0;
            SetDisplay(arrow, drawn || flies);
            if (drawn) arrow.Put(tail, hand - tail);
            else if (flies)
            {
                Vector2 from = hand + ahead * (grip.Kind == WeaponKind.Crossbow ? 0 : -14), to = new(Reach - arrow.Long, Fist[0].y);
                arrow.Put(Vector2.Lerp(from, to, frame.Flight), to - from);
            }
        }

        /// <summary>How far from the first arm the second one is, on a weapon for two hands.</summary>
        internal static Vector2 OtherArmBy(WeaponKind kind, int pose, float angle)
        {
            Vector2 by = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), -Mathf.Sin(angle * Mathf.Deg2Rad)) * OtherHand(kind);
            if (kind != WeaponKind.Crossbow) by.x = Mathf.Min(by.x, OtherArmAhead[pose]);
            return by;
        }

        /// <summary>Where that arm is cut from the picture.</summary>
        internal static Rect ArmOf(int pose) => Arm[pose];

        // The other arm is the first one once more, moved by so much and turned around its fist.
        private void PutOtherArm(Vector2 by, float turned = 0)
        {
            otherArm.style.translate = new Translate(Length.Percent(by.x / Arm[pose].width * 100), Length.Percent(by.y / Arm[pose].height * 100));
            otherArm.style.rotate = new Rotate(turned);
        }

        // How far from the first hand the second one holds on, along the weapon.
        private static float OtherHand(WeaponKind kind) => kind switch { WeaponKind.Greatsword => -4.6f, WeaponKind.Maul => -8, WeaponKind.Spear => -9, WeaponKind.Staff => -8, _ => 6 };

        private static Vector2 Turn(Vector2 point, float degrees)
        {
            float sin = Mathf.Sin(degrees * Mathf.Deg2Rad), cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
            return new Vector2(point.x * cos - point.y * sin, point.x * sin + point.y * cos);
        }

        private void Pose(int to, bool rearHand)
        {
            pose = to;
            rear = rearHand;
            if (!IsPlain) return;
            foreach (var piece in pieces)
            {
                // A mage's hat sits on the head, a helmet around it.
                bool hat = mage && piece.Slot == EquipmentSlot.Helmet;
                piece.Picture.style.left = Length.Percent((piece.X + (hat ? 1.2f : 0) + Leaning[pose] * piece.LeanPart - piece.Size / 2) / Squares * 100);
                piece.Picture.style.top = Length.Percent((piece.Y - (hat ? 5.5f : 0) - piece.Size / 2) / Squares * 100);
            }
            Cut(front, Front);
            bool holds = grip != null;
            SetDisplay(otherArm, holds && grip.ForTwoHands && pose != 1);
            SetDisplay(arm, holds && !rear);
            // The arm that is drawn back lies over the weapon it holds, or over the end of an arrow.
            SetDisplay(rearArm, holds && (rear || pose == 1 && (grip.Kind is WeaponKind.Bow or WeaponKind.Spear)));
            if (!holds) return;
            Cut(otherArm, Arm[pose]);
            otherArm.style.transformOrigin = new TransformOrigin(Length.Percent((Fist[pose].x - Arm[pose].x) / Arm[pose].width * 100), Length.Percent((Fist[pose].y - Arm[pose].y) / Arm[pose].height * 100));
            Cut(arm, Arm[pose]);
            Cut(rearArm, grip.HasString ? RearHand : RearArm);
        }

        // A part of the picture, exactly over the place it is cut from.
        private void Cut(Image picture, Rect area)
        {
            float pixels = poses[pose].width / Squares;
            picture.image = poses[pose];
            picture.sourceRect = new Rect(area.x * pixels, area.y * pixels, area.width * pixels, area.height * pixels);
            picture.style.left = Length.Percent(area.x / Squares * 100);
            picture.style.top = Length.Percent(area.y / Squares * 100);
            picture.style.width = Length.Percent(area.width / Squares * 100);
            picture.style.height = Length.Percent(area.height / Squares * 100);
        }

        // The arms are cut from the picture, so they need its colour; and a flash takes the armour along.
        private void Tint(Color colour)
        {
            if (tint == colour) return;
            tint = colour;
            portrait.tintColor = colour;
            if (!IsPlain) return;
            foreach (var child in layer.Children())
                if (child is Image picture) picture.tintColor = picture == otherArm ? new Color(colour.r * .8f, colour.g * .8f, colour.b * .8f, colour.a) : colour;
        }
    }

    /// <summary>A bow with its string drawn back: the picture without its own straight string, and two lines to the hand.</summary>
    internal sealed class DrawnBow : VisualElement
    {
        private Texture2D picture;
        private WeaponGrip grip;
        private Vector2 hand;
        private readonly List<Vector2> part = new(), before = new();

        public DrawnBow()
        {
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            style.position = Position.Absolute;
            style.display = DisplayStyle.None;
            generateVisualContent += Paint;
        }

        public void Take(Texture2D shown, WeaponGrip held) { picture = shown; grip = held; }

        /// <param name="to">Where the hand holds the string, on the picture, 0 to 1.</param>
        public void Draw(Vector2 to)
        {
            if ((hand - to).sqrMagnitude < 1e-6f) return;
            hand = to;
            MarkDirtyRepaint();
        }

        private void Paint(MeshGenerationContext context)
        {
            if (picture == null || grip is not { HasString: true }) return;
            Vector2 size = contentRect.size, along = grip.StringTo - grip.StringFrom;
            float length = along.magnitude;
            along /= length;
            Vector2 inward = new(-along.y, along.x);
            if (Vector2.Dot(grip.Hand - grip.StringFrom, inward) < 0) inward = -inward;
            float edge = Vector2.Dot(grip.StringFrom, inward) + grip.StringHalf, from = Vector2.Dot(grip.StringFrom, along);
            // The whole picture but for the strip with the string: what lies on the bow's side of it, and what lies past its two ends.
            Fill(context, size, (inward, edge));
            Fill(context, size, (-inward, -edge), (-along, -from));
            Fill(context, size, (-inward, -edge), (along, from + length));
            var painter = context.painter2D;
            painter.strokeColor = grip.StringColor;
            painter.lineWidth = Mathf.Max(1.2f, grip.StringHalf * .8f * size.x);
            painter.BeginPath();
            painter.MoveTo(grip.StringFrom * size);
            painter.LineTo(hand * size);
            painter.LineTo(grip.StringTo * size);
            painter.Stroke();
        }

        // The part of the picture on the far side of all these lines (a direction, and how far along it the line runs).
        private void Fill(MeshGenerationContext context, Vector2 size, params (Vector2 side, float edge)[] lines)
        {
            part.Clear();
            part.Add(Vector2.zero); part.Add(Vector2.right); part.Add(Vector2.one); part.Add(Vector2.up);
            foreach (var (side, edge) in lines)
            {
                before.Clear();
                before.AddRange(part);
                part.Clear();
                for (int i = 0; i < before.Count; i++)
                {
                    Vector2 a = before[i], b = before[(i + 1) % before.Count];
                    float inA = Vector2.Dot(a, side) - edge, inB = Vector2.Dot(b, side) - edge;
                    if (inA >= 0) part.Add(a);
                    if (inA >= 0 != inB >= 0) part.Add(Vector2.Lerp(a, b, inA / (inA - inB)));
                }
            }
            if (part.Count < 3) return;
            var mesh = context.Allocate(part.Count, (part.Count - 2) * 3, picture);
            foreach (var point in part)
                mesh.SetNextVertex(new Vertex { position = new Vector3(point.x * size.x, point.y * size.y, Vertex.nearZ), uv = new Vector2(point.x, 1 - point.y), tint = Color.white });
            for (int i = 2; i < part.Count; i++) { mesh.SetNextIndex(0); mesh.SetNextIndex((ushort)(i - 1)); mesh.SetNextIndex((ushort)i); }
        }
    }

    /// <summary>One arrow or bolt: the item pictures show whole bundles, so this one is drawn with a few lines.</summary>
    internal sealed class ArrowPicture : VisualElement
    {
        /// <summary>Its height in squares of the figure.</summary>
        public const float High = 4f;
        private static readonly Color Edge = new Color32(30, 18, 12, 255), Wood = new Color32(176, 124, 70, 255), Iron = new Color32(205, 210, 220, 255), Feather = new Color32(228, 214, 190, 255);
        private float longest = 25;

        /// <summary>Its length in squares of the figure.</summary>
        public float Long { get => longest; set { if (longest == value) return; longest = value; MarkDirtyRepaint(); } }

        public ArrowPicture()
        {
            name = "arrow";
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            style.position = Position.Absolute;
            style.left = style.top = 0;
            style.display = DisplayStyle.None;
            style.transformOrigin = new TransformOrigin(0, Length.Percent(50));
            generateVisualContent += Paint;
        }

        /// <param name="tail">Where its end is, in squares of the figure.</param>
        public void Put(Vector2 tail, Vector2 direction)
        {
            style.translate = new Translate(Length.Percent(tail.x / longest * 100), Length.Percent((tail.y / High - .5f) * 100));
            style.rotate = new Rotate(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        private void Paint(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            float unit = contentRect.height / High, middle = High / 2;
            void Line(Color colour, float thick, float x1, float y1, float x2, float y2)
            {
                painter.strokeColor = colour;
                painter.lineWidth = thick * unit;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x1, middle + y1) * unit);
                painter.LineTo(new Vector2(x2, middle + y2) * unit);
                painter.Stroke();
            }
            void Head(Color colour, float grown)
            {
                painter.fillColor = colour;
                painter.BeginPath();
                painter.MoveTo(new Vector2(longest + grown * .2f, middle) * unit);
                painter.LineTo(new Vector2(longest - 3.2f - grown, middle - 1.1f - grown) * unit);
                painter.LineTo(new Vector2(longest - 3.2f - grown, middle + 1.1f + grown) * unit);
                painter.ClosePath();
                painter.Fill();
            }
            Line(Edge, 1.3f, .4f, 0, longest - 3, 0);
            for (float x = 1.4f; x < 4; x += .9f)
            {
                Line(Feather, .5f, x, 0, x - 1.2f, -1.5f);
                Line(Feather, .5f, x, 0, x - 1.2f, 1.5f);
            }
            Line(Wood, .6f, .6f, 0, longest - 3, 0);
            Head(Edge, .5f);
            Head(Iron, 0);
        }
    }
}
