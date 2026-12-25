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

        /// <summary>A climb never costs health: afterwards it is that of the door or that of the end, whichever is more. An own fight that waits is no other case.</summary>
        [Test] public void AClimbNeverCostsHealth() => Cases.Run(this);
        private void AClimbNeverCostsHealth([Values(true, false)] bool ownFight, [Values("left at 5 %", "left with more", "fell")] string end)
        {
            var session = Fighter(70); var combat = session.Combat;
            Hurt(session, 70, .6);
            int door = combat.PlayerHealth, enemy = combat.EnemyHealth, most = combat.PlayerMaximumHealth;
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

            Assert.AreEqual((ownFight, foe, enemy), (combat.IsActive, combat.CurrentEnemy, combat.EnemyHealth), "the own fight is where it was");
            Assert.AreEqual(Math.Max(door, left), combat.PlayerHealth, 1);
            int after = combat.PlayerHealth;
            if (ownFight) { combat.Tick(.01f); Assert.IsTrue(combat.IsActive); combat.Stop(); after = combat.PlayerHealth; }
            now = now.AddMinutes(3);
            Assert.AreEqual(after + most * .05, combat.PlayerHealth, 2, "and from then on it comes back as ever");
        }
    }
}
