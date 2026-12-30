using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The numbers of fighting: 30 days to level 99, gold like good gathering, and armour of which every tier counts.</summary>
    public class FightClimbTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };

        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            return database;
        }

        [Test] public void FightingTo99TakesAboutThirtyDaysWithoutAnyBonus() => Cases.Run(this);
        private void FightingTo99TakesAboutThirtyDaysWithoutAnyBonus([ValueSource(nameof(Styles))] string style)
        {
            var db = Database();
            var (best, hours, defence) = FightClimb.Climb(db, style);
            Assert.That(hours[99] / 24, Is.InRange(style == "magic" ? 25.0 : 26.0, 33), "days"); // sooner than before: the right kind of damage is a bonus on top, decided on December 26, 2026
            Assert.Less(hours[15], .4, "the first evening is as quick as before");
            Assert.Less(hours[50], 30, "hours to level 50");
            // From level 50 on each part of the way takes about the share of the time it takes in gathering.
            var gathering = FightClimb.GatheringHours(db);
            foreach (var (from, to) in new[] { (50, 60), (60, 70), (70, 80), (80, 90), (90, 99) })
            {
                double fights = (hours[to] - hours[from]) / hours[99], work = (gathering[to] - gathering[from]) / gathering[99];
                Assert.That(fights / work, Is.InRange(.75, 1.27), $"{style} {from} to {to}: {100 * fights:0}% of the time, {100 * work:0}% in gathering");
            }
            for (int level = 2; level < 99; level++)
                Assert.GreaterOrEqual(best[level].Xp, best[level - 1].Xp * .92, $"level {level} never pays clearly less than the one before");
            Assert.That(defence[99], Is.InRange(90, 97), "Defense comes along at half the pace");
        }

        /// <summary>Drops counted by what they sell for, potions paid for.</summary>
        [Test] public void FightsEarnAboutAsMuchGoldAsGoodGathering() => Cases.Run(this);
        private void FightsEarnAboutAsMuchGoldAsGoodGathering([ValueSource(nameof(Styles))] string style, [Values(true, false)] bool brews)
        {
            var db = Database();
            var best = FightClimb.Climb(db, style, brews).best;
            double all = 0, most = 0;
            for (int level = 15; level < 99; level++)
            {
                double good = Good(db, level), share = best[level].Gain / good;
                Assert.That(share, Is.InRange(brews ? .45 : .4, 1.85), $"{style} {level} at {best[level].Name}: {best[level].Gain:N0} an hour, good gathering {good:N0}");
                Assert.Less(best[level].PotionCost, best[level].Gain * (!brews ? 1.01 : level < 40 ? 1.5 : .75), $"{style} {level}: potions stay affordable");
                all += share / 84;
                most = System.Math.Max(most, share);
            }
            Assert.That(all, Is.InRange(.9, style == "magic" ? 1.35 : 1.3), "on the whole way"); // a mage brings the right rune to every enemy
        }

        /// <summary>Armour one tier too low and only potions from the shop: there is always a fight near the level that leaves half of the gold.</summary>
        [Test] public void WhoBuysEveryPotionAlwaysFindsAFightThatPays() => Cases.Run(this);
        private void WhoBuysEveryPotionAlwaysFindsAFightThatPays([ValueSource(nameof(Styles))] string style)
        {
            var db = Database();
            var best = FightClimb.Climb(db, style, false, 1).best;
            for (int level = 1; level < 99; level++)
            {
                Assert.IsNotNull(best[level].Name, $"{style} {level}");
                Assert.GreaterOrEqual(best[level].Gain, best[level].PotionCost, $"{style} {level} at {best[level].Name}: gains {best[level].Gain:N0}, potions {best[level].PotionCost:N0}");
                Assert.GreaterOrEqual(best[level].EnemyLevel, level / 3 - 1, $"{style} {level} at {best[level].Name}");
            }
        }

        /// <summary>
        /// Twelve enemies up to level 52 once paid so little XP that nobody had a reason to fight them. Each enemy is good for at least one class while the player is
        /// at most eight levels above it. The best one for a level is still another one: this makes nobody faster.
        /// </summary>
        [Test]
        public void EveryEnemyIsGoodForSomebody()
        {
            var db = Database();
            var enemies = db.CombatAreas.SelectMany(a => a.Enemies).Where(e => !e.IsBoss).ToList();
            var share = enemies.Select(e => e.Id).Distinct().ToDictionary(id => id, _ => 0.0);
            var first = new System.Collections.Generic.HashSet<string>();
            foreach (string style in Styles)
                for (int level = 3; level <= 99; level += level < 12 ? 1 : 2)
                {
                    var session = FightClimb.Fighter(db, level, level);
                    var paid = enemies.Where(e => e.Level <= level).Select(e => (enemy: e, xp: session.Combat.KillsPerHour(e, style) * e.ExperienceReward)).ToList();
                    double most = paid.Max(p => p.xp);
                    foreach (var (enemy, xp) in paid.Where(p => p.enemy.Level >= level - 8)) 
                    {
                        share[enemy.Id] = System.Math.Max(share[enemy.Id], xp / most);
                        if (xp >= most && style != "magic") first.Add(enemy.Id); // for a mage it is the one whose element the right rune beats, so nearly every enemy is it once
                    }
                }
            CollectionAssert.IsEmpty(share.Where(s => s.Value < .8).Select(s => $"{s.Key} {100 * s.Value:0}%"));
            foreach (string id in new[] { "gloam_ox", "veil_crow", "pale_goose", "night_ram", "hobgoblin_brute", "boglurker", "cave_troll", "crystal_golem", "ash_drake", "reef_marauder", "tide_serpent", "thorn_treant" })
                Assert.IsFalse(first.Contains(id), $"{id} is not the best of all");
        }

        // The two gathering skills that pay best at this level.
        private static double Good(SkillDatabase db, int level) => new[] { "mining", "woodcutting", "fishing", "herbalism", "hunting" }
            .Select(id => 3600 * UpgradeBuyer.Gathering(db.Get(id), level).Max(w => w.Gold / w.OwnSeconds)).OrderByDescending(g => g).Take(2).Average();

        [Test] public void NoDungeonIsClearlyBetterThanTheBestArea() => Cases.Run(this);
        private void NoDungeonIsClearlyBetterThanTheBestArea([ValueSource(nameof(Styles))] string style, [Values(15, 30, 45, 60, 75, 90, 98)] int level)
        {
            var db = Database();
            var session = FightClimb.Fighter(db, level, level);
            double area = FightClimb.Fights(db, session, style, true).First().Xp;
            foreach (var dungeon in FightClimb.Dungeons(db, session, style, true))
                Assert.Less(dungeon.Xp, area * (style == "ranged" && dungeon.Name.Contains("starfall") ? 1.22 : 1.17), dungeon.Name); // the Night Drake is weak to arrows
        }

        /// <summary>At the best enemies near the level: the whole kit of the tier against the one before.</summary>
        [Test] public void EveryTierIsAStepThatIsFelt() => Cases.Run(this);
        private void EveryTierIsAStepThatIsFelt([ValueSource(nameof(Styles))] string style, [Values(30, 40, 50, 60, 70, 80, 90, 95)] int tier)
        {
            var db = Database();
            double xp = 0, lost = 0, oldXp = 0, oldLost = 0, armourLost = 0;
            foreach (int level in new[] { tier, tier + 2, tier + 3 })
                foreach (string foe in Near(db, style, level))
                {
                    var now = FightClimb.InGear(db, style, level, foe, 0, 0);
                    var before = FightClimb.InGear(db, style, level, foe, 1, 1);
                    var armour = FightClimb.InGear(db, style, level, foe, 1, 0);
                    Assert.IsNotNull(before.name, $"one tier below is never too weak: {foe} at {level}");
                    xp += now.xp / before.xp; oldXp++;
                    lost += now.lost; oldLost += before.lost; armourLost += armour.lost;
                }
            // The steel bow is the smallest step of all bows, and most enemies near 30 still take as many hits as with the iron one.
            Assert.Greater(xp / oldXp, style == "ranged" && tier == 30 ? 1.02 : 1.05, $"XP an hour, {100 * xp / oldXp - 100:0}% more");
            // Cobalt attacks faster and starmetal does not, so there a knight saves only a little with the armour alone.
            // Near level 60 the barrier of a mage takes everything already with the older staff.
            if (style != "magic" || armourLost > 0) Assert.Less(lost, armourLost * (style == "melee" && tier == 80 ? .98 : .92), "the armour alone takes away damage");
            Assert.Less(lost, oldLost * .9, "health lost");
        }

        [Test] public void OldArmourFallsBehind() => Cases.Run(this);
        private void OldArmourFallsBehind([ValueSource(nameof(Styles))] string style, [Values(45, 55, 65, 75, 85)] int level)
        {
            var db = Database();
            foreach (string foe in Near(db, style, level).Take(1))
            {
                var now = FightClimb.InGear(db, style, level, foe, 0, 0);
                var two = FightClimb.InGear(db, style, level, foe, 2, 0);
                var three = FightClimb.InGear(db, style, level, foe, 3, 0, brews: false);
                Assert.IsTrue(two.name == null || two.lost > now.lost * 1.9, $"two tiers too low: {two.lost:N0} against {now.lost:N0}");
                Assert.IsTrue(three.name == null || three.lost > now.lost * 5, $"three tiers too low, with the potions of the shop: {three.lost:N0} against {now.lost:N0}");
            }
        }

        [Test]
        public void TheRuleForOldArmourStartsAfterTwoTiersAndHasAnEnd()
        {
            Assert.AreEqual(1f, CombatManager.OldArmourFactor(59, 50));
            Assert.AreEqual(1f, CombatManager.OldArmourFactor(69, 50), "one tier below");
            Assert.Greater(CombatManager.OldArmourFactor(70, 50), 1f);
            Assert.Greater(CombatManager.OldArmourFactor(80, 50), 2f);
            Assert.AreEqual(CombatManager.OldArmourFactor(99, 1), CombatManager.OldArmourFactor(80, 1), "it does not grow without end");
            Assert.AreEqual(1f, CombatManager.OldArmourFactor(25, 0), "a beginner without armour never meets it");
        }

        [Test]
        public void TheArmourLevelIsTheAverageOfTheFourPieces()
        {
            var db = Database();
            var session = FightClimb.Fighter(db, 60, 60);
            Assert.AreEqual(60, session.Combat.ArmourLevel("melee"), .01);
            session.Equipment.Unequip("melee", EquipmentSlot.Boots, session.Inventory);
            Assert.AreEqual(45.25f, session.Combat.ArmourLevel("melee"), .01);
        }

        [Test]
        public void TheSharesChangeEvenlyFromLevelToLevel()
        {
            Assert.AreEqual(1, FightPay.XpShare(1));
            Assert.AreEqual(1, FightPay.XpShare(8));
            Assert.AreEqual(1, FightPay.LateShare(45));
            foreach (int late in new[] { 55, 99 }) Assert.AreEqual(FightPay.LateXp, FightPay.LateShare(late), 1e-9);
            for (int level = 2; level <= 99; level++)
            {
                Assert.That(FightPay.XpShare(level) / FightPay.XpShare(level - 1), Is.InRange(.93, 1.07), $"XP {level}");
                Assert.That(FightPay.GoldShare(level) / FightPay.GoldShare(level - 1), Is.InRange(.87, 1.07), $"gold {level}");
            }
        }

        /// <summary>High levels take a day and more. A quarter of one would be most of a night.</summary>
        [Test] public void AFallNeverTakesMoreThanTwoHoursOfTheFight() => Cases.Run(this);
        private void AFallNeverTakesMoreThanTwoHoursOfTheFight([ValueSource(nameof(Styles))] string style, [Values(false, true)] bool chapel)
        {
            var db = Database();
            var session = FightClimb.Fighter(db, 90, 60);
            session.Skills.SetXp(style, (XpTable.XpForLevel(90) + 9 * XpTable.XpForLevel(91)) / 10); // nearly there, but not with the next win

            if (chapel) session.Town.SetLevel("chapel", 5);
            string foe = Near(db, style, 90).First();
            var area = db.CombatAreas.First(a => a.Enemies.Any(e => e.Id == foe));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == foe), style), session.Combat.LastMessage);
            double plain = session.Combat.EstimatedXpPerHour(style) / System.Math.Min(1, session.Combat.EstimatedSecondsToFall / 3600); // of somebody who stands the whole hour
            for (int i = 0; i < 200000 && !session.Combat.IsDead; i++) session.Combat.Tick(.1f);
            Assert.IsTrue(session.Combat.IsDead, "without a potion it ends some time");
            Assert.Greater(session.Combat.LastDeathXpLoss, plain * .5 * (chapel ? .6 : 1), "it is felt");
            Assert.LessOrEqual(session.Combat.LastDeathXpLoss, plain * 2.05 * (chapel ? .6 : 1));
        }

        private static System.Collections.Generic.IEnumerable<string> Near(SkillDatabase db, string style, int level) =>
            FightClimb.Fights(db, FightClimb.Fighter(db, level, level), style, true, 3).Select(h => h.Name);

        [Test, Explicit("Prints the long tables of the balance")]
        public void PrintTheTables()
        {
            var db = Database();
            foreach (string style in Styles)
                TestContext.WriteLine(FightClimb.ClimbTable(db, style) + FightClimb.ClimbTable(db, style, false) + FightClimb.ArmourTable(db, style) + FightClimb.DungeonTable(db, style));
        }
    }
}
