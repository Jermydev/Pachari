using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The health belongs to the player: it stays when a fight ends, and comes back in an hour without one.</summary>
    public class HealthTests
    {
        private SkillDatabase database;
        private DateTime now;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex();
            now = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
        }

        private GameSession Fighter(int level = 40, int potions = 0)
        {
            var session = RaidSimulation.Crafted(database, level, potions);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            session.Combat.Clock = () => now;
            session.Combat.FillHealth();
            return session;
        }

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) At(int level) =>
            database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.a.RequiredLevel <= level && x.e.Level <= level && !x.e.IsBoss).OrderByDescending(x => x.e.Level).First();

        private bool Fight(GameSession session, int level, string style = "melee")
        {
            var (area, enemy) = At(level);
            return session.Combat.StartAreaCombat(area, enemy, style);
        }

        // Fights until less than this share of the health is left.
        private void Hurt(GameSession session, int level, double share = .5)
        {
            var combat = session.Combat;
            Assert.IsTrue(Fight(session, level), combat.LastMessage);
            for (int i = 0; i < 40000 && combat.IsActive && combat.PlayerHealth > combat.PlayerMaximumHealth * share; i++) combat.Tick(.1f);
            Assert.IsTrue(combat.IsActive, combat.LastMessage);
            Assert.LessOrEqual(combat.PlayerHealth, combat.PlayerMaximumHealth * share);
        }

        [Test]
        public void WhoStopsHurtIsStillHurtInTheNextFightOfAnyKind()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40);
            int left = combat.PlayerHealth;
            combat.Stop();
            Assert.AreEqual(left, combat.PlayerHealth);
            Assert.IsTrue(Fight(session, 20, "ranged"), "another class and another enemy");
            Assert.AreEqual(left, combat.PlayerHealth);
            Assert.IsTrue(Fight(session, 40), "begun again in the middle");
            Assert.AreEqual(left, combat.PlayerHealth);
            combat.Stop();
            var dungeon = database.Dungeons.OrderBy(d => d.RecommendedLevel).First();
            Assert.IsTrue(combat.StartDungeon(dungeon, "melee"), combat.LastMessage);
            Assert.AreEqual(left, combat.PlayerHealth);
        }

        [Test]
        public void ItComesBackEvenlyInAnHour()
        {
            var session = Fighter(); var combat = session.Combat;
            Assert.AreEqual("", combat.HealthLine);
            Hurt(session, 40, .5);
            combat.Stop();
            double share = combat.PlayerHealth / (double)combat.PlayerMaximumHealth;
            StringAssert.IsMatch(@"^Full again in \d+ minutes\.$", combat.HealthLine);
            now = now.AddMinutes(15);
            Assert.AreEqual(share + .25, combat.PlayerHealth / (double)combat.PlayerMaximumHealth, .01);
            now = now.AddMinutes(-60);
            Assert.AreEqual(share, combat.PlayerHealth / (double)combat.PlayerMaximumHealth, .01, "a clock that goes back takes and gives nothing");
            now = now.AddMinutes(105);
            Assert.AreEqual(combat.PlayerMaximumHealth, combat.PlayerHealth);
            Assert.AreEqual("", combat.HealthLine);
        }

        [Test]
        public void InAFightNoTimeHeals()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40);
            int left = combat.PlayerHealth;
            now = now.AddHours(3);
            Assert.AreEqual(left, combat.PlayerHealth);
            Assert.AreEqual("", combat.HealthLine);
        }

        [Test]
        public void MoreHealthWithALevelHealsNobody()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40);
            combat.Stop();
            double share = combat.PlayerHealth / (double)combat.PlayerMaximumHealth;
            session.Skills.SetXp("defence", XpTable.XpForLevel(80));
            Assert.AreEqual(share, combat.PlayerHealth / (double)combat.PlayerMaximumHealth, .01);
        }

        [Test]
        public void ASaveKeepsItAndAnOldOneStartsWhole()
        {
            var session = Fighter(); var combat = session.Combat;
            session.TimeMark.Restore(0);
            combat.Clock = () => session.CropTimeUtc; // as in the game
            Hurt(session, 40);
            combat.Stop();
            int left = combat.PlayerHealth;
            var data = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            Assert.AreEqual(left, GameSession.FromSave(0, data, database).Combat.PlayerHealth, 2);
            data.healthUtcTicks -= TimeSpan.FromMinutes(12).Ticks; // closed for so long
            Assert.AreEqual(left + combat.PlayerMaximumHealth * .2, GameSession.FromSave(0, data, database).Combat.PlayerHealth, 3);
            data.healthLost = 0; data.healthUtcTicks = 0; // what an old save says
            Assert.AreEqual(combat.PlayerMaximumHealth, GameSession.FromSave(0, data, database).Combat.PlayerHealth);
        }

        [Test]
        public void ToBeginAgainKeepsTheWaitForTheNextEnemy()
        {
            var session = Fighter(); var combat = session.Combat;
            int wins = 0;
            combat.EnemyDefeated += _ => wins++;
            Assert.IsTrue(Fight(session, 20), combat.LastMessage);
            for (int i = 0; i < 4000 && wins == 0; i++) combat.Tick(.1f);
            Assert.AreEqual(1, wins);
            Assert.IsTrue(Fight(session, 20));
            Assert.IsTrue(combat.IsEnemyRespawning, "no way around the wait");
            combat.Stop();
            Assert.IsTrue(Fight(session, 20));
            Assert.IsTrue(combat.IsEnemyRespawning);
            for (float t = 0; t < CombatManager.EnemyRespawnDelaySeconds + .2f; t += .1f) combat.Tick(.1f);
            Assert.IsFalse(combat.IsEnemyRespawning);
            combat.Stop();
            now = now.AddSeconds(10);
            Assert.IsTrue(Fight(session, 20));
            Assert.IsFalse(combat.IsEnemyRespawning);
        }

        [Test]
        public void WhoHasPotionsDrinksBeforeTheFirstBlow()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40, .2);
            combat.Stop();
            string potion = database.Get("alchemy").Actions.Where(a => a.Item != null && a.RequiredLevel <= 40 && a.Item.HealingAmount > 0).OrderByDescending(a => a.Item.HealingAmount).First().Item.Id;
            session.Inventory.Set(potion, 50);
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Potion, database.FindItem(potion)), combat.LastMessage);
            Assert.IsTrue(Fight(session, 40));
            Assert.Greater(combat.PlayerHealth, combat.DrinksBelow);
            Assert.Less(session.Inventory.Count(potion), 50);
        }

        // ---- Running away and falling ----

        private const double Quarter = CombatManager.ShareAfterFall;
        private static double Share(CombatManager combat) => combat.PlayerHealth / (double)combat.PlayerMaximumHealth;

        // Without armour and potions, against an enemy of this level: that ends soon.
        private void Fall(GameSession session, int level)
        {
            foreach (var worn in session.Equipment.All.Where(w => ItemDefinition.IsBodyArmour(w.slot) || w.skillId == "defence").ToList()) session.Equipment.Unequip(worn.skillId, worn.slot, session.Inventory);
            Assert.IsTrue(Fight(session, level), session.Combat.LastMessage);
        }

        [Test]
        public void WhoRunsAwayKeepsTheHealthAndTheEnemyIsWholeAgain()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40);
            var enemy = combat.CurrentEnemy;
            for (int i = 0; i < 4000 && (combat.EnemyHealth <= 0 || combat.EnemyHealth == enemy.MaximumHealth); i++) combat.Tick(.1f);
            int left = combat.PlayerHealth;
            long xp = session.Skills.GetXp("melee"), gold = session.Gold;
            StringAssert.Contains("back at full health", combat.RunAwayText);
            combat.Stop();
            Assert.AreEqual((false, false, true, 0), (combat.IsActive, combat.IsDead, combat.CurrentEnemy == null, combat.EnemyHealth));
            Assert.AreEqual($"You ran away from {enemy.DisplayName}.", combat.LastMessage);
            Assert.AreEqual((left, xp, gold), (combat.PlayerHealth, session.Skills.GetXp("melee"), session.Gold), "nothing is lost and nothing is paid");
            combat.Tick(5);
            Assert.IsFalse(combat.IsActive, "nothing goes on by itself");
            Assert.IsTrue(combat.FightAgain(), combat.LastMessage);
            Assert.AreEqual((enemy, enemy.MaximumHealth, left), (combat.CurrentEnemy, combat.EnemyHealth, combat.PlayerHealth));
        }

        [Test]
        public void OtherWorkIsRunningAwayToo()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40);
            Assert.IsTrue(session.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel <= 1)));
            Assert.AreEqual((false, true), (combat.IsActive, combat.CurrentEnemy == null));
        }

        [Test]
        public void ADungeonBeginsAgainAtItsFirstWave()
        {
            var session = Fighter(60, 5000); var combat = session.Combat;
            var dungeon = database.Dungeons.OrderBy(d => d.RecommendedLevel).First(d => d.Waves.Count > 1);
            Assert.IsTrue(combat.StartDungeon(dungeon, "melee"), combat.LastMessage);
            for (int i = 0; i < 40000 && combat.DungeonWave < 2; i++) combat.Tick(.1f);
            Assert.AreEqual(2, combat.DungeonWave);
            combat.Stop();
            Assert.AreEqual((true, $"You ran away from {ItemCatalog.DungeonInText(dungeon.DisplayName)}."), (combat.ActiveDungeon == null, combat.LastMessage));
            now = now.AddSeconds(10);
            Assert.IsTrue(combat.FightAgain(), combat.LastMessage);
            Assert.AreEqual((dungeon, 1, dungeon.Waves[0].Count), (combat.ActiveDungeon, combat.DungeonWave, combat.EnemiesLeftInWave));

            // In the tower the same: the dungeon begins again by itself.
            session.Skills.SetXp("melee", XpTable.XpForLevel(70));
            for (int i = 0; i < 40000 && combat.DungeonWave < 2; i++) combat.Tick(.1f);
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            session.Tower.Leave();
            Assert.AreEqual((true, dungeon, 1), (combat.IsActive, combat.ActiveDungeon, combat.DungeonWave));
            for (int i = 0; i < 400000 && combat.IsActive; i++) combat.Tick(.1f);
            Assert.Greater(session.Inventory.Count(dungeon.Chest.Id), 0, "and is won as ever");
        }

        [Test]
        public void AfterAFallAQuarterOfTheHealthIsLeft()
        {
            var session = Fighter(); var combat = session.Combat;
            Fall(session, 40);
            for (int i = 0; i < 400000 && combat.IsActive; i++) combat.Tick(.1f);
            Assert.AreEqual((true, 0), (combat.IsDead, combat.PlayerHealth), combat.LastMessage);
            var save = session.ToSaveData(now); // closed before getting up
            save.healthUtcTicks = DateTime.UtcNow.Ticks;
            Assert.AreEqual(Quarter, Share(GameSession.FromSave(0, save, database).Combat), .02, "to close the game heals nobody");
            combat.Respawn();
            Assert.AreEqual((false, false, true), (combat.IsActive, combat.IsDead, combat.CurrentEnemy == null), "the fight does not go on by itself");
            Assert.AreEqual(Quarter, Share(combat), .01);
            Assert.AreEqual("Full again in 45 minutes.", combat.HealthLine);
            Assert.IsTrue(Fight(session, 20));
            Assert.AreEqual(Quarter, Share(combat), .01, "nor does another fight heal");
            combat.Stop();
            now = now.AddMinutes(15);
            Assert.AreEqual(Quarter + .25, Share(combat), .01);
        }

        [Test]
        public void AwayAFallLeavesAQuarterTooAndTheRestOfTheTimeHeals()
        {
            CombatAwayReport Away(double seconds, out CombatManager combat, out CombatEnemyDefinition enemy)
            {
                var session = Fighter(); combat = session.Combat;
                Fall(session, 40);
                enemy = combat.CurrentEnemy;
                UnityEngine.Random.InitState(7);
                return combat.SimulateAway(seconds);
            }
            var report = Away(48 * 3600, out var rested, out var foe);
            Assert.AreEqual((CombatAwayStop.Defeated, foe.DisplayName), (report.Stop, report.EnemyName));
            Assert.AreEqual((false, false, true), (rested.IsActive, rested.IsDead, rested.CurrentEnemy == null), "it does not go on by itself");
            Assert.AreEqual(1, Share(rested), .001, "the fall was hours ago");
            Assert.AreEqual(CombatAwayStop.Defeated, Away(report.SecondsFought + 60, out var hurt, out _).Stop, "the same luck");
            Assert.AreEqual(Quarter + 60 / 3600.0, Share(hurt), .01, "the fall was a minute ago");
            Assert.AreEqual(CombatAwayStop.Defeated, Away(report.SecondsFought + 1800, out hurt, out _).Stop);
            Assert.AreEqual(Quarter + .5, Share(hurt), .01, "half an hour ago");
        }

        [Test]
        public void ARaidStartsWithFullHealthAsBefore()
        {
            var session = Fighter(70); var combat = session.Combat;
            Hurt(session, 70, .5);
            combat.Stop();
            Assert.AreEqual(combat.PlayerMaximumHealth, new RaidFighter(session, database, RaidCatalog.Bosses[0], 1, "melee", new Random(1)).Health);
        }

        // Puts potions into the slot that heal so little that many are needed.
        private ItemDefinition WithWeakPotions(GameSession session, int count)
        {
            var potion = database.HealingItems.Where(i => i.RequiredSkillLevel <= 1).OrderBy(i => i.HealingAmount).First();
            session.Inventory.Set(potion.Id, count);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Potion, potion), session.Combat.LastMessage);
            return potion;
        }

        [Test]
        public void AtRestOnePotionAfterTheOtherCanBeDrunk()
        {
            var session = Fighter(); var combat = session.Combat;
            Hurt(session, 40, .2);
            combat.Stop();
            var potion = WithWeakPotions(session, 50);
            for (int i = 0; i < 3; i++)
            {
                int before = combat.PlayerHealth;
                long had = session.Inventory.Count(potion.Id);
                StringAssert.StartsWith("You drank", combat.DrinkNow(), $"potion {i + 1}");
                Assert.Greater(combat.PlayerHealth, before);
                Assert.Less(session.Inventory.Count(potion.Id), had);
                int healed = combat.PlayerHealth;
                now = now.AddSeconds(1);
                Assert.AreEqual("Wait a moment before the next potion.", combat.DrinkNow());
                Assert.That(combat.PlayerHealth, Is.InRange(healed, healed + 1));
                now = now.AddSeconds(2);
            }
        }

        /// <summary>A climb never costs health: afterwards it is that of the door or that of the end, whichever is more. An own fight is no other case: it begins again with an enemy at full health.</summary>
        [Test] public void AClimbNeverCostsHealth() => Cases.Run(this);
        private void AClimbNeverCostsHealth([Values(true, false)] bool ownFight, [Values("left at 5 %", "left with more", "fell")] string end)
        {
            var session = Fighter(70); var combat = session.Combat;
            Hurt(session, 70, .6);
            int door = combat.PlayerHealth, most = combat.PlayerMaximumHealth;
            var foe = combat.CurrentEnemy;
            Assert.Greater(door, combat.AutoPotionHealth);
            if (!ownFight) combat.Stop();
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            Assert.AreEqual(door, session.Tower.Fighter.Health, "no healing at the door");
            session.Tower.Tick(1f);
            now = now.AddMinutes(20);
            Assert.AreEqual(door, combat.PlayerHealth, "nobody rests in the tower");
            int left = end == "fell" ? 0 : end == "left with more" ? most * 9 / 10 : most / 20;
            typeof(RaidFighter).GetProperty("Health").SetValue(session.Tower.Fighter, left);
            if (end != "fell") session.Tower.Leave();
            else for (int i = 0; i < 600 && session.Tower.IsRunning; i++) session.Tower.Tick(.1f);
            Assert.AreEqual(end == "fell", session.Tower.Result.Fell);

            Assert.AreEqual(ownFight ? (true, foe, foe.MaximumHealth) : (false, null, 0), (combat.IsActive, combat.CurrentEnemy, combat.EnemyHealth), "the own fight begins again");
            Assert.AreEqual(Math.Max(door, left), combat.PlayerHealth, 1);
            int after = combat.PlayerHealth;
            if (ownFight) { combat.Tick(.01f); Assert.IsTrue(combat.IsActive); combat.Stop(); after = combat.PlayerHealth; }
            now = now.AddMinutes(3);
            Assert.AreEqual(after + most * .05, combat.PlayerHealth, 2, "and from then on it comes back as ever");
        }
    }
}
