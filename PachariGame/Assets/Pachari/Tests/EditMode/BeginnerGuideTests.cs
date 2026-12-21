using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The beginner tips: new profiles only, one at a time, skippable, remembered and restartable.</summary>
    public class BeginnerGuideTests
    {
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void ANewProfileStartsOnTheFirstTipAndAnOlderOneHasNone()
        {
            var session = GameSession.CreateNew(0, "New", T0, Database);
            Assert.IsTrue(session.Guide.Active);
            Assert.AreEqual(0, session.Guide.Step);

            var old = session.ToSaveData(T0);
            old.guideOn = false; // what a save from before the tips holds
            old.guideStep = 0;
            Assert.IsFalse(GameSession.FromSave(0, old, Database).Guide.Active);
        }

        [Test]
        public void ThereAreTenShortTipsInPlainWords()
        {
            Assert.AreEqual(10, BeginnerGuide.Tips.Length);
            foreach (var tip in BeginnerGuide.Tips)
            {
                Assert.LessOrEqual(tip.Text.Split('.').Count(s => s.Trim().Length > 0), 2, tip.Id + " is one or two sentences");
                Assert.LessOrEqual(tip.Text.Length, 100, tip.Id);
                StringAssert.DoesNotContain("—", tip.Text);
                StringAssert.DoesNotContain("–", tip.Text);
                StringAssert.DoesNotContain(" - ", tip.Text);
            }
        }

        [Test]
        public void SellingComesRightAfterTheBankAndTheWeaponRightBeforeTheFirstFight()
        {
            var ids = BeginnerGuide.Tips.Select(t => t.Id).ToList();
            Assert.AreEqual(ids.IndexOf("bank") + 1, ids.IndexOf("sell"));
            Assert.AreEqual(ids.IndexOf("weapon") + 1, ids.IndexOf("fight"));
            Assert.AreEqual(ids.IndexOf("fight") + 1, ids.IndexOf("gear"), "armour comes after it");
            StringAssert.Contains("Sell automatically", BeginnerGuide.Tips.Single(t => t.Id == "sell").Text, "the button has that name");
        }

        [Test]
        public void EachTipFollowsTheLastAndTheGuideEndsAfterTheLast()
        {
            var guide = new BeginnerGuide();
            guide.Start();
            for (int i = 0; i < BeginnerGuide.Tips.Length; i++)
            {
                Assert.AreEqual(BeginnerGuide.Tips[i], guide.Current);
                guide.Advance();
            }
            Assert.IsFalse(guide.Active);
            Assert.IsNull(guide.Current);
        }

        [Test]
        public void TheCountGoesFromOneToTheNumberOfTips()
        {
            var guide = new BeginnerGuide();
            guide.Start();
            for (int i = 1; i <= BeginnerGuide.Tips.Length; i++)
            {
                Assert.AreEqual($"Tip {i} of {BeginnerGuide.Tips.Length}", guide.CountText);
                guide.Advance();
            }
        }

        [Test]
        public void NoHelpWindowOpensByItselfWhileThereAreTips()
        {
            var guide = new BeginnerGuide();
            Assert.IsFalse(guide.HoldsHelpBack, "an older profile");
            guide.Start();
            Assert.IsTrue(guide.HoldsHelpBack);
            guide.Skip();
            Assert.IsFalse(guide.HoldsHelpBack, "skipped");
        }

        // The tips changed their order: an older save has only the number of the old list.
        [TestCase(0, "tree")]
        [TestCase(1, "tree")]
        [TestCase(2, "bank")]
        [TestCase(4, "quest")]
        [TestCase(5, "weapon")]
        [TestCase(6, "weapon")]
        [TestCase(7, "gear")]
        [TestCase(9, "away")]
        public void ASaveWithTheOldTipsGoesOnAtTheRightOne(int oldStep, string tip)
        {
            var save = GameSession.CreateNew(0, "Old tips", T0, Database).ToSaveData(T0);
            save.guideStep = oldStep;
            save.guideTip = null;
            Assert.AreEqual(tip, GameSession.FromSave(0, save, Database).Guide.Current.Id);
            save.guideStep = 10; // done with all of them
            Assert.IsNull(GameSession.FromSave(0, save, Database).Guide.Current);
        }

        [Test]
        public void SkippingStopsTheTipsAndSettingsCanStartThemAgain()
        {
            var guide = new BeginnerGuide();
            guide.Start();
            guide.Advance();
            guide.Advance();
            guide.Skip();
            Assert.IsNull(guide.Current);
            guide.Start();
            Assert.AreEqual(0, guide.Step);
            Assert.IsNotNull(guide.Current);
        }

        [Test]
        public void WhereThePlayerIsUpToIsSavedWithTheProfile()
        {
            var session = GameSession.CreateNew(0, "Save", T0, Database);
            session.Guide.Advance();
            session.Guide.Advance();
            session.Guide.Advance();
            var loaded = GameSession.FromSave(0, session.ToSaveData(T0), Database);
            Assert.IsTrue(loaded.Guide.Active);
            Assert.AreEqual(3, loaded.Guide.Step);

            session.Guide.Skip();
            Assert.IsFalse(GameSession.FromSave(0, session.ToSaveData(T0), Database).Guide.Active, "a skip is remembered");
        }
    }
}
