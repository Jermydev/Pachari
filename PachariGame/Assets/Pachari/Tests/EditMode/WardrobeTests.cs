using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Outfits and dyes: bought for gold, free to change, looks only. That campmates see them is in CampTests.</summary>
    public class WardrobeTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void ThereAreFifteenOutfitsAndFifteenDyesFromAThousandToAHundredMillion()
        {
            foreach (bool dyes in new[] { false, true })
            {
                var items = Wardrobe.Items.Where(i => i.IsDye == dyes).ToList();
                Assert.AreEqual(15, items.Count);
                Assert.AreEqual(1_000, items[0].GoldCost);
                CollectionAssert.IsOrdered(items.Select(i => i.GoldCost));
                Assert.Greater(items[11].GoldCost, 3_000_000);
                Assert.AreEqual(dyes ? 60_000_000 : 100_000_000, items[14].GoldCost);
            }
            Assert.AreEqual(30, Wardrobe.Items.Select(i => i.Id).Distinct().Count());
            foreach (var outfit in Wardrobe.Items.Where(i => !i.IsDye))
            {
                var picture = LookArt.Outfit(outfit.Id);
                Assert.IsNotNull(picture, outfit.Id + " has a painted picture in Resources/Pachari/Outfits");
                Assert.AreEqual(512, picture.width, outfit.Id);
                for (int character = 0; character < 12; character++)
                    foreach (bool behind in new[] { false, true })
                        Assert.Greater(LookArt.FitOf(outfit.Id, character, behind).Area.width, 0f, outfit.Id);
            }
        }

        [Test]
        public void BuyingTakesTheGoldOnceAndChangingIsFreeAndKept()
        {
            var session = GameSession.CreateNew(0, "t", DateTime.UtcNow, database);
            session.AddTestGold(4_500);
            Assert.IsFalse(session.Wardrobe.Wear("straw_hat"), "not bought yet");
            Assert.IsTrue(session.BuyLook("straw_hat"));
            Assert.IsTrue(session.BuyLook("rust"));
            Assert.AreEqual(1_000, session.Gold);
            Assert.AreEqual("straw_hat:rust", session.Wardrobe.Look, "a bought look is put on");
            Assert.IsFalse(session.BuyLook("straw_hat"), "owned already");
            Assert.IsFalse(session.BuyLook("flower_crown"), "too dear");
            Assert.AreEqual(1_000, session.Gold);
            Assert.IsTrue(session.Wardrobe.TakeOff("straw_hat"));
            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(":rust", loaded.Wardrobe.Look);
            Assert.IsTrue(loaded.Wardrobe.Wear("straw_hat"));
            Assert.AreEqual(1_000, loaded.Gold);
        }

        [Test]
        public void OldAndDamagedSavesLoadWithWhatIsReallyOwned()
        {
            var data = GameSession.CreateNew(0, "t", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.ownedLooks = null; data.wornOutfit = "golden_crown"; data.wornDye = null;
            Assert.AreEqual("", GameSession.FromSave(0, data, database).Wardrobe.Look, "nothing owned, nothing worn");
            data.ownedLooks = new() { "moss", "gone_item" }; data.wornOutfit = "moss"; data.wornDye = "moss";
            Assert.AreEqual(":moss", GameSession.FromSave(0, data, database).Wardrobe.Look, "a dye is never worn as an outfit");
        }

        [Test]
        public void AnUnknownLookFromACampmateIsLeftOut()
        {
            Assert.IsNull(Wardrobe.Parse("what is this").outfit);
            Assert.IsNull(Wardrobe.Parse(null).dye);
            var (outfit, dye) = Wardrobe.Parse("from_the_future:moss");
            Assert.IsNull(outfit);
            Assert.AreEqual("moss", dye.Id);
            Assert.IsNull(Wardrobe.Parse("moss:straw_hat").outfit);
        }
    }
}
