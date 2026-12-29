using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>When the potion in the slot runs out the fight goes on with the other kinds. And how many to buy for 10 hours.</summary>
    public class OtherPotionTests
    {
        private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        private const string Large = "large_health_potion", Medium = "medium_health_potion", Tiny = "tiny_health_potion", Grand = "grand_health_potion", Royal = "royal_health_potion";
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static IEnumerable<string> DungeonIds => Database().Dungeons.Select(d => d.Id);
        private SkillDatabase database;

        [SetUp]
        public void SetUp() => database = Database();

        /// <summary>A fighter in crafted gear with this potion in the slot and only the potions named in the bank.</summary>
        private GameSession Fighter(int level, string worn, params (string id, long count)[] potions)
        {
            var session = RaidSimulation.Crafted(database, level, 0);
            session.Skills.SetXp("alchemy", XpTable.XpForLevel(99)); // the shop sells them every kind
            session.Inventory.Set(worn, 1);
            Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(worn), session.Inventory));
            session.Inventory.Set(worn, 0);
            foreach (var (id, count) in potions) session.Inventory.Set(id, count);
            return session;
        }

        // The hardest enemy the player may fight, with every land open.
        private void Fight(GameSession session, int level)
        {
            foreach (var enemyId in database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)) session.Combat.Records[enemyId] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Note("summit_map");
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(p => Math.Max(p.a.RequiredLevel, p.e.Level) <= level).OrderByDescending(p => p.e.Level).First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
        }

        private static string[] Order(GameSession session) => session.Combat.PotionsInOrder().Select(p => p.potion.Id).ToArray();

        [Test]
        public void WeakerOnesComeFirstThenStrongerOnes()
        {
            var session = Fighter(99, Large, (Large, 5), (Medium, 5), (Tiny, 5), (Grand, 5), (Royal, 5));
            CollectionAssert.AreEqual(new[] { Large, Medium, Tiny, Grand, Royal }, Order(session), "without an enemy every kind is strong enough");
            Assert.AreEqual(Large, session.Combat.NextPotion.Id);
            session.Inventory.Set(Large, 0);
            Assert.AreEqual(Medium, session.Combat.NextPotion.Id);
        }

        [Test]
        public void AKindTooWeakForTheEnemyComesLast()
        {
            var session = Fighter(75, Grand, (Tiny, 500), (Royal, 5));
            Fight(session, 75);
            CollectionAssert.AreEqual(new[] { Royal, Tiny }, Order(session));
        }

        /// <summary>No potion helps against crushing blows, so they must not make the player drink the dearest kind first.</summary>
        [Test]
        public void WhereACrushingBlowCanLandTheOrderStaysTheSame()
        {
            var session = Fighter(75, Grand, (Large, 50), (Royal, 50), ("divine_health_potion", 50));
            Fight(session, 75);
            var before = Order(session);
            Assert.AreNotEqual("divine_health_potion", before[0]);
            foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs }) session.Equipment.Unequip("melee", slot, session.Inventory);
            Assert.IsTrue(session.Combat.CanBeCrushedHere);
            Assert.AreNotEqual("divine_health_potion", session.Combat.NextPotion.Id);
        }

        [Test]
        public void LockedOnesFishAndTheSwitchAreRespected()
        {
            var session = Fighter(60, Large, (Medium, 5), ("cooked_tuna", 50));
            CollectionAssert.AreEqual(new[] { Medium }, Order(session), "fish is for cooking");
            session.Combat.UseOtherPotions(false);
            Assert.IsNull(session.Combat.NextPotion);
            Assert.IsTrue(session.Combat.KeepsOtherPotions);
            Assert.IsTrue(FallAdvice.NoPotions(session));
            session.Combat.UseOtherPotions(true);
            Assert.IsFalse(FallAdvice.NoPotions(session));
            session.Inventory.Marks.SetLocked(Medium, true);
            Assert.IsNull(session.Combat.NextPotion);
            session.Inventory.Marks.SetLocked(Medium, false);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            Assert.IsNull(session.Combat.NextPotion, "an empty slot means no potions at all");
        }

        /// <summary>
        /// The bank is full of potions, but none is ready: the slot is empty, or the kind in it is used up and the others are kept or locked.
        /// Nobody is sent to the Shop then, for buying more changes nothing.
        /// </summary>
        [Test]
        public void WithPotionsInTheBankNobodyIsSentToBuyMore([Values("slot empty", "kept", "locked", "none")] string why)
        {
            var session = Fighter(60, Large, (Medium, why == "none" ? 0 : 500));
            var troll = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "cave_troll");
            if (why == "slot empty") session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            else if (why == "kept") session.Combat.UseOtherPotions(false);
            else if (why == "locked") session.Inventory.Marks.SetLocked(Medium, true);
            Assert.IsTrue(FallAdvice.NoPotions(session));
            session.Stats.Add(GameStats.Deaths, FallAdvice.FromFall);
            var step = NextSteps.For(session, database).Single(s => s.Id == "potions");
            string advice = string.Join(" ", FallAdvice.For(session, database, "melee", troll)), said = Beaten(session, why == "slot empty" ? null : Large);
            if (why == "none")
            {
                Assert.AreEqual((SearchGroup.Shop, "Get health potions"), (step.Link.Group, step.Title));
                StringAssert.Contains("You have no health potions left. The Shop sells them.", advice);
                StringAssert.Contains("beat you: you have no health potions left.", said);
                return;
            }
            const string ready = "You have no potion ready. Put one in the potion slot on the Combat page.";
            Assert.AreEqual((SearchGroup.Skills, ready), (step.Link.Group, step.Detail));
            StringAssert.Contains(ready, advice);
            StringAssert.DoesNotContain("Shop", step.Title + step.Detail + advice);
            StringAssert.Contains(why == "slot empty" ? "beat you: your potion slot was empty." : "beat you: your Large Health Potions were used up. You keep your other health potions out of fights.", said);
        }

        // The sentence of the welcome window for a night that ended with a fall.
        private string Beaten(GameSession session, string worn)
        {
            var report = new OfflineReport { TimeAway = TimeSpan.FromHours(2), TimeApplied = TimeSpan.FromHours(2) };
            report.Fight = new CombatAwayReport { Style = "melee", Location = "Goblin Forest", EnemyName = "Goblin Chief", Kills = 5, Stop = CombatAwayStop.Defeated, SecondsFought = 600, WornPotion = worn == null ? null : database.FindItem(worn) };
            var facts = new WelcomeStory.Facts { NoPotions = FallAdvice.NoPotions(session), KeepsOtherPotions = session.Combat.KeepsOtherPotions };
            return string.Join(" ", WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem), facts).Sentences);
        }

        [Test]
        public void TheForecastCountsThem()
        {
            var session = Fighter(75, Grand, (Grand, 20));
            Fight(session, 75);
            double alone = session.Combat.EstimatedSecondsToFall;
            session.Inventory.Set(Royal, 200);
            double more = session.Combat.EstimatedSecondsToFall;
            Assert.Greater(more, alone * 2);
            session.Combat.UseOtherPotions(false);
            Assert.AreEqual(alone, session.Combat.EstimatedSecondsToFall, alone * .01);
        }

        [Test]
        public void ANightGoesOnWithTheOtherKindsAndTheWelcomeTextSaysSo([Values(false, true)] bool others)
        {
            var session = Fighter(75, Grand, (Grand, 30), (Royal, 100_000));
            session.Combat.UseOtherPotions(others);
            Fight(session, 75);
            UnityEngine.Random.InitState(3);
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(10));
            Assert.AreEqual(30, report.Fight.PotionsUsed.Single(p => p.item.Id == Grand).quantity);
            var story = WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem),
                new WelcomeStory.Facts { NoPotions = FallAdvice.NoPotions(session), KeepsOtherPotions = session.Combat.KeepsOtherPotions });
            string text = string.Join(" ", story.Sentences);
            if (others)
            {
                Assert.AreEqual(CombatAwayStop.StillFighting, report.Fight.Stop);
                Assert.IsTrue(report.Fight.DrankOthers);
                Assert.AreEqual(100_000 - session.Inventory.Count(Royal), report.Fight.PotionsUsed.Single(p => p.item.Id == Royal).quantity);
                StringAssert.Contains("Your Grand Health Potions were used up, so you're drinking your other health potions now.", text);
            }
            else
            {
                Assert.AreEqual(CombatAwayStop.Defeated, report.Fight.Stop);
                Assert.IsFalse(report.Fight.DrankOthers);
                StringAssert.Contains("You keep your other health potions out of fights.", text);
            }
        }

        [Test] public void ARunWithJustEnoughOfAllKindsIsNeverLost() => Cases.Run(this);
        private void ARunWithJustEnoughOfAllKindsIsNeverLost([ValueSource(nameof(DungeonIds))] string id, [Values("melee", "ranged", "magic")] string style)
        {
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            var kinds = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).OrderBy(i => i.HealingAmount).ToList();
            var worn = database.Get("alchemy").Actions.Where(a => kinds.Contains(a.Item) && a.RequiredLevel <= dungeon.RecommendedLevel).Select(a => a.Item).OrderByDescending(i => i.HealingAmount).First();
            GameSession Player(long held, long eachOther)
            {
                var session = Fighter(Math.Max(1, dungeon.RecommendedLevel), worn.Id);
                foreach (var kind in kinds) session.Inventory.Set(kind.Id, kind == worn ? held : eachOther);
                DungeonSimulation.Open(session, id);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
                return session;
            }
            int need = Player(1000, 0).Combat.NeedOf(dungeon).Potions;
            for (int seed = 0; seed < 4; seed++) // with and without some of the worn kind, in short and in long steps
            {
                // A few of the worn kind, and as many of every other as just makes the run safe.
                long held = seed % 2 == 0 ? 0 : need / 3, other = 0;
                var probe = Player(held, 1000);
                bool help = probe.Combat.PotionsFor(dungeon) > held;
                if (!help) held = need; // every other kind is too weak there, so the worn one has to do it all
                foreach (var kind in kinds) probe.Inventory.Set(kind.Id, kind == worn ? held : 0);
                while (help && probe.Combat.PotionsFor(dungeon) < need)
                {
                    other++;
                    foreach (var kind in kinds) if (kind != worn) probe.Inventory.Set(kind.Id, other);
                }
                var session = Player(held, other);
                if (seed == 0) Assert.IsTrue(session.Combat.HasEnoughForARun(dungeon)); // it tries hundreds of runs out
                UnityEngine.Random.InitState(seed);
                float step = seed < 2 ? CombatManager.AwayStepSeconds : .25f;
                for (double t = 0; session.Combat.IsActive && t < 7200; t += step) session.Combat.Tick(step);
                Assert.AreEqual(1, session.Combat.DefeatedCount(id), $"seed {seed}: {held} of {need} worn and {other} of each other kind: {session.Combat.LastMessage}");
            }
        }

        [Test]
        public void TheSwitchAndTheLastFightAreKeptAndOldSavesHaveItOn()
        {
            var session = Fighter(60, Large, (Medium, 5));
            Fight(session, 60);
            string enemy = session.Combat.LastFightName;
            session.Combat.Stop();
            session.Combat.UseOtherPotions(false);
            string json = JsonUtility.ToJson(session.ToSaveData(T0));
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json), database);
            Assert.IsFalse(loaded.Combat.OtherPotions);
            Assert.AreEqual(enemy, loaded.Combat.LastFightName);
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json.Replace("onlyWornPotion", "x1").Replace("lastFight", "x2")), database);
            Assert.IsTrue(old.Combat.OtherPotions);
            Assert.IsNull(old.Combat.LastFightName);
        }

        // ---- Enough for 10 hours ----

        private List<ShopOffer> Sold => ShopCatalog.GetOffers(database).Where(o => o.Category == ShopCatalog.PotionsCategory).ToList();

        [Test]
        public void TenHoursOfPotionsLastTenHours()
        {
            foreach (int level in new[] { 40, 45, 50 })
            {
                var session = Fighter(level, Large);
                Fight(session, level);
                session.GiveGold(100_000_000);
                var offer = session.PotionToBuy(Sold);
                Assert.AreEqual(Large, offer.Item.Id);
                var buy = session.PotionsMissing(offer);
                long gold = session.Gold;
                if (buy.Needed > 0)
                {
                    Assert.IsTrue(session.BuyPotions(offer, buy.Packs, out _));
                    Assert.AreEqual(gold - buy.Gold, session.Gold);
                    Assert.GreaterOrEqual(session.Inventory.Count(Large), buy.Needed);
                    Assert.AreEqual(0, session.PotionsMissing(offer).Packs, "nothing is missing any more");
                }
                UnityEngine.Random.InitState(level);
                Assert.AreEqual(CombatAwayStop.StillFighting, session.ApplyOfflineProgress(T0, T0.AddHours(10)).Fight.Stop, $"level {level}, {buy.Needed} potions");
            }
        }

        [Test]
        public void ItNeverCostsMoreThanThereIs()
        {
            var session = Fighter(60, Large);
            Fight(session, 60);
            session.TakeGold(session.Gold);
            var offer = Sold.Single(o => o.Item.Id == Large);
            Assert.AreEqual(0, session.PotionsMissing(offer).Packs);
            Assert.IsFalse(session.BuyPotions(offer, 1, out _));
            session.GiveGold(session.ShopPrice(offer.GoldCost) * 3 + 1);
            var buy = session.PotionsMissing(offer);
            Assert.AreEqual((3, 15L, false), (buy.Packs, buy.Count, buy.IsAll));
            Assert.IsFalse(session.BuyPotions(offer, 4, out _));
            Assert.IsTrue(session.BuyPotions(offer, buy.Packs, out _));
            Assert.AreEqual(1, session.Gold);
        }

        [Test]
        public void TheWornKindStandsFirstOrTheWeakestThatIsStrongEnough()
        {
            var session = Fighter(20, Medium);
            session.GiveGold(100_000);
            Assert.AreEqual(Medium, session.PotionToBuy(Sold).Item.Id);
            Assert.AreEqual(Large, Fighter(90, Grand).PotionToBuy(Sold.Where(o => o.Item.Id == Large).ToList()).Item.Id);
            var high = Fighter(75, Tiny);
            high.GiveGold(100_000);
            Fight(high, 75);
            var sold = Sold.OrderBy(o => o.Item.HealingAmount).ToList();
            int offered = sold.FindIndex(o => o.Item.Id == high.PotionToBuy(Sold).Item.Id);
            Assert.Greater(offered, 0, "tiny ones are too weak there");
            Assert.IsTrue(high.Combat.SuitsLastFight(sold[offered].Item));
            Assert.IsFalse(high.Combat.SuitsLastFight(sold[offered - 1].Item), "nobody has to pay for more than the fight needs");
        }
    }
}
