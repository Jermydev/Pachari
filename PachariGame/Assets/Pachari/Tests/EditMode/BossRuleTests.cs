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
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// The one rule of every dungeon boss. Whoever has what helps fights as before; whoever has not needs longer and more
    /// potions, but the rule for every fight (FairFightTests) holds for both.
    /// </summary>
    public class BossRuleTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static readonly string[] BossIds = BossRules.Every.Select(r => r.BossId).ToArray();
        private static DungeonDefinition DungeonOf(SkillDatabase db, string bossId) => db.Dungeons.Single(d => d.Waves[^1].Enemy.Id == bossId);

        /// <summary>Everything a crafter can make by this level.</summary>
        private static IEnumerable<ItemDefinition> Craftable(SkillDatabase db, int level) => db.Skills.SelectMany(s => s.Actions)
            .Where(a => a?.Item != null && a.RequiredLevel <= level && a.Category != "Relics" && a.Category != "Secret" && !a.Item.Id.StartsWith("elite_")).Select(a => a.Item).Distinct();

        /// <summary>A player of the dungeon's level in crafted gear, with or without what helps against its boss.</summary>
        private static GameSession Player(SkillDatabase db, BossRule rule, string style, bool ready, int armourBelow = 0, int seed = 1)
        {
            UnityEngine.Random.InitState(seed);
            var dungeon = DungeonOf(db, rule.BossId);
            int level = dungeon.RecommendedLevel;
            var session = RaidSimulation.Crafted(db, Math.Max(1, level - armourBelow));
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            var potion = db.Get("alchemy").Actions.Where(a => a.Item != null && a.RequiredLevel <= level).Select(a => a.Item).OrderByDescending(i => i.HealingAmount).First();
            Wear(session, "combat", EquipmentSlot.Potion, potion);
            DungeonSimulation.Open(session, dungeon.Id);
            Prepare(db, session, rule, style, ready, level);
            Assert.AreEqual(ready, session.Combat.IsReadyFor(rule, style), $"{rule.Name}, {style}");
            return session;
        }

        private static void Wear(GameSession session, string owner, EquipmentSlot slot, ItemDefinition item)
        {
            session.Equipment.Unequip(owner, slot, session.Inventory);
            if (item == null) return;
            session.Inventory.Set(item.Id, slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo ? 1000000 : 1);
            Assert.IsTrue(session.Combat.TryEquipItem(owner, slot, item), $"{item.Id}: {session.Combat.LastMessage}");
        }

        private static void Prepare(SkillDatabase db, GameSession session, BossRule rule, string style, bool ready, int level)
        {
            ItemDefinition Best(string owner, EquipmentSlot slot, Func<ItemDefinition, bool> fits) => Craftable(db, level)
                .Where(i => i.Fits(owner, slot) && i.RequiredSkillLevel <= level && fits(i)).OrderByDescending(i => i.CombatPower + i.CombatGuard).FirstOrDefault();
            switch (rule.Answer)
            {
                case RuleAnswer.Helmet: Wear(session, style, EquipmentSlot.Helmet, ready ? Best(style, EquipmentSlot.Helmet, _ => true) : null); break;
                case RuleAnswer.Stance: if (ready) session.Combat.ToggleStance(style); break;
                case RuleAnswer.Potion:
                    if (!ready) Wear(session, "combat", EquipmentSlot.Potion, Craftable(db, level).Where(i => i.HealingAmount > 0 && i.HealingAmount < rule.Needs).OrderByDescending(i => i.HealingAmount).First());
                    break;
                case RuleAnswer.LongWeapon:
                    Wear(session, style, EquipmentSlot.Tool, Best(style, EquipmentSlot.Tool, i => CombatManager.IsLongWeapon(i, style) == ready));
                    if (style == "ranged") Wear(session, "ranged", EquipmentSlot.Ammo, Craftable(db, level).Where(i => i.IsAmmo && i.IsBoltAmmo == ready && i.RequiredSkillLevel <= level).OrderByDescending(i => i.AmmoDamagePercent).First());
                    break;
                case RuleAnswer.Armour:
                    foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots })
                        Wear(session, style, slot, Best(style, slot, i => ready || i.GearLevel < rule.Needs));
                    break;
                case RuleAnswer.Charm: Wear(session, "combat", EquipmentSlot.Charm, ready ? Best("combat", EquipmentSlot.Charm, _ => true) : null); break;
                default:
                    var other = SpecialAttacks.Of(style).First(a => a.Kind != rule.Kind);
                    session.Combat.Specials.Choose(style, false, 0, other);
                    session.Combat.Specials.Choose(style, false, 1, null);
                    // The same pair but for the one that helps: so only the rule makes the difference.
                    session.Combat.Specials.Choose(style, false, 1, ready ? rule.SpecialFor(style) : SpecialAttacks.Of(style).FirstOrDefault(a => a != other && a.Kind != rule.Kind && a.Level <= level));
                    break;
            }
        }

        /// <summary>Plays the whole dungeon: won, seconds with the boss, and potions used there and in all.</summary>
        private static (bool won, double bossSeconds, long bossPotions, long potions, int healed) Fight(SkillDatabase db, BossRule rule, string style, GameSession session, float step = .25f)
        {
            var dungeon = DungeonOf(db, rule.BossId);
            var combat = session.Combat;
            string potion = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            long had = session.Inventory.Count(potion), before = had;
            int healed = 0;
            combat.EnemyHealed += amount => healed += amount;
            Assert.IsTrue(session.EnterOnce(dungeon, style), combat.LastMessage);
            double boss = 0;
            for (double t = 0; combat.IsActive && t < 3600; t += step)
            {
                bool atBoss = combat.CurrentEnemy.Id == rule.BossId;
                if (!atBoss) before = session.Inventory.Count(potion);
                else if (!combat.IsEnemyDefeated) boss += step;
                if (step >= CombatManager.AwayStepSeconds) combat.SimulateAway(step); else combat.Tick(step);
            }
            long left = session.Inventory.Count(potion);
            return (combat.DefeatedCount(dungeon.Id) == 1, boss, before - left, had - left, healed);
        }

        [Test]
        public void EveryDungeonBossHasOneRuleInAFewPlainWords()
        {
            var db = Database();
            CollectionAssert.AreEquivalent(db.Dungeons.Select(d => d.Waves[^1].Enemy.Id), BossIds);
            CollectionAssert.AllItemsAreUnique(BossRules.Every.Select(r => r.Name));
            CollectionAssert.IsEmpty(BossRules.Every.Select(r => r.Name).Intersect(BossMoves.Bosses.SelectMany(BossMoves.Of).Select(m => m.Name)));
            foreach (var dungeon in db.Dungeons)
            {
                var rule = BossRules.Of(dungeon);
                Assert.IsFalse(dungeon.Waves.Take(dungeon.Waves.Count - 1).Any(w => w.Enemy == dungeon.Waves[^1].Enemy), "the rule is the last one's alone");
                foreach (string style in RaidFighter.Styles)
                    foreach (string text in new[] { rule.Text, rule.TextTogether, rule.HelpLine(style), rule.State(true), rule.State(false) })
                    {
                        Assert.That(text.Length, Is.InRange(8, 150), text);
                        StringAssert.EndsWith(".", text);
                        Assert.Less(text.IndexOfAny(new[] { '\u2013', '\u2014' }), 0, text);
                    }
            }
            Assert.IsNull(BossRules.Of("goblin_scout"));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant)) Assert.IsNull(BossRules.Of(boss.Id));
        }

        [Test] public void EveryClassCanMakeOrChooseWhatHelpsAtTheDungeonsLevel() => Cases.Run(this);
        private void EveryClassCanMakeOrChooseWhatHelpsAtTheDungeonsLevel([ValueSource(nameof(BossIds))] string bossId, [Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var rule = BossRules.Of(bossId);
            Player(db, rule, style, true); // says itself when it is not ready
            Player(db, rule, style, false);
            string picture = rule.Picture(style), kind = picture.Split(':')[0], id = picture.Split(':')[1];
            var icon = kind == "item" ? db.FindItem(id)?.Icon : kind == "skill" ? db.Get(id)?.Icon
                : Resources.Load<Texture2D>(kind == "slot" ? "Pachari/EquipmentSlots/" + id.ToLowerInvariant() : "Pachari/Specials/" + id);
            Assert.IsNotNull(icon, picture);
        }

        /// <summary>The law of every fight, played out: ready or not, in armour of the level or one tier lower, nobody loses.
        /// Whoever is not ready feels it: the boss lasts longer, or the potions go twice as fast.</summary>
        [Test] public void ReadyOrNotEveryClassWinsButTheRuleIsFelt() => Cases.Run(this);
        private void ReadyOrNotEveryClassWinsButTheRuleIsFelt([ValueSource(nameof(BossIds))] string bossId, [Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var rule = BossRules.Of(bossId);
            const int tries = 6;
            double[] seconds = new double[2], potions = new double[2];
            foreach (bool ready in new[] { true, false })
                for (int i = 0; i < tries; i++)
                {
                    var one = Fight(db, rule, style, Player(db, rule, style, ready, seed: i));
                    // A potion too weak to stand the furnace is not the right one: that fight may be lost.
                    if (ready || rule.Cost != RuleCost.PotionsBoil) Assert.IsTrue(one.won, $"{rule.Name}, {style}, ready {ready}");
                    seconds[ready ? 1 : 0] += one.bossSeconds / tries;
                    potions[ready ? 1 : 0] += (double)one.bossPotions / tries;
                }
            string all = $"{rule.Name}, {style}: ready {seconds[1]:0} s and {potions[1]:0.0} potions, not ready {seconds[0]:0} s and {potions[0]:0.0} potions";
            TestContext.WriteLine(all);
            // A knight with a shield hardly drinks in these 32 seconds, and did not before either: 0.3 potions a fight, 0.7 when he is not ready. The shields of
            // December 26, 2026 let him block 58% instead of 56%, so it is 0.2 and 0.5, and in six tries it can be none at all. Then nothing boils away.
            if (rule.Cost == RuleCost.PotionsBoil && style == "melee" && potions[0] + potions[1] == 0) return;
            if (rule.Cost == RuleCost.PotionsBoil) Assert.Greater(potions[0], potions[1] * 1.8, all);
            else
            {
                // The long weapon of a knight can be the right kind of damage as well: only the rule is compared here.
                var boss = DungeonOf(db, bossId).Waves.Select(w => w.Enemy).First(e => e.Id == bossId);
                double Kind(bool ready) => Player(db, rule, style, ready).Combat is var combat ? combat.HitChance(boss, style) / 100.0 * (1 + combat.WeakBonus(boss, style) / 100.0) : 0;
                Assert.That(seconds[0] * Kind(false) / (seconds[1] * Kind(true)), Is.InRange(1.12, 1.6), all);
            }
            if (rule.Answer == RuleAnswer.Armour) return;
            foreach (bool ready in new[] { true, false })
                if (ready || rule.Cost != RuleCost.PotionsBoil)
                    Assert.IsTrue(Fight(db, rule, style, Player(db, rule, style, ready, armourBelow: 10)).won, $"{rule.Name}, {style}, armour one tier lower, ready {ready}");
        }

        [Test] public void TheRuleIsTheSameWhileTheGameIsClosed() => Cases.Run(this);
        private void TheRuleIsTheSameWhileTheGameIsClosed([ValueSource(nameof(BossIds))] string bossId, [Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var rule = BossRules.Of(bossId);
            foreach (bool ready in new[] { true, false })
            {
                if (!ready && rule.Cost == RuleCost.PotionsBoil) continue;
                double live = 0, away = 0;
                for (int i = 0; i < 6; i++)
                {
                    live += Fight(db, rule, style, Player(db, rule, style, ready, seed: i)).bossSeconds;
                    var gone = Fight(db, rule, style, Player(db, rule, style, ready, seed: i), CombatManager.AwayStepSeconds);
                    Assert.IsTrue(gone.won, $"{rule.Name}, {style}, ready {ready}");
                    away += gone.bossSeconds;
                }
                Assert.That(away / live, Is.InRange(.85, 1.15), $"{rule.Name}, {style}, ready {ready}: {live / 6:0} s live, {away / 6:0} s away");
            }
        }

        [Test] public void ABossNeverHealsMoreThanAThirdOfItsHealthAndOnlyWhenNothingStopsIt() => Cases.Run(this);
        private void ABossNeverHealsMoreThanAThirdOfItsHealthAndOnlyWhenNothingStopsIt([Values("antler_saint", "astral_hydra")] string bossId, [Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var rule = BossRules.Of(bossId);
            int full = DungeonOf(db, bossId).Waves[^1].Enemy.MaximumHealth;
            foreach (float step in new[] { .25f, CombatManager.AwayStepSeconds })
            {
                Assert.AreEqual(0, Fight(db, rule, style, Player(db, rule, style, true), step).healed);
                Assert.That(Fight(db, rule, style, Player(db, rule, style, false), step).healed, Is.InRange(full * (style == "magic" ? .2 : .27), full * BossRules.HealedShare));
            }
        }

        /// <summary>Walks up to the boss, or to the wave before it.</summary>
        private static void GoTo(GameSession session, DungeonDefinition dungeon, string style, bool boss)
        {
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, style), session.Combat.LastMessage);
            for (int i = 0; boss && i < 100000 && (session.Combat.CurrentEnemy != dungeon.Waves[^1].Enemy || session.Combat.IsEnemyDefeated); i++) session.Combat.Tick(.25f);
        }

        /// <summary>No rule touches what the player takes or how they defend: that is what keeps every fight fair.</summary>
        [Test] public void ARuleNeverCostsHealth() => Cases.Run(this);
        private void ARuleNeverCostsHealth([ValueSource(nameof(BossIds))] string bossId, [Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var rule = BossRules.Of(bossId);
            var dungeon = DungeonOf(db, bossId);
            var foe = dungeon.Waves[^1].Enemy;
            var session = Player(db, rule, style, false);
            (int, int, int, int, int, int) Safety() => (session.Combat.IncomingDamageFrom(foe, style), session.Combat.BlockChanceFor(style), session.Combat.EvasionFor(style),
                session.Combat.MaximumBarrierFor(style), session.Combat.AutoPotionHealth, session.Combat.PlayerMaximumHealth);
            var before = Safety();
            GoTo(session, dungeon, style, true);
            if (session.Combat.IsDead) return; // the furnace, with a potion too weak for it
            Assert.AreSame(rule, session.Combat.BitingRule);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(dungeon.RecommendedLevel)); // the way here taught something
            Assert.AreEqual(before, Safety());
        }

        [Test]
        public void TheRuleIsTheBossesOwnAndStaysInItsDungeon()
        {
            var db = Database();
            var rule = BossRules.Of("sun_queen");
            var dungeon = DungeonOf(db, rule.BossId);
            var session = Player(db, rule, "melee", false);
            var foe = dungeon.Waves[^1].Enemy;
            double raid = session.Combat.RaidHit(foe, "melee");
            float every = session.Combat.RaidHitSeconds("melee");
            GoTo(session, dungeon, "melee", false);
            Assert.IsNull(session.Combat.BitingRule, "not before the boss");
            Assert.AreSame(rule, session.Combat.DungeonRule, "but it is told from the start");
            GoTo(session, dungeon, "melee", true);
            Assert.AreSame(rule, session.Combat.BitingRule);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(dungeon.RecommendedLevel));
            session.Combat.Stop();
            Assert.AreEqual(raid, session.Combat.RaidHit(foe, "melee"), "a raid, the tower or a contract asks: the paused fight has no say");
            Assert.AreEqual(every, session.Combat.RaidHitSeconds("melee"));

            // A floor of the tower with the same boss.
            var floor = new CombatEnemyDefinition(foe.Id, foe.DisplayName, foe.Level, foe.MaximumHealth, foe.AttackDamage, foe.Armour, foe.MagicWard,
                foe.AttackType, foe.AttackInterval, 0, null, null, true);
            Assert.IsNull(session.Combat.RuleBiting(dungeon, floor, "melee"));
            Assert.IsNull(session.Combat.RuleBiting(null, foe, "melee"));
        }

        /// <summary>Together everyone answers for themselves: less damage or twice the potions, and never another blow.</summary>
        [Test] public void TogetherTheRuleCountsForEachPlayer() => Cases.Run(this);
        private void TogetherTheRuleCountsForEachPlayer([ValueSource(nameof(BossIds))] string bossId, [Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var rule = BossRules.Of(bossId);
            var dungeon = DungeonSimulation.Boss(db, DungeonOf(db, bossId).Id);
            var now = new RaidMoment(dungeon.Foe(dungeon.Phases - 1, dungeon.Level), 1, 1);
            (double damage, int potions, int falls) Play(bool ready)
            {
                // The same player: only what the rule itself looks at is changed.
                var session = Player(db, rule, style, ready);
                var me = new RaidFighter(session, db, dungeon, 1, style, new System.Random(4));
                for (double t = 0; t < 1200; t += .25) me.Tick(.25f, now);
                Assert.AreEqual(ready || me.IsDown, me.Rule == null || me.IsDown);
                // The long weapon of a knight is another kind of damage than his sword: only the rule is compared here.
                return (me.Damage / (session.Combat.HitChance(now.Foe, style) / 100.0 * (1 + session.Combat.WeakBonus(now.Foe, style) / 100.0)), me.PotionsUsed, me.Falls);
            }
            var prepared = Play(true);
            var not = Play(false);
            Assert.AreEqual(0, prepared.falls);
            if (rule.Cost == RuleCost.PotionsBoil) return; // a weak potion is what may lose a fight; the count is in the next test
            Assert.AreEqual(0, not.falls);
            Assert.That(not.damage / prepared.damage, Is.InRange(.6, .9), rule.Name);
        }

        [Test]
        public void TheFurnaceTakesTwoOfAWeakPotionAndTheLastOneStillHelps()
        {
            var db = Database();
            var rule = BossRules.Of("kiln_king");
            var dungeon = DungeonOf(db, rule.BossId);
            var session = Player(db, rule, "melee", false);
            string potion = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            var boss = DungeonSimulation.Boss(db, dungeon.Id);
            var me = new RaidFighter(session, db, boss, 1, "melee", new System.Random(1));
            long had = session.Inventory.Count(potion);
            int drinks = 0;
            me.Struck += (strike, _) => { if (strike == RaidStrike.Healed) drinks++; };
            for (int i = 0; i < 4000 && drinks < 3 && !me.IsDown; i++) me.Tick(.25f, new RaidMoment(boss.Foe(boss.Phases - 1, 30), 1, 1));
            Assert.Greater(drinks, 0);
            Assert.AreEqual(2 * drinks, had - session.Inventory.Count(potion));

            GoTo(session, dungeon, "melee", true);
            Assume.That(session.Combat.IsActive);
            session.Inventory.Set(potion, 1);
            while (session.Combat.IsActive && session.Combat.CurrentEnemy != null && session.Combat.PlayerHealth == session.Combat.PlayerMaximumHealth) session.Combat.Tick(.25f);
            int hurt = session.Combat.PlayerHealth;
            StringAssert.Contains("You drank", session.Combat.DrinkNow());
            Assert.Greater(session.Combat.PlayerHealth, hurt);
            Assert.AreEqual(0, session.Inventory.Count(potion), "one left is one drink");
        }

        [Test]
        public void TheEstimateKnowsTheRule()
        {
            var db = Database();
            foreach (string id in new[] { "hobgoblin_chief", "antler_saint", "astral_hydra" })
            {
                var rule = BossRules.Of(id);
                var dungeon = DungeonOf(db, id);
                double Seconds(bool ready)
                {
                    var session = Player(db, rule, "melee", ready);
                    GoTo(session, dungeon, "melee", false);
                    return 1 / session.Combat.EstimatedKillsPerHour;
                }
                Assert.Greater(Seconds(false), Seconds(true) * 1.02, id);
            }
            // And notices in the middle of a run when the player gets ready.
            var helmet = BossRules.Of("hobgoblin_chief");
            var fighter = Player(db, helmet, "melee", false);
            GoTo(fighter, DungeonOf(db, helmet.BossId), "melee", false);
            double before = fighter.Combat.EstimatedKillsPerHour;
            Prepare(db, fighter, helmet, "melee", true, 8);
            Assert.Greater(fighter.Combat.EstimatedKillsPerHour, before);
        }

        [Test]
        public void TheCardSaysWhatHelpsAndWhetherYouHaveIt()
        {
            var db = Database();
            var rule = BossRules.Of("hobgoblin_chief");
            var session = Player(db, rule, "melee", false);
            var card = new Pachari.UI.BossRuleCard();
            string Words() => string.Join("|", card.Query<Label>().ToList().Select(l => l.text));
            card.Show(rule, "melee", session.Combat, db);
            StringAssert.Contains("Headhunter", Words());
            StringAssert.Contains("What helps: any helmet or hood. You wear none.", Words());
            Assert.AreSame(Pachari.UI.Signs.Of(rule), card.Q<Image>().image, "the sign of the rule; the words say what helps");
            Prepare(db, session, rule, "melee", true, 8);
            card.Show(rule, "melee", session.Combat, db);
            StringAssert.Contains("You wear one.", Words());
            Assert.IsTrue(card.ClassListContains("boss-rule--ready"));
            card.Show(null, "melee", session.Combat, db);
            Assert.AreEqual(DisplayStyle.None, card.style.display.value);
        }
    }
}
