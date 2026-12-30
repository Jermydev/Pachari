using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// Every weapon and shield is held where its picture shows the handle. The lines of weapon_grips.txt are compared with the
    /// pictures themselves, so a new picture that is painted the other way around is found here, not by a player.
    /// </summary>
    public class WeaponGripTests
    {
        private static readonly string[] Skills = { "melee", "ranged", "magic", "defence" };

        private static List<ItemDefinition> Weapons() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset").AllItems
            .Where(i => i.EquipmentSlot == EquipmentSlot.Tool && Skills.Contains(i.EquipmentSkillId)).ToList();

        [Test]
        public void EveryWeaponAndShieldHasItsLine()
        {
            var weapons = Weapons();
            Assert.Greater(weapons.Count, 130);
            Assert.IsEmpty(weapons.Where(w => w.Icon == null || !WeaponGrips.All.ContainsKey(w.Icon.name)).Select(w => w.Id), "no line in weapon_grips.txt");
            foreach (var weapon in weapons)
            {
                var kind = WeaponGrips.Of(weapon.Icon).Kind;
                Assert.AreEqual(weapon.IsShield, kind == WeaponKind.Shield, weapon.Id);
                if (weapon.IsShield) continue;
                Assert.AreEqual(weapon.IsCrossbow, kind == WeaponKind.Crossbow, weapon.Id);
                Assert.AreEqual(weapon.EquipmentSkillId == "ranged", kind is WeaponKind.Bow or WeaponKind.Crossbow, weapon.Id);
                Assert.AreEqual(weapon.IsWand(), kind == WeaponKind.Wand, weapon.Id);
                Assert.AreEqual(weapon.IsStaff(), kind == WeaponKind.Staff, weapon.Id);
                Assert.AreEqual((weapon.IsGreatsword(), weapon.IsMaul()), (kind == WeaponKind.Greatsword, kind == WeaponKind.Maul), weapon.Id);
            }
        }

        [Test]
        public void TheHandIsAtTheHandleOfEveryWeapon()
        {
            var wrong = Weapons().Where(w => !w.IsShield).Select(w => (w.Id, what: WhatIsWrong(Picture.Of(w), WeaponGrips.Of(w.Icon)))).Where(w => w.what != null).ToList();
            Assert.IsEmpty(wrong);
        }

        // The mistake this is all about: the picture is turned around, and the line is not.
        [Test]
        public void APictureThatIsTurnedAroundIsFound()
        {
            var missed = Weapons().Where(w => !w.IsShield).Where(w => WhatIsWrong(Picture.Of(w).TurnedAround(), WeaponGrips.Of(w.Icon)) == null).Select(w => w.Id).ToList();
            Assert.IsEmpty(missed);
        }

        [Test]
        public void EveryWeaponPointsUpAndAheadInTheRestingHand()
        {
            foreach (var weapon in Weapons().Where(w => !w.IsShield))
            {
                var grip = WeaponGrips.Of(weapon.Icon);
                // As FighterFigure turns it: mirrored first, then turned from the way it is painted to the way it is held.
                float held = FighterMotion.Still(grip.Kind).Angle, turned = (grip.PaintedAngle - held) * Mathf.Deg2Rad;
                Vector2 tip = grip.Tip - grip.Hand;
                if (grip.Mirrored) tip.x = -tip.x;
                var shown = new Vector2(tip.x * Mathf.Cos(turned) - tip.y * Mathf.Sin(turned), tip.x * Mathf.Sin(turned) + tip.y * Mathf.Cos(turned)).normalized;
                Assert.Greater(shown.x, .2f, weapon.Id + " points at the player");
                if (grip.Kind is WeaponKind.Bow or WeaponKind.Crossbow) Assert.Greater(shown.x, .85f, weapon.Id + " does not aim ahead");
                else Assert.Less(shown.y, -.2f, weapon.Id + " hangs down");
            }
        }

        [Test]
        public void ABrokenOrMissingLineGivesTheUsualGrip()
        {
            Assert.IsEmpty(WeaponGrips.Read(null));
            Assert.AreEqual(1, WeaponGrips.Read("# a note\n\nitem_x sword 20 10 20 30 40\r\nitem_y sword").Count);
            Assert.AreEqual(WeaponKind.Sword, WeaponGrips.Of(null).Kind);
        }

        /// <summary>Which pixels of a weapon's picture are painted.</summary>
        private sealed class Picture
        {
            public int Size;
            public List<Vector2> Pixels = new();

            public static Picture Of(ItemDefinition item)
            {
                var texture = new Texture2D(2, 2);
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(item.Icon)));
                var colours = texture.GetPixels32();
                var picture = new Picture { Size = texture.width };
                for (int i = 0; i < colours.Length; i++)
                    if (colours[i].a > 60) picture.Pixels.Add(new Vector2(i % texture.width, texture.height - 1 - i / texture.width));
                Object.DestroyImmediate(texture);
                return picture;
            }

            public Picture TurnedAround() => new() { Size = Size, Pixels = Pixels.Select(p => new Vector2(Size - 1 - p.x, Size - 1 - p.y)).ToList() };
        }

        // Measured along the weapon, from the end behind the hand (0) to the tip (1). Null when all is well.
        private static string WhatIsWrong(Picture picture, WeaponGrip grip)
        {
            Vector2 hand = grip.Hand * picture.Size, way = (grip.Tip - grip.Hand).normalized, across = new(-way.y, way.x);
            if (!picture.Pixels.Any(p => (p - hand).sqrMagnitude < 9)) return "the hand holds nothing";
            var points = picture.Pixels.Select(p => new Vector2(Vector2.Dot(p - hand, way), Vector2.Dot(p - hand, across))).ToList();
            float back = points.Min(p => p.x), front = points.Max(p => p.x), length = front - back, behind = -back / length;
            float ahead = points.Count(p => p.x > back + length / 2) / (float)points.Count;
            if (Mathf.Abs(ahead * 100 - grip.Share) > 1.5f) return $"the picture is not the one this line was written for ({ahead * 100:0.0} instead of {grip.Share:0.0})";
            if (grip.Kind == WeaponKind.Bow)
            {
                if (points.Average(p => p.x) >= 0) return "the bow's belly is on the wrong side";
                for (int i = 0; i <= 8; i++)
                {
                    Vector2 onString = Vector2.Lerp(grip.StringFrom, grip.StringTo, i / 8f) * picture.Size;
                    if (Vector2.Dot(onString - hand, way) >= 0) return "the string is on the wrong side";
                    if (!picture.Pixels.Any(p => (p - onString).sqrMagnitude < 25)) return "there is no string";
                }
                // Nothing of a bow is behind its string, but for the curled tips.
                Vector2 from = grip.StringFrom * picture.Size, along = (grip.StringTo - grip.StringFrom).normalized, inward = new(-along.y, along.x);
                if (Vector2.Dot(hand - from, inward) < 0) inward = -inward;
                return picture.Pixels.Count(p => Vector2.Dot(p - from, inward) < -9) < points.Count * .08f ? null : "the bow is behind its string";
            }
            float Wide(float from, float to)
            {
                var part = points.Where(p => p.x >= back + from * length && p.x <= back + to * length).Select(p => p.y).ToList();
                return part.Count == 0 ? 0 : part.Max() - part.Min();
            }
            float widest = Enumerable.Range(0, 50).Select(i => (i + .5f) / 50).OrderByDescending(at => Wide(at - .01f, at + .01f)).First();
            float nearEnd = Wide(0, .05f), farEnd = Wide(.95f, 1);
            bool even = Mathf.Abs(grip.Share - 50) <= .75f; // two halves that weigh the same do not tell a picture that was turned around
            switch (grip.Kind)
            {
                case WeaponKind.Crossbow: return (ahead > .5f || widest > .55f) && widest > behind ? null : "the bow of the crossbow is behind the hand";
                case WeaponKind.Staff: return behind < .5f && ahead > .55f ? null : "the head of the staff is not ahead";
                case WeaponKind.Spear: return behind < .5f && (farEnd < nearEnd || ahead > .6f) ? null : "the point of the spear is not ahead"; // a fork has two points
                case WeaponKind.Wand:
                    // Then the widest place does: it is the head.
                    return behind < .25f && (!even || widest > .5f) ? null : "the wand is held at the wrong end";
                default:
                    if (behind > .3f) return "the hand is too far from the end of the handle";
                    if (widest <= behind) return "the guard or the head is behind the hand";
                    // A blade ends in a point and a handle does not, but a broad blade may end as wide as a small pommel: then its guard is nearer to the hand
                    // than to the tip. An axe or a cleaver is heavy at the far end. A star is the same on all sides.
                    bool blade = farEnd <= nearEnd * 1.2f && !even, guard = widest < .5f, heavy = ahead > .6f && widest > .7f, star = Wide(widest - .01f, widest + .01f) > length * .7f;
                    return blade || guard || heavy || star ? null : "the blade is in the hand";
            }
        }
    }
}
