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
    /// <summary>Slashing, piercing, blunt and the six elements: what every enemy is weak to, what the player hits with, and when it can be changed.</summary>
    public class DamageTypeTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private IEnumerable<CombatEnemyDefinition> Enemies => database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
            .Where(e => e != null).GroupBy(e => e.Id).Select(g => g.First());

        private GameSession Fighter(int level = 60)
        {
            var session = RaidSimulation.Crafted(database, level);
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(Enemies.Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id))) session.Combat.Records[gate] = 1000;
            session.Combat.Note("summit_map");
            return session;
        }

        private bool Start(GameSession session, string enemy, string style)
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemy));
            return session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == enemy), style);
        }

        // ---- The enemies ----

        /// <summary>
        /// The misses made no fight longer. Before December 27, 2026 the right kind did 30% more damage, or 20%, and nothing missed: now nobody is slower than that,
        /// but whoever comes with the wrong kind.
        /// </summary>
        [Test]
        public void NoFightTakesLongerThanBeforeTheMissesButWithTheWrongKind()
        {
            foreach (int dodge in new[] { 0, WeakSpots.Rooted, WeakSpots.Heavy, WeakSpots.Usual, WeakSpots.Quick, WeakSpots.Flying })
            {
                double Pace(TypeMatch match) => DamageTypes.HitChance(dodge, match) / 100.0 * DamageTypes.DamageFactor(match) / DamageTypes.HealthShare(dodge);
                Assert.GreaterOrEqual(Pace(TypeMatch.Plain), .999, $"{dodge}: plain");
                if (dodge > 0) Assert.That(Pace(TypeMatch.Right), Is.InRange(1.29, 1.33), $"{dodge}: right");
                Assert.That(Pace(TypeMatch.Wrong) / Pace(TypeMatch.Plain), Is.InRange(.7, .78), $"{dodge}: wrong");
            }
        }

        [Test]
        public void EveryEnemyHasSomethingForEveryClassAndOneLineWhy()
        {
            foreach (var enemy in Enemies)
            {
                Assert.IsTrue(WeakSpots.Knows(enemy.Id), enemy.Id);
                var spot = enemy.Spot;
                Assert.IsTrue(spot.Right.Any(DamageTypes.IsHit), $"{enemy.Id}: no hit");
                Assert.IsTrue(spot.Right.Any(DamageTypes.IsElement), $"{enemy.Id}: no element");
                CollectionAssert.AllItemsAreUnique(spot.Right.Concat(spot.Wrong), enemy.Id);
                Assert.That(spot.Dodge, Is.InRange(WeakSpots.Rooted, WeakSpots.Flying), enemy.Id);
                // Not all that is not right is wrong.
                Assert.That(spot.Wrong.Count, Is.InRange(1, 3), enemy.Id);
                Assert.LessOrEqual(spot.Wrong.Count(DamageTypes.IsHit), 1, enemy.Id);
                StringAssert.EndsWith(".", spot.Why, enemy.Id);
                StringAssert.EndsWith(".", spot.WhyWrong, enemy.Id);
                StringAssert.StartsWith("Weak to ", DamageWords.WeakTo(enemy.WeakTo), enemy.Id);
            }
            foreach (var element in DamageTypes.Elements)
                Assert.GreaterOrEqual(Enemies.Count(e => e.WeakTo.Count(DamageTypes.IsElement) < 3 && e.WeakTo.Contains(element)), 9, $"enemies of its own for {element}");
        }

        /// <summary>What a new player begins with is wrong for nobody in the first area.</summary>
        [Test]
        public void ANewPlayerBeginsWithNothingWrong()
        {
            foreach (var enemy in database.CombatAreas[0].Enemies)
                foreach (var type in DamageTypes.Hits.Append(CombatManager.FirstElement)) // fists are blunt
                    Assert.AreNotEqual(TypeMatch.Wrong, enemy.Spot.MatchOf(type), $"{enemy.Id}: {type}");
        }

        [Test]
        public void TheRightKindHitsMoreOftenAndHarderAndTheWrongOneLess()
        {
            var session = Fighter();
            CombatEnemyDefinition Foe(int dodge, CombatDamageType right, CombatDamageType wrong) =>
                new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, new WeakSpot(dodge, new[] { right }, new[] { wrong }));
            foreach (var (style, mine) in new[] { ("melee", CombatDamageType.Slashing), ("ranged", CombatDamageType.Piercing), ("magic", CombatDamageType.Fire) })
            {
                CombatEnemyDefinition plain = Foe(15, CombatDamageType.Blunt, CombatDamageType.Water), good = Foe(15, mine, CombatDamageType.Water), bad = Foe(15, CombatDamageType.Blunt, mine);
                double hit = session.Combat.RaidHit(plain, style);
                Assert.AreEqual(1.1, session.Combat.RaidHit(good, style) / hit, .02, style);
                Assert.AreEqual(.9, session.Combat.RaidHit(bad, style) / hit, .02, style);
                Assert.AreEqual((85, 100, 70), (session.Combat.HitChance(plain, style), session.Combat.HitChance(good, style), session.Combat.HitChance(bad, style)), style);
                Assert.AreEqual((95, 100, 80), (session.Combat.HitChance(Foe(5, CombatDamageType.Blunt, CombatDamageType.Water), style),
                    session.Combat.HitChance(Foe(5, mine, CombatDamageType.Water), style), session.Combat.HitChance(Foe(5, CombatDamageType.Blunt, mine), style)), "never above 100");
            }
        }

        /// <summary>Bad luck does not add up: over any stretch the misses are what the chance says, and one or two more at most.</summary>
        [Test]
        public void MissesNeverPileUp()
        {
            foreach (int chance in new[] { 95, 85, 75, 60 })
            {
                var random = new System.Random(chance);
                var luck = new HitLuck(random.NextDouble);
                double miss = 1 - chance / 100.0;
                var all = Enumerable.Range(0, 20000).Select(_ => luck.Hits(chance)).ToArray();
                Assert.AreEqual(miss, all.Count(h => !h) / 20000.0, .001, "on average exactly the chance");
                foreach (int stretch in new[] { 5, 10, 20, 50 })
                    for (int from = 0; from + stretch <= all.Length; from++)
                        Assert.LessOrEqual(all.Skip(from).Take(stretch).Count(h => !h), Math.Ceiling(stretch * miss) + 2, $"{chance}%: {stretch} hits from {from}");
            }
            var sure = new HitLuck(() => 0);
            Assert.IsTrue(Enumerable.Range(0, 50).All(_ => sure.Hits(100)));
            Assert.IsTrue(Enumerable.Range(0, 50).All(_ => sure.Hits(60, true)), "a special attack never misses");
        }

        [Test]
        public void AWeaponHasItsKindAndArrowsAndSpellsTheOneThatIsChosen()
        {
            Assert.AreEqual(CombatDamageType.Slashing, database.FindItem("steel_sword").HitType());
            Assert.AreEqual(CombatDamageType.Slashing, database.FindItem("steel_greatsword").HitType());
            Assert.AreEqual(CombatDamageType.Blunt, ((ItemDefinition)null).HitType(), "fists");
            foreach (var weapon in database.GearFor("melee", EquipmentSlot.Tool))
                Assert.AreEqual(weapon.IsSpear() ? CombatDamageType.Piercing : weapon.IsMace() || weapon.IsMaul() ? CombatDamageType.Blunt : CombatDamageType.Slashing, weapon.HitType(), weapon.Id);

            var combat = Fighter().Combat;
            Assert.AreEqual((CombatDamageType.Slashing, CombatDamageType.Piercing, CombatDamageType.Fire), (combat.DamageTypeOf("melee"), combat.DamageTypeOf("ranged"), combat.DamageTypeOf("magic")), "at the start");
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Slashing));
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Wind));
            Assert.AreEqual((CombatDamageType.Slashing, CombatDamageType.Wind), (combat.DamageTypeOf("ranged"), combat.DamageTypeOf("magic")));
            Assert.IsFalse(combat.ChooseType(CombatDamageType.Magic), "a way to hit, not a kind to choose");
        }

        [Test]
        public void WithoutArrowsABowPierces()
        {
            var session = Fighter();
            session.Combat.ChooseType(CombatDamageType.Slashing);
            session.Inventory.Set(session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), 0);
            Assert.AreEqual(CombatDamageType.Piercing, session.Combat.DamageTypeOf("ranged"));
            Assert.AreEqual(CombatDamageType.Slashing, session.Combat.ArrowPoints, "the choice stays for the next arrows");
        }

        // ---- When it can be changed ----

        [TestCase("ranged", CombatDamageType.Slashing, "Run away first to change your arrow points.")]
        [TestCase("magic", CombatDamageType.Water, "Run away first to change your element.")]
        public void PointsAndElementStayThroughAFight(string style, CombatDamageType other, string why)
        {
            var session = Fighter();
            var before = session.Combat.DamageTypeOf(style);
            Assert.IsTrue(Start(session, "cave_troll", style), session.Combat.LastMessage);
            Assert.IsFalse(session.Combat.ChooseType(other));
            Assert.AreEqual((before, why), (session.Combat.DamageTypeOf(style), session.Combat.LastMessage));
            Assert.IsTrue(session.Combat.ChooseType(style == "magic" ? CombatDamageType.Slashing : CombatDamageType.Water), "the kind of a class that does not fight is free");
            session.Combat.Stop();
            Assert.IsTrue(session.Combat.ChooseType(other));
            Assert.AreEqual(other, session.Combat.DamageTypeOf(style));
        }

        [Test]
        public void InTheTowerWeaponPointsAndElementChangeOnlyInTheRest()
        {
            var session = Fighter(80);
            session.Tower.Clock = new TowerSimulation.Clock();
            session.Tower.Mark = new ClockMark();
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            Assert.Greater(session.Tower.RestLeft, 0);
            Assert.IsTrue(session.Combat.ChooseType(CombatDamageType.Ice));
            Assert.IsFalse(session.Combat.IsInTheFight("melee", EquipmentSlot.Tool));
            Assert.IsTrue(session.Tower.UseStyle("melee") && session.Tower.UseStyle("magic"), "the class too");
            while (session.Tower.RestLeft > 0) session.Tower.Tick(.25f);
            Assert.IsFalse(session.Tower.UseStyle("melee"));
            Assert.AreEqual(("magic", "magic"), (session.Tower.Style, session.Tower.Fighter.Style));
            Assert.IsFalse(session.Combat.ChooseType(CombatDamageType.Wind));
            Assert.AreEqual("You can change your element after this fight.", session.Combat.LastMessage);
            Assert.IsTrue(session.Combat.IsInTheFight("melee", EquipmentSlot.Tool));
            Assert.AreEqual(CombatDamageType.Ice, session.Combat.Element);
        }

        // ---- Raids ----

        [Test]
        public void TheHostAllowsWhatEveryKindCanDo()
        {
            foreach (var boss in RaidCatalog.Bosses)
            {
                var session = Fighter(boss.Level);
                double most = RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(database, boss);
                foreach (string style in RaidFighter.Styles)
                    foreach (var type in DamageTypes.Of(style))
                    {
                        session.Combat.TakeType(type);
                        for (int phase = 0; phase < boss.Phases; phase++)
                            Assert.LessOrEqual(session.Combat.RaidHit(boss.Foe(phase, boss.Level), style) / session.Combat.RaidHitSeconds(style), most, $"{boss.Name}, part {phase + 1}, {style} {type}");
                    }
            }
        }

        [Test]
        public void AnotherClassIsAdvisedOnlyWhenItBringsWhatSuitsBetter()
        {
            var session = Fighter(30);
            var mirejaw = RaidCatalog.Find("mirejaw"); // blunt, fire, earth / slashing, lightning, wind / piercing, water, ice
            string Advised(int part) => session.Combat.BetterStyle(mirejaw.Foe(part, 30), "melee", _ => true);
            Assert.AreEqual("magic", Advised(0), "his fire");
            Assert.IsNull(Advised(1), "the sword is right");
            Assert.AreEqual("ranged", Advised(2));
            session.Combat.ChooseType(CombatDamageType.Water);
            Assert.AreEqual("magic", Advised(0), "nobody brings blunt, fire or earth now, but his water is not wrong as the sword is");
            session.Combat.ChooseType(CombatDamageType.Lightning);
            session.Combat.ChooseType(CombatDamageType.Slashing);
            Assert.IsNull(Advised(0), "all of them are wrong");
        }

        /// <summary>In the lobby everybody reads where the own kind is right, because nothing can be changed later.</summary>
        [Test]
        public void TheLobbySaysInWhichPartsTheOwnKindIsRight()
        {
            var session = Fighter(99);
            var mirejaw = RaidCatalog.Find("mirejaw");
            string Said(RaidBoss boss, string style) => session.Combat.RightPartsText(boss, style);
            Assert.AreEqual("Your weapon is right in part 2 of 3.", Said(mirejaw, "melee"));
            Assert.AreEqual("Your fire is right in part 1 of 3.", Said(mirejaw, "magic"));
            Assert.AreEqual("Your Needle points are right in part 3 of 3.", Said(mirejaw, "ranged"));
            session.Combat.ChooseType(CombatDamageType.Blunt);
            Assert.AreEqual("Your blunt tips are right in part 1 of 3.", Said(mirejaw, "ranged"));
            Assert.AreEqual("Your weapon is right in parts 1 and 4 of 4.", Said(RaidCatalog.Find("duskwyrm"), "melee"));
            Assert.AreEqual("Your fire is right in part 1 of 3.", Said(RaidCatalog.Giant, "magic"));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                foreach (string style in RaidFighter.Styles)
                    foreach (var type in DamageTypes.Of(style)) { session.Combat.TakeType(type); StringAssert.DoesNotContain("no part", Said(boss, style)); }
        }

        /// <summary>"Blunt tips" are two words and need sentences of their own.</summary>
        [Test]
        public void BluntTipsStandRightInEverySentence()
        {
            var session = Fighter(60);
            var combat = session.Combat;
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Blunt));
            Assert.AreEqual("Your arrows and bolts have blunt tips now.", combat.LastMessage);
            Assert.IsTrue(combat.ChooseType(CombatDamageType.Slashing));
            Assert.AreEqual("Your arrows and bolts have Razor points now.", combat.LastMessage);
            Assert.AreEqual("Your blunt tips are right for it: you hit more often and do 10% more damage.", DamageWords.Matched(DamageWords.Mine("ranged", CombatDamageType.Blunt), TypeMatch.Right));
            Assert.AreEqual("Blunt tips would be right for it.", DamageWords.Better("ranged", CombatDamageType.Blunt, TypeMatch.Right));
            Assert.AreEqual("Razor points would be better.", DamageWords.Better("ranged", CombatDamageType.Slashing, TypeMatch.Plain));
            var ammo = database.FindItem("yew_arrows");
            Assert.AreEqual($"{ammo.DisplayName} with blunt tips", DamageWords.WithPoints(ammo, CombatDamageType.Blunt));
            var shell = Enemies.First(e => e.WeakTo.Contains(CombatDamageType.Blunt) && !e.WeakTo.Contains(CombatDamageType.Piercing) && !e.WeakTo.Contains(CombatDamageType.Slashing));
            Assert.AreEqual("You take blunt tips. They do the most damage here.", BestWeapon.For(session, database, "ranged", shell).Take(session, "ranged"));
            var picker = new Pachari.UI.DamageTypePicker();
            picker.Refresh(combat, "ranged");
            Assert.AreEqual("Blunt\ntips", picker.Q<UnityEngine.UIElements.Button>("arrow-points-blunt").text);
            Assert.AreEqual("Needle\npiercing", picker.Q<UnityEngine.UIElements.Button>("arrow-points-piercing").text);
        }

        /// <summary>Without arrows or bolts the points do nothing. So no sentence says that they are right, and nothing chooses others.</summary>
        [TestCase(false, "arrows", "bow")]
        [TestCase(true, "bolts", "crossbow")]
        public void WithoutArrowsNoSentencePraisesThePoints(bool crossbow, string ammo, string bow)
        {
            var session = Fighter(60);
            var combat = session.Combat;
            var weapon = database.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.IsCrossbow == crossbow && i.CombatPower > 0 && i.RequiredSkillLevel <= 60).OrderBy(i => i.RequiredSkillLevel).First();
            string before = session.Equipment.GetItemId("ranged", EquipmentSlot.Tool);
            session.Equipment.Unequip("ranged", EquipmentSlot.Tool, session.Inventory);
            session.Inventory.Set(before, 0);
            Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Tool, weapon.Id, database, 60));
            session.Inventory.Set(session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo), 0);
            Assert.IsFalse(combat.UsesPoints);
            CombatEnemyDefinition Foe(CombatDamageType weak) => new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false,
                new WeakSpot(15, new[] { weak }, Array.Empty<CombatDamageType>()));
            var mirejaw = RaidCatalog.Find("mirejaw"); // piercing is right in its third part
            foreach (var points in DamageTypes.Hits)
            {
                combat.TakeType(points);
                Assert.AreEqual(($"Without {ammo} your {bow} pierces. That is right for it: you hit more often and do 10% more damage.", true), combat.MatchupText(Foe(CombatDamageType.Piercing), "ranged"));
                Assert.AreEqual(($"Blunt tips would be right for it, but you need {ammo} for that.", false), combat.MatchupText(Foe(CombatDamageType.Blunt), "ranged"));
                Assert.AreEqual($"Without {ammo} your {bow} pierces. That is right in part 3 of 3.", combat.RightPartsText(mirejaw, "ranged"));
                foreach (var dungeon in database.Dungeons)
                {
                    string text = combat.BestTypeText(dungeon, "ranged");
                    Assert.IsTrue(text.Length == 0 || text.StartsWith($"Without {ammo} your {bow} pierces. That is best here.") || text.Contains($", but you need {ammo} for that."), text);
                }
                foreach (var weak in DamageTypes.Hits)
                {
                    var best = BestWeapon.For(session, database, "ranged", Foe(weak));
                    Assert.IsFalse(best.NewType, "points that do nothing are not changed");
                    string said = best.Take(session, "ranged");
                    foreach (var any in DamageTypes.Hits) StringAssert.DoesNotContain(DamageWords.Tips(any), said);
                    Assert.AreEqual(points, combat.ArrowPoints);
                }
                var picker = new Pachari.UI.DamageTypePicker();
                picker.Refresh(combat, "ranged");
                Assert.AreEqual(points != CombatDamageType.Piercing, picker.Query<Label>().ToList().Any(l => l.style.display != DisplayStyle.None && l.text == $"Without {ammo} your {bow} pierces, whatever you choose here."));
            }
            // A better weapon from the bank is still offered, without a word about points.
            var strong = database.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.IsCrossbow == crossbow && i.RequiredSkillLevel <= 60).OrderByDescending(i => i.CombatPower).First();
            session.Inventory.Set(strong.Id, 1);
            Assert.AreEqual($"You take your {strong.DisplayName}. It does the most damage here.", BestWeapon.For(session, database, "ranged", Foe(CombatDamageType.Piercing)).Take(session, "ranged"));
        }

        /// <summary>A mage has the six elements always at hand: no window.</summary>
        [Test]
        public void TheSixElementsAreButtonsUnderTheGear()
        {
            var session = Fighter(60);
            var picker = new Pachari.UI.DamageTypePicker();
            picker.Refresh(session.Combat, "magic");
            var buttons = DamageTypes.Elements.Select(e => picker.Q<UnityEngine.UIElements.Button>("element-" + DamageWords.Of(e))).ToList();
            Assert.AreEqual(6, buttons.Count(b => b != null));
            CollectionAssert.AreEqual(DamageTypes.Elements.Select(DamageWords.Name), buttons.Select(b => b.text));
            session.Combat.ChooseType(CombatDamageType.Ice);
            picker.Refresh(session.Combat, "magic");
            Assert.AreEqual("Ice", buttons.Single(b => b.ClassListContains("damage-type__chosen")).text);
            Assert.IsTrue(Start(session, "cave_troll", "magic"), session.Combat.LastMessage);
            picker.Refresh(session.Combat, "magic");
            Assert.IsTrue(buttons.All(b => !b.enabledSelf), "not in a fight");
        }

        // ---- "Take my best" ----

        [Test]
        public void TakeMyBestTakesWeaponPointsAndElement()
        {
            var session = Fighter(60);
            foreach (var spear in database.GearFor("melee", EquipmentSlot.Tool).Where(i => i.IsSpear() && i.RequiredSkillLevel <= 60)) session.Inventory.Set(spear.Id, 1);
            var pierced = Enemies.First(e => e.WeakTo.Contains(CombatDamageType.Piercing) && !e.WeakTo.Contains(CombatDamageType.Slashing));
            var best = BestWeapon.For(session, database, "melee", pierced);
            Assert.AreEqual((true, CombatDamageType.Piercing), (best.NewWeapon, best.Type));
            string said = best.Take(session, "melee");
            Assert.AreEqual($"You take your {best.Weapon.DisplayName}. It does the most damage here. It needs both hands, so your shield is in your bank.", said);
            Assert.AreEqual(best.Weapon.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.AreEqual(BestWeapon.AlreadyText, BestWeapon.For(session, database, "melee", pierced).Take(session, "melee"));

            var watery = Enemies.First(e => e.WeakTo.Contains(CombatDamageType.Water) && !e.WeakTo.Contains(CombatDamageType.Fire));
            Assert.AreEqual("You take water. It does the most damage here.", BestWeapon.For(session, database, "magic", watery).Take(session, "magic"));
            Assert.AreEqual(CombatDamageType.Water, session.Combat.Element);
            var slashed = Enemies.First(e => e.WeakTo.Contains(CombatDamageType.Slashing) && !e.WeakTo.Contains(CombatDamageType.Piercing));
            Assert.AreEqual("You take Razor points. They do the most damage here.", BestWeapon.For(session, database, "ranged", slashed).Take(session, "ranged"));

            Assert.IsTrue(Start(session, "cave_troll", "magic"), session.Combat.LastMessage);
            session.Combat.TakeType(CombatDamageType.Fire);
            Assert.AreEqual(CombatManager.StopToChangeText, BestWeapon.For(session, database, "magic", watery).Take(session, "magic"));
            Assert.AreEqual(CombatDamageType.Fire, session.Combat.Element, "nothing changes in a fight");
        }

        [Test]
        public void ForADungeonTheKindCountsThatIsRightForMostOfIt()
        {
            var session = Fighter(99);
            foreach (var dungeon in database.Dungeons)
                foreach (string style in RaidFighter.Styles)
                {
                    Assert.IsNotNull(BestWeapon.For(session, database, style, dungeon), dungeon.Id);
                    string text = session.Combat.BestTypeText(dungeon, style);
                    StringAssert.IsMatch(@"^Best here: (blunt tips|\w+( points)?)\. Right for \d of \d\.$", text, $"{dungeon.Id}, {style}");
                    if (style == "melee" && !NewMaces.IsOn) StringAssert.DoesNotContain("blunt", text, "there is no blunt weapon in the game yet");
                }
        }

        // ---- Saves ----

        private GameSession Reload(GameSession session, Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change?.Invoke(data);
            return GameSession.FromSave(0, data, database);
        }

        [Test]
        public void PointsAndElementAreSavedAndAnOldSaveHasNeedleAndFire()
        {
            var session = Fighter();
            session.Combat.ChooseType(CombatDamageType.Blunt);
            session.Combat.ChooseType(CombatDamageType.Lightning);
            var again = Reload(session);
            Assert.AreEqual((CombatDamageType.Blunt, CombatDamageType.Lightning), (again.Combat.ArrowPoints, again.Combat.Element));
            CollectionAssert.DoesNotContain(again.LoadNotes, CombatManager.TypesNote);
            foreach (string missing in new[] { null, "", "Frost", "Melee", "99" })
            {
                var old = Reload(session, d => { d.arrowPoints = d.element = missing; d.damageTypesTold = false; });
                Assert.AreEqual((CombatDamageType.Piercing, CombatDamageType.Fire), (old.Combat.ArrowPoints, old.Combat.Element), missing);
                Assert.AreEqual(1, old.LoadNotes.Count(n => n == CombatManager.TypesNote), "told once");
            }
            Assert.IsFalse(Reload(GameSession.CreateNew(0, "New", DateTime.UtcNow, database), d => d.damageTypesTold = false).LoadNotes.Contains(CombatManager.TypesNote), "nobody who has not fought yet");
        }

        [Test]
        public void AGearSetKeepsItsPointsOrElement()
        {
            var session = Fighter();
            session.Combat.ChooseType(CombatDamageType.Slashing);
            session.Combat.ChooseType(CombatDamageType.Earth);
            var archer = session.GearSets.SaveNew("ranged");
            var mage = session.GearSets.SaveNew("magic");
            session.GearSets.SaveNew("melee");
            session.Combat.ChooseType(CombatDamageType.Piercing);
            session.Combat.ChooseType(CombatDamageType.Ice);
            Assert.IsFalse(session.GearSets.IsWorn(archer));
            Assert.AreEqual($"You now wear {archer.Name}.", session.GearSets.Wear(archer).Text);
            Assert.AreEqual((CombatDamageType.Slashing, CombatDamageType.Ice), (session.Combat.ArrowPoints, session.Combat.Element));
            Assert.IsTrue(session.GearSets.IsWorn(archer));

            var again = Reload(session);
            CollectionAssert.AreEqual(new[] { CombatDamageType.Slashing, CombatDamageType.Earth }, again.GearSets.All.Where(s => s.Style != "melee").Select(s => s.DamageType));
            var old = Reload(session, d => d.gearSets.ForEach(s => s.damageType = null));
            CollectionAssert.AreEqual(session.GearSets.All.Select(s => (s.Name, s.Pieces.Count)), old.GearSets.All.Select(s => (s.Name, s.Pieces.Count)), "nothing is lost");
            CollectionAssert.AreEqual(new[] { CombatDamageType.Piercing, CombatDamageType.Fire }, old.GearSets.All.Where(s => s.Style != "melee").Select(s => s.DamageType));

            Assert.IsTrue(Start(session, "cave_troll", "magic"), session.Combat.LastMessage);
            StringAssert.Contains("Run away first to change your element.", session.GearSets.Wear(mage).Text);
            Assert.AreEqual(CombatDamageType.Ice, session.Combat.Element);
        }

        // ---- Words ----

        [Test]
        public void TheWordsAreThoseOfThePlan()
        {
            var both = new[] { CombatDamageType.Slashing, CombatDamageType.Piercing, CombatDamageType.Ice };
            var magic = DamageTypes.Elements.Prepend(CombatDamageType.Blunt).ToArray();
            Assert.AreEqual("Weak to slashing, piercing and ice.", DamageWords.WeakTo(both));
            Assert.AreEqual("Weak to blunt and any magic.", DamageWords.WeakTo(magic));
            Assert.AreEqual("blunt and any magic but fire", DamageWords.Kinds(magic.Where(t => t != CombatDamageType.Fire)));
            Assert.AreEqual("everything", DamageWords.Kinds(DamageTypes.Hits.Concat(DamageTypes.Elements)));
            Assert.AreEqual("Your weapon is right for it: you hit more often and do 10% more damage.", DamageWords.Matched(DamageWords.Mine("melee", CombatDamageType.Slashing), TypeMatch.Right));
            Assert.AreEqual("Your Needle points are wrong for it: you hit less often and do 10% less damage.", DamageWords.Matched(DamageWords.Mine("ranged", CombatDamageType.Piercing), TypeMatch.Wrong));
            Assert.AreEqual("Your fire is wrong for it: you hit less often and do 10% less damage.", DamageWords.Matched(DamageWords.Mine("magic", CombatDamageType.Fire), TypeMatch.Wrong));
            Assert.AreEqual("Water would be right for it.", DamageWords.Better("magic", CombatDamageType.Water, TypeMatch.Right));
            Assert.AreEqual("A piercing weapon would be right for it.", DamageWords.Better("melee", CombatDamageType.Piercing, TypeMatch.Right));
            var ammo = database.AllItems.First(i => i.IsAmmo && !i.IsBoltAmmo);
            Assert.AreEqual($"{ammo.DisplayName} with Razor points", DamageWords.WithPoints(ammo, CombatDamageType.Slashing));
            Assert.AreEqual("Blunt tips", DamageWords.BluntPoints, "as the owner wants it");
            foreach (var type in DamageTypes.Elements) StringAssert.DoesNotContain("frost", DamageWords.Of(type));
        }
    }
}
