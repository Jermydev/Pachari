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
    /// <summary>
    /// Heavy blows and the three ways to stand against them (GuardRules). That nobody falls in any of them is in StoryBossTests.
    /// </summary>
    public class GuardStanceTests
    {
        private static readonly Stance[] Ways = { Stance.Attack, Stance.HeavyBlows, Stance.Guard };
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            UnityEngine.Random.InitState(7);
        }

        private GameSession Player(int level, string style = "melee", Stance stance = Stance.Attack)
        {
            var session = RaidSimulation.Crafted(database, level);
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id)))
                session.Combat.Records[gate] = 1000;
            session.Combat.SetStance(style, stance);
            return session;
        }

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) Enemy(string id) =>
            database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First(x => x.e.Id == id);

        private void Fight(GameSession session, string enemyId, string style)
        {
            var (area, enemy) = Enemy(enemyId);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
        }

        // ---- The numbers ----

        [Test]
        public void MoreDefenceWithstandsMore()
        {
            Assert.That(GuardRules.WithstoodPercent(10), Is.InRange(32, 34), "a third");
            Assert.AreEqual(85, GuardRules.WithstoodPercent(99), "most of it");
            for (int level = 2; level <= 99; level++)
            {
                Assert.That(GuardRules.WithstoodPercent(level) - GuardRules.WithstoodPercent(level - 1), Is.InRange(0, 1), $"smoothly, {level}");
                Assert.GreaterOrEqual(GuardRules.StruckBackPercent(level), GuardRules.StruckBackPercent(level - 1));
            }
            Assert.AreEqual(0, GuardRules.StruckBackPercent(GuardRules.StrikesBackFrom - 1));
            Assert.AreEqual(GuardRules.MostStruckBack, GuardRules.StruckBackPercent(99));
        }

        [Test]
        public void NoWayToStandTrainsTheWeaponFasterThanAttack()
        {
            Assert.AreEqual(100, GuardRules.StyleXpPercent(Stance.Attack));
            Assert.Less(GuardRules.StyleXpPercent(Stance.HeavyBlows), 100);
            Assert.Less(GuardRules.StyleXpPercent(Stance.Guard), GuardRules.StyleXpPercent(Stance.HeavyBlows));
            Assert.Less(GuardRules.DefenceXpPercent(Stance.Attack), GuardRules.DefenceXpPercent(Stance.HeavyBlows));
            Assert.Less(GuardRules.DefenceXpPercent(Stance.HeavyBlows), GuardRules.DefenceXpPercent(Stance.Guard));
        }

        [Test] public void EveryWinPaysTheWeaponAndDefenceByTheStance() => Cases.Run(this);
        private void EveryWinPaysTheWeaponAndDefenceByTheStance([ValueSource(nameof(Ways))] Stance stance)
        {
            const int wanted = 5;
            (double melee, double defence) Won(Stance way)
            {
                var session = Player(60, "melee", way);
                Fight(session, "obsidian_golem", "melee");
                long melee = session.Skills.GetXp("melee"), defence = session.Skills.GetXp("defence");
                int wins = 0;
                session.Combat.EnemyDefeated += _ => wins++;
                while (wins < wanted) session.Combat.Tick(.25f);
                return ((session.Skills.GetXp("melee") - melee) / (double)wanted, (session.Skills.GetXp("defence") - defence) / (double)wanted);
            }
            double each = Enemy("obsidian_golem").enemy.ExperienceReward;
            var (weapon, guard) = Won(stance);
            Assert.GreaterOrEqual(Won(Stance.Attack).melee, each, "all of it, as before");
            Assert.That(weapon, Is.EqualTo(Won(Stance.Attack).melee * GuardRules.StyleXpPercent(stance) / 100).Within(2));
            Assert.Greater(guard, each * GuardRules.DefenceXpPercent(stance) / 100, "and something for the blows");
        }

        // ---- Heavy blows ----

        [Test]
        public void OnlyBossesAndAFewStrongEnemiesLandHeavyBlows()
        {
            var all = database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))).GroupBy(e => e.Id).Select(g => g.First()).ToList();
            CollectionAssert.IsSubsetOf(BossMoves.StrongEnemies, all.Where(e => !e.IsBoss && e.Level >= CombatManager.CrushingFromLevel).Select(e => e.Id));
            Assert.Less(all.Count(e => BossMoves.IsStrong(e)), all.Count(e => !e.IsBoss) / 3, "most hunts stay calm");
            foreach (var enemy in all) Assert.AreEqual(enemy.IsBoss || BossMoves.IsStrong(enemy), BossMoves.HeavyOf(enemy).Count > 0, enemy.Id);
            var names = BossMoves.StrongEnemies.Select(id => BossMoves.HeavyOf(all.First(e => e.Id == id)).Single().Name).ToList();
            CollectionAssert.AllItemsAreUnique(names.Concat(BossMoves.Bosses.SelectMany(BossMoves.Of).Select(m => m.Name)));
        }

        /// <summary>The blow before the heavy one is lighter: at no moment has the enemy done more than with even blows.</summary>
        [Test]
        public void AStrongEnemyNeverDoesMoreDamageThanBefore()
        {
            foreach (string id in BossMoves.StrongEnemies.Where(id => database.CombatAreas.Any(a => a.Enemies.Any(e => e.Id == id))))
            {
                var clock = new BossMoveClock();
                clock.Start(Enemy(id).enemy);
                double done = 0;
                int heavy = 0;
                for (int blow = 1; blow <= 60; blow++)
                {
                    var next = clock.Next(0);
                    done += next.Strength * next.Hits;
                    if (next.Move != null) heavy++;
                    Assert.LessOrEqual(done, blow + 1e-6, $"{id}, blow {blow}");
                }
                Assert.AreEqual(60, done, .6, id);
                Assert.AreEqual(BossMoves.HeavyBlows(Enemy(id).enemy, 60), heavy, id);
            }
        }

        /// <summary>
        /// Far too little Defence and old armour: the heavy blow takes more than the whole health, and then the strongest potion is no help. The page
        /// has to say so, and may only call it safe behind the guard, where nothing takes everything at once.
        /// </summary>
        [Test] public void ABlowThatTakesTheWholeHealthIsNeverCalledSafe() => Cases.Run(this);
        private void ABlowThatTakesTheWholeHealthIsNeverCalledSafe([Values("melee", "ranged", "magic")] string style)
        {
            var golem = Enemy("crystal_golem").enemy;
            var kinds = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")).ToList();
            foreach (var stance in Ways.Where(w => w != Stance.HeavyBlows))
            {
                var session = Player(6, style, stance); // from 7 on the boots of the next set are there already
                foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(id == "defence" ? 2 : 27));
                double heavy = session.Combat.IncomingDamageFrom(golem, style) * BossMoves.StrongBlow * session.Combat.HeavyThrough(style);
                bool takesAll = heavy >= session.Combat.PlayerMaximumHealth;
                Assert.AreEqual(stance == Stance.Attack, takesAll, $"{stance}: {heavy} of {session.Combat.PlayerMaximumHealth}");
                var best = kinds.OrderByDescending(k => k.HealingAmount).First();
                Assert.AreEqual(!takesAll, session.Combat.IsStrongEnough(best, golem, style), $"{stance}: {best.Id}");
                session.Inventory.Set(best.Id, 100_000);
                Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, best));
                Fight(session, golem.Id, style);
                Assert.AreEqual(takesAll, session.Combat.PotionTooWeak, session.Combat.SurvivalText);
                for (int i = 0; i < 4 * 600 && session.Combat.IsActive; i++) session.Combat.Tick(.25f);
                Assert.AreEqual(takesAll, session.Combat.IsDead, $"{stance}: ten minutes with {best.Id}");
            }
        }

        /// <summary>The same with friends: the raid page may not call a potion strong enough when one move of the boss takes everything.</summary>
        [Test] public void ARaidIsNotCalledSafeWhenOneMoveTakesTheWholeHealth() => Cases.Run(this);
        private void ARaidIsNotCalledSafeWhenOneMoveTakesTheWholeHealth([Values("melee", "ranged", "magic")] string style)
        {
            var best = database.FindItem("divine_health_potion");
            var boss = RaidCatalog.Find("nightmaw");
            const int level = 75; // nobody goes in so low, but here one move can take everything
            foreach (bool isPrepared in new[] { true, false })
            {
                var session = Player(level, style);
                if (!isPrepared) session.Skills.SetXp("defence", XpTable.XpForLevel(25));
                var foe = boss.Foe(0, level);
                double blow = session.Combat.IncomingDamageFrom(foe, style) * RaidCatalog.BlowStrength(boss, RaidTemper.Steady, 600);
                Assert.Less(blow, session.Combat.PlayerMaximumHealth, "a normal one does not");
                Assert.AreEqual(isPrepared, blow * BossMoves.HardestBlow(foe, 1) < session.Combat.PlayerMaximumHealth);
                Assert.AreEqual(isPrepared, session.Combat.IsStrongEnoughInGroup(best, boss, style, 2), $"prepared: {isPrepared}");
            }
        }

        /// <summary>In the attack stance a boss is what he was. The guard takes its part off the heavy blows and off nothing else.</summary>
        [Test] public void TheGuardOnlySoftensHeavyBlows() => Cases.Run(this);
        private void TheGuardOnlySoftensHeavyBlows([ValueSource(typeof(StoryBossTests), nameof(StoryBossTests.Bosses))] string boss)
        {
            var foe = database.Dungeons.Select(d => d.Waves[^1].Enemy).Single(e => e.Id == boss);
            double Of(double through, out double heavy)
            {
                var clock = new BossMoveClock();
                clock.Start(foe);
                double all = heavy = 0;
                for (int i = 0; i < 300; i++)
                {
                    clock.Wait(foe.AttackInterval);
                    while (clock.CloudDue >= 0) { double cloud = clock.Cloud(); all += cloud; heavy += cloud; }
                    var blow = clock.Next(0, through);
                    all += blow.Hits * blow.Strength;
                    if (blow.Move != null) heavy += blow.Hits * blow.Strength;
                }
                return all;
            }
            double open = Of(1, out double whole), guarded = Of(.4, out double part);
            Assert.AreEqual(.4, part / whole, .001);
            Assert.AreEqual(open - whole, guarded - part, .001, "the other blows are the same");
            Assert.AreEqual(BossMoves.HeavyShare(foe, 300), whole / open, .03, "what the forecasts count on");
        }

        [Test] public void GuardingTakesLessDamageAndTheLevelDecidesHowMuch() => Cases.Run(this);
        private void GuardingTakesLessDamageAndTheLevelDecidesHowMuch([Values("melee", "ranged", "magic")] string style)
        {
            double Lost(Stance stance, int defence)
            {
                var session = Player(70, style, stance);
                session.Skills.SetXp("defence", XpTable.XpForLevel(defence));
                var dungeon = database.Dungeons.Single(d => d.Id == "void_citadel");
                double lost = 0;
                for (int luck = 0; luck < 12; luck++)
                {
                    UnityEngine.Random.InitState(luck);
                    session.Skills.SetXp("defence", XpTable.XpForLevel(defence));
                    session.Skills.SetXp(style, XpTable.XpForLevel(75));
                    Assert.IsTrue(session.EnterOnce(dungeon, style), session.Combat.LastMessage);
                    long before = session.Combat.DamageTaken;
                    for (double t = 0; t < 3600 && session.Combat.IsActive; t += .25) session.Combat.Tick(.25f);
                    lost += session.Combat.DamageTaken - before;
                }
                return lost;
            }
            double attack = Lost(Stance.Attack, 70), heavy = Lost(Stance.HeavyBlows, 70), guard = Lost(Stance.Guard, 70);
            Assert.Less(heavy, attack * .95);
            Assert.Less(guard, attack * .95);
            Assert.Less(Lost(Stance.HeavyBlows, 95) / Lost(Stance.Attack, 95), heavy / attack + .02, "more Defense withstands more");
        }

        [Test]
        public void ItIsSaidWhenABlowIsWithstoodAndSometimesHeStrikesBack()
        {
            var session = Player(90, "melee", Stance.HeavyBlows);
            Fight(session, "night_drake", "melee");
            int held = 0, back = 0, wins = 0;
            string said = null;
            session.Combat.EnemyDefeated += _ => wins++;
            session.Combat.Withstood += (move, damage) => { held++; if (damage > 0) back++; said ??= session.Combat.LastMessage; Assert.AreEqual("Night Dive", move.Name); };
            long before = session.Combat.DefeatedCount("night_drake");
            for (int i = 0; i < 4 * 3600; i++) session.Combat.Tick(.25f);
            Assert.Greater(held, 100);
            Assert.That(back / (double)held, Is.InRange(.2, .5));
            StringAssert.StartsWith("You withstood Night Dive", said);
            Assert.AreEqual(wins, session.Combat.DefeatedCount("night_drake") - before, "an enemy that the hit back beats counts once");
            Assert.IsTrue(session.Combat.IsActive);
            session.Combat.SetStance("melee", Stance.Attack);
            held = 0;
            for (int i = 0; i < 1200; i++) session.Combat.Tick(.25f);
            Assert.AreEqual(0, held, "in the attack stance the whole blow lands");
        }

        // ---- The button ----

        [Test]
        public void TheButtonGoesThroughTheWaysAndEveryStyleKeepsItsOwn()
        {
            var session = Player(GuardRules.HeavyBlowsFrom - 1);
            var combat = session.Combat;
            Assert.AreEqual(Stance.Attack, combat.StanceOf("magic"));
            combat.ToggleStance("magic");
            Assert.AreEqual(Stance.Guard, combat.StanceOf("magic"));
            combat.ToggleStance("magic");
            Assert.AreEqual(Stance.Attack, combat.StanceOf("magic"), "the third way opens at Defense 20");
            session.Skills.SetXp("defence", XpTable.XpForLevel(GuardRules.HeavyBlowsFrom));
            combat.ToggleStance("magic"); combat.ToggleStance("magic");
            Assert.AreEqual(Stance.HeavyBlows, combat.StanceOf("magic"));
            Assert.AreEqual(Stance.Attack, combat.StanceOf("melee"));
            Assert.AreEqual(Stance.Attack, combat.StanceOf("ranged"));
            combat.ToggleStance("magic");
            Assert.AreEqual(Stance.Attack, combat.StanceOf("magic"));
            Assert.AreEqual(GuardRules.HeavyBlowsFrom, combat.DefenceLevel);
        }

        [Test]
        public void EveryWayHasItsNameAndSaysWhatItDoes()
        {
            var names = new HashSet<string>();
            foreach (string style in RaidFighter.Styles)
                foreach (var stance in Ways)
                {
                    if (stance != Stance.Attack || style != "ranged") Assert.IsTrue(names.Add(GuardRules.Name(style, stance)), GuardRules.Name(style, stance));
                    string text = GuardRules.Text(style, stance, 50);
                    StringAssert.EndsWith(".", text);
                    StringAssert.Contains("XP", text);
                    Assert.Less(text.Length, 230, text);
                    Assert.Less(text.IndexOfAny(new[] { '\u2013', '\u2014' }), 0, text);
                }
        }

        // ---- Saves ----

        [Test]
        public void TheWaysAreSaved()
        {
            var session = Player(40);
            session.Combat.SetStance("ranged", Stance.HeavyBlows);
            session.Combat.SetStance("magic", Stance.Guard);
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            CollectionAssert.AreEqual(new[] { "magic" }, save.guardedStyles, "what an older version of the game knows");
            var back = GameSession.FromSave(0, save, database).Combat;
            CollectionAssert.AreEqual(new[] { Stance.Attack, Stance.HeavyBlows, Stance.Guard }, RaidFighter.Styles.Select(back.StanceOf));
        }

        [Test]
        public void AnOldSaveKeepsItsGuardAndIsToldOnce()
        {
            var session = Player(40);
            session.Combat.SetStance("melee", Stance.Guard);
            string old = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)).Replace("\"stancesTold\":true", "\"stancesTold\":false").Replace("\"heavyGuardStyles\":[],", "");
            for (int start = 0; start < 2; start++)
            {
                session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(old), database);
                Assert.AreEqual(Stance.Guard, session.Combat.StanceOf("melee"));
                Assert.AreEqual(Stance.Attack, session.Combat.StanceOf("ranged"));
                Assert.AreEqual(start == 0 ? 1 : 0, session.LoadNotes.Count(n => n == GuardRules.Note));
                old = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow));
            }
            Assert.IsEmpty(GameSession.CreateNew(0, "New", DateTime.UtcNow, database).LoadNotes, "nobody new is told what is different");
        }

        // ---- The same everywhere ----

        [Test] public void AwayFromTheGameTheGuardWorksTheSame() => Cases.Run(this);
        private void AwayFromTheGameTheGuardWorksTheSame([ValueSource(nameof(Ways))] Stance stance)
        {
            (double wins, double hurt, double melee, double defence) Play(bool away)
            {
                UnityEngine.Random.InitState(3);
                var session = Player(70, "melee", stance);
                Fight(session, "blackguard", "melee");
                int wins = 0;
                session.Combat.EnemyDefeated += _ => wins++;
                long melee = session.Skills.GetXp("melee"), defence = session.Skills.GetXp("defence");
                for (int t = 0; t < 6 * 3600; t += 600)
                    if (away) session.Combat.SimulateAway(600);
                    else for (double s = 0; s < 600; s += .25) session.Combat.Tick(.25f);
                Assert.IsTrue(session.Combat.IsActive);
                return (wins, session.Combat.DamageTaken, session.Skills.GetXp("melee") - melee, session.Skills.GetXp("defence") - defence);
            }
            var live = Play(false);
            var gone = Play(true);
            Assert.That(gone.wins, Is.EqualTo(live.wins).Within(4).Percent);
            Assert.That(gone.hurt, Is.EqualTo(live.hurt).Within(8).Percent);
            Assert.That(gone.melee, Is.EqualTo(live.melee).Within(4).Percent);
            Assert.That(gone.defence, Is.EqualTo(live.defence).Within(4).Percent);
        }

        [Test] public void TheForecastKnowsTheStance() => Cases.Run(this);
        private void TheForecastKnowsTheStance([ValueSource(nameof(Ways))] Stance stance, [Values("melee", "ranged", "magic")] string style)
        {
            var session = Player(60, style, stance);
            Fight(session, "thorn_treant", style);
            double defenceAnHour = session.Combat.EstimatedXpPerHour("defence"), styleAnHour = session.Combat.EstimatedXpPerHour(style), perFight = session.Combat.EstimatedDamagePerFight;
            long defence = session.Skills.GetXp("defence"), weapon = session.Skills.GetXp(style), hurt = session.Combat.DamageTaken;
            int wins = 0;
            session.Combat.EnemyDefeated += _ => wins++;
            for (int i = 0; i < 4 * 3600; i++) session.Combat.Tick(.25f);
            Assert.That((double)session.Skills.GetXp(style) - weapon, Is.EqualTo(styleAnHour).Within(8).Percent, "weapon");
            Assert.That((double)session.Skills.GetXp("defence") - defence, Is.EqualTo(defenceAnHour).Within(10).Percent, "Defense");
            if (style != "magic") Assert.That((session.Combat.DamageTaken - hurt) / (double)wins, Is.EqualTo(perFight).Within(25).Percent, "health");
        }

        [Test]
        public void TheCardAdvisesTheGuardOnlyToThoseWhoDoNotUseIt()
        {
            var session = Player(60, "ranged");
            var dungeon = database.Dungeons.Single(d => d.Id == "spiritwood_hollow");
            string potion = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            session.Inventory.Set(potion, 2);
            var (text, isReady) = session.Combat.WhatToBring(dungeon, "ranged");
            Assert.IsFalse(isReady, text);
            StringAssert.Contains(GuardRules.WouldHelp, text);
            session.Combat.SetStance("ranged", Stance.HeavyBlows);
            StringAssert.DoesNotContain(GuardRules.WouldHelp, session.Combat.WhatToBring(dungeon, "ranged").text);
            Assert.LessOrEqual(session.Combat.NeedOf(dungeon, "ranged").Potions, NeedInAttack(), "it takes fewer potions");

            int NeedInAttack()
            {
                session.Combat.SetStance("ranged", Stance.Attack);
                return session.Combat.NeedOf(dungeon, "ranged").Potions;
            }
        }

        [Test] public void InARaidEveryPlayerStandsForHimself() => Cases.Run(this);
        private void InARaidEveryPlayerStandsForHimself([Values("melee", "ranged", "magic")] string style)
        {
            var boss = RaidCatalog.Bosses[2];
            (double hurt, int held, long defence, double damage) Play(Stance stance, int luck)
            {
                var session = Player(Math.Max(45, boss.Level), style, stance);
                var fighter = new RaidFighter(session, database, boss, 1, style, new System.Random(luck));
                int held = 0;
                double hurt = 0, most = RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(database, boss);
                fighter.Struck += (strike, amount) =>
                {
                    if (strike is RaidStrike.Withstood or RaidStrike.StruckBack) held++;
                    if (strike is RaidStrike.Blow or RaidStrike.Cloud) hurt += amount;
                };
                long defence = session.Skills.GetXp("defence");
                for (int i = 0; i < 2400 && !fighter.IsDown; i++) fighter.Tick(.25f, new RaidMoment(boss.Foe(0, boss.Level), 1, 1));
                Assert.IsFalse(fighter.IsDown);
                Assert.Less(fighter.Damage, most * 600, "the host counts all of it");
                return (hurt, held, session.Skills.GetXp("defence") - defence, fighter.Damage);
            }
            double attacking = 0, guarding = 0;
            for (int luck = 1; luck <= 8; luck++) // ten minutes each: one of them alone is mostly luck
            {
                var attack = Play(Stance.Attack, luck);
                var heavy = Play(Stance.HeavyBlows, luck);
                Assert.AreEqual((0, 0L), (attack.held, attack.defence));
                Assert.Greater(heavy.held, 30);
                Assert.Greater(heavy.defence, 0);
                (attacking, guarding) = (attacking + attack.hurt, guarding + heavy.hurt);
            }
            Assert.Less(guarding, attacking * .97);
        }

        /// <summary>A floor of the tower pays by what was done in each stance, not by how the player stood at the last hit.</summary>
        [Test]
        public void AnotherStanceAtTheLastMomentDoesNotChangeWhatAFloorPays()
        {
            var session = Player(75);
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            long melee = session.Skills.GetXp("melee"), defence = session.Skills.GetXp("defence");
            for (int i = 0; i < 4000 && session.Tower.Floor.Number == 1; i++)
            {
                if (session.Tower.FloorHealth < session.Tower.Floor.Health * .2) session.Combat.SetStance("melee", Stance.Guard);
                session.Tower.Tick(.25f);
            }
            Assert.AreEqual(2, session.Tower.Floor.Number);
            Assert.AreEqual(Stance.Guard, session.Combat.StanceOf("melee"));
            double part = (session.Skills.GetXp("defence") - defence) / (double)(session.Skills.GetXp("melee") - melee);
            Assert.That(part, Is.InRange(.35, .7), "about a third as in Attack; in Guard it is four times as much");
        }

        [Test]
        public void ARaidPaysByTheStance()
        {
            Dictionary<string, long> Paid(Stance stance)
            {
                var result = new RaidResult { Boss = RaidCatalog.Bosses[0], Won = true };
                RaidRewards.Roll(result, 1, s => s == "melee" ? 100 : 0, database, new System.Random(1), (_, way) => way == stance ? 1 : 0);
                return result.Xp.ToDictionary(x => x.skillId, x => x.xp);
            }
            double whole = Paid(Stance.Attack)["melee"];
            foreach (var stance in Ways)
            {
                Assert.AreEqual(whole * GuardRules.StyleXpPercent(stance) / 100, Paid(stance)["melee"], 1);
                Assert.AreEqual(whole * GuardRules.DefenceXpPercent(stance) / 100, Paid(stance)["defence"], 1);
            }
        }
    }
}
