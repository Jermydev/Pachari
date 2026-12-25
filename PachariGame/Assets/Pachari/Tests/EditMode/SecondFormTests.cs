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
    /// <summary>Veyra changes at half of her health: once, in every way to fight her, and without a single number of the fight being another.</summary>
    public class SecondFormTests
    {
        private const string Veyra = "hollow_sovereign", Quest = "quest.act4.hollow-throne";
        private SkillDatabase database;
        private DungeonDefinition throne;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            throne = database.Dungeons.Single(d => d.Id == "hollow_throne");
        }

        private CombatEnemyDefinition Boss => throne.Waves[^1].Enemy;

        private GameSession Fighter(string style = "melee", int level = 95)
        {
            var session = RaidSimulation.Crafted(database, level, 5000);
            DungeonSimulation.Open(session, throne.Id);
            Assert.IsTrue(session.Combat.StartDungeon(throne, style), session.Combat.LastMessage);
            return session;
        }

        // Goes on in steps of this many seconds until it is so; false when the fight is over before.
        private static bool Until(CombatManager combat, float step, Func<bool> isSo, double most = 7200)
        {
            for (double t = 0; t < most && combat.IsActive; t += step) { combat.Tick(step); if (isSo()) return true; }
            return false;
        }

        // ---- The same strength ----

        [Test]
        public void EachMoveOfTheSecondFormIsOfTheKindOfTheOneItReplaces()
        {
            var bosses = database.Dungeons.SelectMany(d => d.Waves).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => new DungeonWaveDefinition(e, 1))).Select(w => w.Enemy).ToList();
            var names = BossMoves.Bosses.SelectMany(BossMoves.Of).Select(m => m.Name).ToHashSet();
            CollectionAssert.Contains(SecondForms.Bosses, Veyra);
            foreach (string id in SecondForms.Bosses)
            {
                Assert.IsTrue(bosses.Any(b => b.Id == id && b.IsBoss), id);
                var form = SecondForms.Of(id);
                CollectionAssert.AreEqual(BossMoves.Of(id).Select(m => m.Kind), form.Moves.Select(m => m.Kind), "the same kinds in the same order");
                foreach (var move in form.Moves) Assert.IsTrue(names.Add(move.Name), $"{move.Name} is used twice");
                Assert.IsNotNull(form.Picture, id);
                foreach (string text in new[] { form.Name, form.Cry, form.Note }) Assert.IsNotEmpty(text);
            }
            Assert.IsNull(SecondForms.Of("eclipse_queen"));
            Assert.IsNull(SecondForms.Of(null));
        }

        /// <summary>Whenever it changes, each blow comes at the same time and is as hard as if nothing had happened. Only its name is another.</summary>
        [Test]
        public void TheBlowsAreTheSameWithAndWithoutTheChange()
        {
            for (int changeAt = 0; changeAt < 30; changeAt++)
            {
                BossMoveClock one = new(), two = new();
                one.Start(Boss);
                two.Start(Boss);
                for (int blow = 0; blow < 60; blow++)
                {
                    if (blow == changeAt) two.Become(SecondForms.Of(Veyra));
                    foreach (double since in new[] { 0, .7, 1.4 })
                    {
                        var (first, second) = (one.Warning(since, .8), two.Warning(since, .8));
                        Assert.AreEqual((first.seconds, first.worst, first.move?.Kind), (second.seconds, second.worst, second.move?.Kind));
                        if (second.move != null) CollectionAssert.Contains(blow < changeAt ? BossMoves.Of(Veyra) : SecondForms.Of(Veyra).Moves, second.move);
                    }
                    BossBlow a = one.Next(0, .8), b = two.Next(0, .8);
                    Assert.AreEqual((a.Strength, a.Hits, a.Move?.Kind), (b.Strength, b.Hits, b.Move?.Kind), $"blow {blow}, changed at {changeAt}");
                }
            }
        }

        // The whole run, with a pause for the show or without one: what came of it, and how long it took.
        private (string result, double seconds, int changes) Run(string style, float step, float pause)
        {
            var session = Fighter(style);
            var combat = session.Combat;
            int changes = 0;
            combat.FormChanged += _ => { changes++; if (pause > 0) combat.StandStill(pause); };
            UnityEngine.Random.InitState(5);
            double seconds = 0;
            for (; combat.IsActive && seconds < 7200; seconds += step) combat.Tick(step);
            Assert.Greater(combat.DefeatedCount(throne.Id), 0, combat.LastMessage);
            string potions = string.Join(",", session.Inventory.All.Where(i => i.Key.EndsWith("_potion")).OrderBy(i => i.Key, StringComparer.Ordinal).Select(i => $"{i.Key} {i.Value}"));
            return ($"{combat.PlayerHealth} health, {potions}, {combat.DamageTaken} lost, {session.Skills.GetXp(style)} and {session.Skills.GetXp("defence")} XP, {session.Gold} gold", seconds, changes);
        }

        [Test] public void ThePauseOnlyTakesItsOwnTimeAndNothingElseIsDifferent() => Cases.Run(this);
        private void ThePauseOnlyTakesItsOwnTimeAndNothingElseIsDifferent([Values("melee", "ranged", "magic")] string style, [Values(.0625f, .25f, 2f)] float step)
        {
            const float pause = 2; // whole steps, so that every blow falls into the same moment of a step
            var (quiet, quietSeconds, once) = Run(style, step, 0);
            var (shown, shownSeconds, alsoOnce) = Run(style, step, pause);
            Assert.AreEqual((1, 1), (once, alsoOnce), "exactly one change in a run");
            Assert.AreEqual(quiet, shown);
            Assert.AreEqual(quietSeconds + pause, shownSeconds, .001, "the pause and nothing more");
        }

        [Test]
        public void TheMonsterIsPaintedAndSharpWhereverItIsDrawn()
        {
            var picture = SecondForms.Of(Veyra).Picture;
            Assert.AreEqual((1024, 1024, FilterMode.Bilinear), (picture.width, picture.height, picture.filterMode));
            Assert.Greater(picture.mipmapCount, 1, "or it shimmers when it is small");
        }

        [Test]
        public void TheQueenHasAPictureOfHerOwn()
        {
            var queen = Boss.Icon;
            Assert.AreEqual((1024, 1024, FilterMode.Bilinear), (queen.width, queen.height, queen.filterMode));
            Assert.Greater(queen.mipmapCount, 1);
            Assert.AreNotEqual(queen, SecondForms.Of(Veyra).Picture);
        }

        // ---- Exactly once, whatever the speed ----

        // The boss with so much health, alone in a dungeon of her own.
        private (GameSession session, List<string> told) Small(int health, int attack = 1)
        {
            var session = RaidSimulation.Crafted(database, 95, 5000);
            DungeonSimulation.Open(session, throne.Id);
            CombatEnemyDefinition Made(int written) => new(Veyra, "Veyra", 95, written, attack, 55, 60, CombatDamageType.Magic, CombatDamageType.Melee, CombatDamageType.Ranged, 1.5f, 10, null, null, true);
            int least = Made(0).MaximumHealth; // every enemy has a little by its level alone
            var boss = Made((int)Math.Round((health - least) * 10_000.0 / (Made(10_000).MaximumHealth - least)));
            var small = new DungeonDefinition(throne.Id, "Small", 95, "", new[] { new DungeonWaveDefinition(boss, 1) }, Array.Empty<CombatDropDefinition>(), throne.Chest);
            var told = new List<string>();
            session.Combat.FormChanged += form => told.Add($"{form.Name} at {session.Combat.EnemyHealth}");
            Assert.IsTrue(session.Combat.StartDungeon(small, "melee"), session.Combat.LastMessage);
            return (session, told);
        }

        [Test] public void SheChangesOnceInStepsOfAnyLength() => Cases.Run(this);
        private void SheChangesOnceInStepsOfAnyLength([Values(.016f, .1f, .5f, 2f, 9f)] float step)
        {
            var (session, told) = Small(6000);
            var combat = session.Combat;
            Assert.IsNull(combat.Form);
            Assert.IsTrue(Until(combat, step, () => combat.Form != null));
            Assert.LessOrEqual(combat.EnemyHealth, combat.EnemyMaximumHealth / 2);
            Assert.AreEqual(1, told.Count);
            Assert.AreEqual((SecondForms.Of(Veyra).Name, SecondForms.Of(Veyra).Picture), (combat.EnemyName, combat.EnemyPicture));
            Until(combat, step, () => false);
            Assert.AreEqual(1, told.Count, "and never again");
            Assert.Greater(combat.DefeatedCount(throne.Id), 0);
            Assert.IsNull(combat.Form, "beaten, she is what she was before");
        }

        [Test]
        public void ABlowThatGoesThroughTheHalfChangesHerAndOneThatEndsItDoesNot()
        {
            var (measured, _) = Small(6000);
            int hit = measured.Combat.PlayerDamage();

            var (session, told) = Small(hit + hit / 3); // one hit leaves a quarter
            Assert.IsTrue(Until(session.Combat, .1f, () => session.Combat.Form != null), "it was not her last blow");
            Assert.AreEqual(1, told.Count);
            Assert.That(session.Combat.EnemyHealth, Is.InRange(1, hit / 2));

            (session, told) = Small(hit - 1);
            Assert.Less(session.Combat.EnemyMaximumHealth, hit + 3);
            Until(session.Combat, .1f, () => false);
            Assert.IsEmpty(told, "nobody is left who could change");
            Assert.Greater(session.Combat.DefeatedCount(throne.Id), 0);
        }

        [Test]
        public void WhileTheChangeIsShownNobodyHitsAndNobodyIsHit()
        {
            var (session, _) = Small(6000);
            var combat = session.Combat;
            combat.FormChanged += _ => combat.StandStill(SecondForms.ShowSeconds);
            Assert.IsTrue(Until(combat, .05f, () => combat.Form != null));
            var before = (combat.PlayerHealth, combat.EnemyHealth, combat.AttackProgress, combat.Warning.seconds, combat.SpecialCharge(combat.Specials.For("melee", false).first));
            for (float t = 0; t < SecondForms.ShowSeconds - .1f; t += .05f)
            {
                combat.Tick(.05f);
                Assert.AreEqual(before, (combat.PlayerHealth, combat.EnemyHealth, combat.AttackProgress, combat.Warning.seconds, combat.SpecialCharge(combat.Specials.For("melee", false).first)), $"after {t:0.00} s");
            }
            // A pause of the player in the middle of it changes nothing.
            combat.Stop();
            combat.Tick(5);
            combat.Resume();
            int health = combat.EnemyHealth;
            Assert.IsTrue(Until(combat, .05f, () => combat.EnemyHealth < health), "then it goes on");
            CollectionAssert.Contains(SecondForms.Of(Veyra).Moves, combat.Moves.Coming(0).move);
        }

        // ---- Away, closed and again ----

        [Test]
        public void AwayFromTheGameThereIsOnlyTheResult()
        {
            var session = Fighter();
            int shown = 0;
            session.Combat.FormChanged += _ => { shown++; session.Combat.StandStill(1000); };
            var report = session.Combat.SimulateAway(3600);
            Assert.AreEqual(CombatAwayStop.DungeonCleared, report.Stop);
            Assert.AreEqual(0, shown);
            Assert.IsNull(session.Combat.Form);
        }

        [Test]
        public void APauseThatWasBegunIsOverForSomebodyWhoIsAway()
        {
            var (session, _) = Small(6000);
            session.Combat.FormChanged += _ => session.Combat.StandStill(500);
            Assert.IsTrue(Until(session.Combat, .25f, () => session.Combat.Form != null));
            Assert.AreEqual(CombatAwayStop.DungeonCleared, session.Combat.SimulateAway(400).Stop);
        }

        [Test]
        public void ClosedInTheMiddleOfItTheQueenStandsThereAgain([Values(false, true)] bool isInThePause)
        {
            var session = Fighter();
            if (isInThePause) session.Combat.FormChanged += _ => session.Combat.StandStill(SecondForms.ShowSeconds);
            Assert.IsTrue(Until(session.Combat, .25f, () => session.Combat.Form != null));
            session.Combat.Tick(.25f);
            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(Veyra, loaded.Combat.CurrentEnemy.Id);
            Assert.IsNull(loaded.Combat.Form);
            Assert.AreEqual(loaded.Combat.EnemyMaximumHealth, loaded.Combat.EnemyHealth, "with all of her health, as every enemy after loading");
            CollectionAssert.Contains(BossMoves.Of(Veyra), loaded.Combat.Moves.Coming(0).move);
            int changes = 0;
            loaded.Combat.FormChanged += _ => changes++;
            Until(loaded.Combat, .25f, () => false);
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void WhoRunsAwayMeetsTheQueenTheNextTime()
        {
            var session = Fighter();
            Assert.IsTrue(Until(session.Combat, .25f, () => session.Combat.Form != null));
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"), session.Combat.LastMessage);
            Assert.IsNull(session.Combat.Form);
            Assert.AreEqual((area.Enemies[0].DisplayName, area.Enemies[0].Icon), (session.Combat.EnemyName, session.Combat.EnemyPicture));
            CollectionAssert.DoesNotContain(SecondForms.Of(Veyra).Moves, session.Combat.Moves.Coming(0).move);
        }

        // Somebody who has just brought her to the half, and has no potion for the rest.
        private (GameSession session, List<string> told) OutOfPotions()
        {
            var (session, told) = Small(60_000, 90);
            Assert.IsTrue(Until(session.Combat, .1f, () => session.Combat.Form != null), session.Combat.LastMessage);
            session.Equipment.Unequip("combat", EquipmentSlot.Potion, session.Inventory);
            session.Combat.UseOtherPotions(false);
            told.Clear();
            return (session, told);
        }

        /// <summary>Whoever falls while away loses nothing and meets the same enemy with all of its health: then it is the queen, and she changes again.</summary>
        [Test]
        public void AfterAFallWhileAwayTheQueenStandsThereAgain()
        {
            var (session, told) = OutOfPotions();
            var combat = session.Combat;
            Assert.AreEqual(CombatAwayStop.Defeated, combat.SimulateAway(3600).Stop);
            Assert.AreEqual((Veyra, combat.EnemyMaximumHealth), (combat.CurrentEnemy.Id, combat.EnemyHealth));
            Assert.IsNull(combat.Form, "with all of her health she is the queen");
            Assert.AreEqual((combat.CurrentEnemy.DisplayName, combat.CurrentEnemy.Icon), (combat.EnemyName, combat.EnemyPicture));
            CollectionAssert.Contains(BossMoves.Of(Veyra), combat.Moves.Coming(0).move);
            var potion = session.Inventory.All.Where(i => i.Value > 100).Select(i => database.FindItem(i.Key)).First(i => i.HealingAmount > 0);
            Assert.IsTrue(combat.TryEquipItem("combat", EquipmentSlot.Potion, potion), combat.LastMessage);
            combat.Resume();
            Assert.IsTrue(Until(combat, .1f, () => combat.Form != null), combat.LastMessage);
            Assert.AreEqual(1, told.Count, "and she changes again, once");
        }

        [Test]
        public void AfterAFallNothingIsLeftOfTheMonster()
        {
            var (session, told) = OutOfPotions();
            var combat = session.Combat;
            Until(combat, .1f, () => false);
            Assert.IsTrue(combat.IsDead, combat.LastMessage);
            Assert.IsEmpty(told);
            StringAssert.Contains(SecondForms.Of(Veyra).Name, combat.LastMessage, "the monster did it");
            Assert.AreEqual(SecondForms.Of(Veyra), combat.Form, "it stands there until the player gets up");
            combat.Respawn();
            Assert.IsNull(combat.Form);
            Assert.IsNull(combat.EnemyName);
            Assert.IsNull(combat.EnemyPicture);
        }

        // ---- Together ----

        [Test]
        public void ThePartOfTheHealthIsThatOfTheEnemyWhoStandsThereNow()
        {
            var dungeon = DungeonSimulation.Boss(database, throne.Id);
            int last = dungeon.Phases - 1;
            double all = dungeon.HealthPerPlayer * 2.0, hers = Boss.MaximumHealth * 2.0;
            Assert.AreEqual(1, dungeon.FoeHealthLeft(last, hers, all), 1e-9);
            Assert.AreEqual(.5, dungeon.FoeHealthLeft(last, hers / 2, all), 1e-9);
            Assert.AreEqual(0, dungeon.FoeHealthLeft(last, 0, all), 1e-9);
            double first = dungeon.Wave(0).Enemy.MaximumHealth * 2.0;
            Assert.AreEqual(1, dungeon.FoeHealthLeft(0, all, all), 1e-9);
            Assert.AreEqual(.25, dungeon.FoeHealthLeft(0, all - first * .75, all), 1e-9);
            var raid = RaidCatalog.Bosses[0];
            Assert.AreEqual(.4, raid.FoeHealthLeft(1, 40, 100), 1e-9);
        }

        [Test]
        public void InAGroupSheChangesForEverybodyAndAPauseCostsNobodyAnything()
        {
            var dungeon = DungeonSimulation.Boss(database, throne.Id);
            var group = new[] { "melee", "magic" }.Select(style => new RaidFighter(RaidSimulation.Crafted(database, 95), database, dungeon, 1, style, new System.Random(3))).ToList();
            var alone = new RaidFighter(RaidSimulation.Crafted(database, 95), database, dungeon, 1, "melee", new System.Random(3));
            int last = dungeon.Phases - 1;
            RaidMoment At(double left) => new(dungeon.Foe(last, 95), 1, 1, 7, left);
            foreach (var me in group.Append(alone)) for (int i = 0; i < 40; i++) me.Tick(.25f, At(1 - i * .01));
            Assert.IsTrue(group.All(me => me.Form == null));
            foreach (var me in group.Append(alone)) me.Tick(.25f, At(.5));
            Assert.IsTrue(group.All(me => me.Form == SecondForms.Of(Veyra)));

            var knight = group[0];
            knight.StandStill(SecondForms.ShowSeconds);
            var before = (knight.Health, knight.Damage, knight.PotionsUsed);
            for (int i = 0; i < 18; i++) { knight.Tick(.1f, At(.45)); Assert.AreEqual(before, (knight.Health, knight.Damage, knight.PotionsUsed)); }
            for (int i = 0; i < 200; i++) { knight.Tick(.25f, At(.4)); alone.Tick(.25f, At(.4)); }
            Assert.AreEqual((alone.Health, alone.Damage, alone.PotionsUsed), (knight.Health, knight.Damage, knight.PotionsUsed), "as if there had been no pause");
            CollectionAssert.Contains(SecondForms.Of(Veyra).Moves, knight.LastMove);
        }

        // ---- The names ----

        [Test]
        public void HerSecondNameIsReadOnlyByThoseWhoKnowTheFirst()
        {
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            var form = SecondForms.Of(Veyra);
            Assert.AreEqual("What Is Under the Collar", form.Name);
            StringAssert.DoesNotContain("Veyra", form.Cry + form.Note);
            var quest = session.Quests.Definitions.Single(q => q.Id == Quest);
            session.Quests.Restore(session.Quests.Definitions.TakeWhile(q => q != quest).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            Assert.AreEqual("Veyra, the Eclipse", form.Name);
            Assert.AreEqual("“Oh,” says Veyra. “Now you have made me untidy.”", form.Cry);
        }

        [Test]
        public void TheLogTellsOfTheButtonAndTheFallNamesTheMonster()
        {
            var (session, _) = Small(6000);
            string at = null;
            session.Combat.FormChanged += _ => at = session.Combat.LastMessage;
            Assert.IsTrue(Until(session.Combat, .1f, () => session.Combat.Form != null));
            Assert.AreEqual("The top button holds. Everything else does not.", at);
            Until(session.Combat, .1f, () => false);
            StringAssert.StartsWith("Veyra defeated!", session.Combat.LastMessage, "no word from her after the fight, only what it brought");
        }
    }
}
