using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The painted signs: everything that should show one has its own, and none lies in the game that nothing shows.</summary>
    public class SignTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static readonly CombatDamageType[] Kinds = DamageTypes.Hits.Concat(DamageTypes.Elements).ToArray();

        [Test]
        public void AnUpgradeInTheShopShowsTheIconOfItsSkill()
        {
            var signs = new Dictionary<Texture2D, string>();
            foreach (var upgrade in ToolUpgrades.All(Database))
            {
                var sign = Signs.Of(upgrade, Database);
                Assert.IsNotNull(sign, upgrade.Id);
                if (!upgrade.IsBankSpace && Database.Get(upgrade.SkillId) is { } skill) Assert.AreSame(skill.Icon, sign, upgrade.Id);
                if (upgrade.IsBankSpace || Database.Get(upgrade.SkillId) != null) continue;
                string line = upgrade.Id.Substring(0, upgrade.Id.LastIndexOf('.'));
                if (signs.TryGetValue(sign, out string other)) Assert.AreEqual(other, line, "two lines with one sign");
                signs[sign] = line;
            }
            Assert.AreEqual(5, signs.Count);
        }

        [Test]
        public void EveryAchievementHasAPicture()
        {
            foreach (var achievement in AchievementCatalog.All) Assert.IsNotNull(MainScreenController.PictureOf(achievement), achievement.Id);
            var painted = AchievementCatalog.All.Select(Signs.Of).Where(s => s != null).ToList();
            Assert.AreEqual(AchievementCatalog.All.Count - 2, painted.Count, "all but the story pages and the treasure map");
            Assert.AreEqual(painted.Count, painted.Distinct().Count(), "each its own");
        }

        [Test]
        public void KindsOfDamagePointsAndStancesHaveTheirSigns()
        {
            foreach (var kind in DamageTypes.Hits)
            {
                Assert.IsNotNull(Signs.Of(kind), kind.ToString());
                Assert.IsNotNull(Signs.Points(kind), kind.ToString());
            }
            Assert.IsNotNull(Signs.AnyMagic);
            foreach (string style in RaidFighter.Styles)
            {
                Assert.IsNotNull(Signs.Of(style, Stance.Attack), style);
                Assert.IsNotNull(Signs.Of(style, Stance.Guard), style);
                Assert.IsNull(Signs.Of(style, Stance.HeavyBlows), "the owner wants none for heavy blows");
            }
        }

        [Test]
        public void TheSixElementsHaveTheirSigns()
        {
            Assert.AreEqual(6, DamageTypes.Elements.Count);
            foreach (var kind in DamageTypes.Elements) Assert.IsNotNull(Signs.Of(kind), kind.ToString());
        }

        [Test]
        public void MovesAndRulesOfBossesHaveTheirSigns()
        {
            foreach (MoveKind move in Enum.GetValues(typeof(MoveKind))) Assert.IsNotNull(Signs.Of(move), move.ToString());
            CollectionAssert.AreEquivalent(new[] { "eclipse_queen", "hollow_sovereign" }, BossRules.Every.Where(r => Signs.Of(r) == null).Select(r => r.BossId), "only these two wait for theirs");
            Assert.IsNotNull(Signs.Of(Contracts.Find(Contracts.SecondSet)));
            Assert.IsNull(Signs.Of(Contracts.Find("golden_eye_1")), "the owner keeps the golden enemy");
        }

        [Test]
        public void EveryBonusOfMasteryHasItsPaintedSignAndSoHasAnOpenChoice()
        {
            Assert.IsNotNull(MasterySigns.YourChoice);
            foreach (var skill in Database.Skills)
                foreach (var option in MasteryChoiceCatalog.ForSkill(skill.Id).SelectMany(c => new[] { c.First, c.Second }))
                    StringAssert.StartsWith("Assets/Pachari/Resources/Pachari/Mastery/", AssetDatabase.GetAssetPath(MasterySigns.Of(option, skill.Id, Database)), option.Name);
        }

        [Test]
        public void ASignOnAButtonIsNoChildSoItsWordsAreStillMeasured()
        {
            var button = new Button { text = "Sold lately" };
            Signs.PutOn(button, null);
            Assert.IsFalse(button.ClassListContains("button--signed"));
            Signs.PutOn(button, Signs.Of("sold_lately"));
            Signs.PutOn(button, Signs.Of("menu_bonuses"));
            Assert.AreSame(Signs.Of("menu_bonuses"), Signs.On(button));
            Assert.IsTrue(button.ClassListContains("button--signed"));
            Assert.AreEqual(0, button.childCount);
            Signs.PutOn(button, null);
            Assert.IsNull(Signs.On(button));
            Assert.IsFalse(button.ClassListContains("button--signed"));
        }

        /// <summary>Drawn at 60 or less, so 128 is sharp on a 4K screen. A sign that nothing shows only makes the game larger.</summary>
        [Test]
        public void EverySignIsShownSomewhereAndNoneIsLargerThanNeeded()
        {
            var used = new HashSet<string>(ToolUpgrades.All(Database).Select(u => Signs.Of(u, Database)).Concat(AchievementCatalog.All.Select(Signs.Of)).Concat(Kinds.Select(Signs.Of))
                .Concat(DamageTypes.Hits.Select(Signs.Points)).Concat(RaidFighter.Styles.SelectMany(s => new[] { Signs.Of(s, Stance.Attack), Signs.Of(s, Stance.Guard) }))
                .Concat(Enum.GetValues(typeof(MoveKind)).Cast<MoveKind>().Select(Signs.Of)).Concat(BossRules.Every.Select(Signs.Of))
                .Concat(new[] { Signs.Of(Contracts.Find(Contracts.SecondSet)), Signs.DailyBounty, Signs.NotFoundYet }).Append(Signs.AnyMagic).Where(s => s != null).Select(s => s.name));
            foreach (string picture in TitleCatalog.For(Database).All.Select(t => t.Picture).Concat(HelpBook.Pages.SelectMany(p => p.Cards).SelectMany(c => c.Pictures)))
                if (picture.StartsWith("sign:"))
                {
                    Assert.IsNotNull(Signs.Of(picture.Substring(5)), picture);
                    used.Add(picture.Substring(5));
                }
            used.UnionWith(new[] { "menu_you", "menu_titles", "menu_statistics", "menu_notifications", "menu_music", "menu_settings", "menu_profiles", "menu_bonuses", "menu_stop_after", "sold_lately" });
            foreach (var sign in Resources.LoadAll<Texture2D>("Pachari/Signs"))
            {
                Assert.IsTrue(used.Contains(sign.name), sign.name + " is shown nowhere");
                Assert.AreEqual((128, 128, FilterMode.Bilinear), (sign.width, sign.height, sign.filterMode), sign.name);
                Assert.Greater(sign.mipmapCount, 1, sign.name);
            }
        }
    }
}
