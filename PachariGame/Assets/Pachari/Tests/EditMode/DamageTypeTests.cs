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
    /// Slashing, piercing, blunt and the six elements: what every enemy is weak to, what the player hits with, and when it can be changed. All of it while
    /// enemies do not dodge (<see cref="EnemiesDodge"/>); EnemiesDodgeTests looks at the other rule.
    /// </summary>
    public class DamageTypeTests
    {
        private SkillDatabase database;
        private bool wasOn;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            (wasOn, EnemiesDodge.IsOn) = (EnemiesDodge.IsOn, false);
        }

        [TearDown] public void TearDown() => EnemiesDodge.IsOn = wasOn;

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

        // Weak to and strong against until December 26, 2026: melee, ranged, magic (g), fire, earth or nothing.
        private const string Before =
            "goblin_scout:gm duskcap:rg mind_goblin:rg thorn_boar:gm moss_beetle:me bristlecomb:rm gloam_ox:gr veil_crow:mg pale_goose:rm night_ram:gr " +
            "bandit_scout:mr trail_archer:mr iron_hound:rm hobgoblin_brute:rm scarlet_duelist:gm marsh_wolf:rg ember_wisp:mg bloodwing:mr boglurker:fe mire_toad:ge " +
            "echo_bat:mr cave_troll:gr garnet_sting:gm crystal_golem:rg blind_maw:re cinder_ram:gm ash_drake:rf kilnback:rf ash_elemental:mg ash_harpy:mr " +
            "bell_crab:gm reef_marauder:gr veil_jelly:rg tide_serpent:mr tide_guard:mr dusk_bloom:rg thorn_treant:fe briar_ranger:mr moon_stag:mg frost_owl:rg " +
            "obsidian_golem:ge basalt_gargoyle:me blackguard:rm dusk_wraith:eg brass_bull:gm rift_eye:rg void_stalker:mr veil_magus:mr night_drake:rf void_weaver:gm " +
            "dawn_griffin:mr star_tyrant:rg star_sentinel:rg stellar_colossus:ge ancient_dragon:rf hobgoblin_chief:gm geode_warden:ge kiln_king:rf drowned_crown:rg " +
            "windup_mouse:gm tin_soldier:gr cuckoo_sentry:mr music_box_dancer:rg clock_king:gm white_stag:mg antler_saint:me snow_shade:rg frozen_squire:gm " +
            "icebone_archer:mr glacier_golem:rm winter_king:me eclipse_queen:rg sun_scarab:rm dune_viper:mr linen_guardian:gm jackal_lancer:rm sun_queen:gf " +
            "astral_hydra:rf hollow_sovereign:mr";

        [Test]
        public void NoSwordNoBowAndNoStaffDoesLessThanBeforeAnywhere()
        {
            var before = Before.Split(' ').Select(p => p.Split(':')).ToDictionary(p => p[0], p => p[1]);
            CollectionAssert.AreEquivalent(before.Keys, Enemies.Select(e => e.Id));
            foreach (var enemy in Enemies)
            {
                double Was(char mine) => before[enemy.Id][0] == mine ? 1.3 : before[enemy.Id][1] == mine ? .8 : 1;
                double Now(CombatDamageType type) => 1 + enemy.Spot.Bonus(type) / 100.0;
                Assert.GreaterOrEqual(Now(CombatDamageType.Slashing), Was('m'), $"{enemy.Id}: a sword or a greatsword");
                Assert.GreaterOrEqual(Now(CombatDamageType.Piercing), Was('r'), $"{enemy.Id}: a bow or a crossbow with the points it starts with");
                foreach (var element in DamageTypes.Elements) Assert.GreaterOrEqual(Now(element), Was('g'), $"{enemy.Id}: {element}");
            }
        }

        [Test]
        public void EveryEnemyHasSomethingForEveryClassAndOneLineWhy()
        {
            foreach (var enemy in Enemies)
            {
                Assert.IsTrue(WeakSpots.Knows(enemy.Id), enemy.Id);
                Assert.IsTrue(enemy.WeakTo.Any(DamageTypes.IsHit), $"{enemy.Id}: no hit");
                Assert.IsTrue(enemy.WeakTo.Any(DamageTypes.IsElement), $"{enemy.Id}: no element");
                Assert.IsTrue(enemy.WeakTo.All(w => enemy.Spot.Bonus(w) is WeakSpots.Strong or WeakSpots.Small), enemy.Id);
                Assert.IsFalse(enemy.Spot.CanBeMissed, enemy.Id);
                CollectionAssert.AllItemsAreUnique(enemy.WeakTo, enemy.Id);
                StringAssert.EndsWith(".", enemy.Spot.Why, enemy.Id);
                StringAssert.Contains("eak to ", DamageWords.WeakTo(enemy.Spot), enemy.Id);
            }
            foreach (var element in DamageTypes.Elements)
                Assert.GreaterOrEqual(Enemies.Count(e => !DamageTypes.Elements.All(e.WeakTo.Contains) && e.Spot.Bonus(element) > 0), 9, $"enemies of its own for {element}");
        }

        [Test]
        public void TheRightKindDoesMoreAndTheWrongOneCostsNothing()
        {
            var session = Fighter();
            CombatEnemyDefinition Foe(params (CombatDamageType, int)[] weak) => new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, new WeakSpot(weak));
            foreach (var (style, right) in new[] { ("melee", CombatDamageType.Slashing), ("ranged", CombatDamageType.Piercing), ("magic", CombatDamageType.Fire) })
            {
                double none = session.Combat.RaidHit(Foe(), style);
                Assert.AreEqual(1.3, session.Combat.RaidHit(Foe((right, 30)), style) / none, .02, style);
                Assert.AreEqual(1.2, session.Combat.RaidHit(Foe((right, 20)), style) / none, .02, style);
                Assert.AreEqual(none, session.Combat.RaidHit(Foe((CombatDamageType.Blunt, 30), (CombatDamageType.Water, 30)), style), style);
            }
        }

        // ---- What the player hits with ----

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

        [TestCase("ranged", CombatDamageType.Slashing, "Razor points from the next enemy on.")]
        [TestCase("magic", CombatDamageType.Water, "Water from the next enemy on.")]
        public void PointsAndElementStayThroughAFight(string style, CombatDamageType other, string why)
        {
            var session = Fighter();
            var before = session.Combat.DamageTypeOf(style);
            Assert.IsTrue(Start(session, "cave_troll", style), session.Combat.LastMessage);
            Assert.IsTrue(session.Combat.ChooseType(other));
            Assert.AreEqual((before, other, why), (session.Combat.DamageTypeOf(style), session.Combat.NextType(style).GetValueOrDefault(), session.Combat.LastMessage));
            Assert.IsTrue(session.Combat.ChooseType(style == "magic" ? CombatDamageType.Slashing : CombatDamageType.Water), "the kind of a class that does not fight is free");
            Assert.IsTrue(session.Combat.ChooseType(before));
            Assert.AreEqual((before, (CombatDamageType?)null), (session.Combat.DamageTypeOf(style), session.Combat.NextType(style)), "taken back");
            Assert.IsTrue(session.Combat.ChooseType(other));
            session.Combat.Stop();
            Assert.AreEqual((other, (CombatDamageType?)null), (session.Combat.DamageTypeOf(style), session.Combat.NextType(style)), "at once when the fight is over");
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
            Assert.IsTrue(session.Combat.ChooseType(CombatDamageType.Wind));
            StringAssert.StartsWith("Wind from the next enemy on.", session.Combat.LastMessage);
            Assert.IsTrue(session.Combat.IsInTheFight("melee", EquipmentSlot.Tool));
            Assert.AreEqual(CombatDamageType.Ice, session.Combat.Element);
            for (int i = 0; i < 40000 && session.Tower.Floor.Number == 1; i++) session.Tower.Tick(.25f);
            Assert.AreEqual((2, CombatDamageType.Wind), (session.Tower.Floor.Number, session.Combat.Element), "on the next floor");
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
        public void AnotherClassIsAdvisedOnlyWhenItBringsWhatIsRight()
        {
            var session = Fighter(30);
            var mirejaw = RaidCatalog.Find("mirejaw"); // blunt, fire, earth / slashing, lightning, wind / piercing, water, ice
            string Advised(int part) => session.Combat.BetterStyle(mirejaw.Foe(part, 30), "melee", _ => true);
            Assert.AreEqual("magic", Advised(0), "his fire");
            Assert.IsNull(Advised(1), "the sword is right");
            Assert.AreEqual("ranged", Advised(2));
            session.Combat.ChooseType(CombatDamageType.Water);
            Assert.IsNull(Advised(0), "nobody brings blunt, fire or earth now");
        }

        /// <summary>In the lobby everybody reads which parts are weak to the own kind, because nothing can be changed later.</summary>
        [Test]
        public void TheLobbySaysWhichPartsAreWeakToTheOwnKind()
        {
            var session = Fighter(99);
            var mirejaw = RaidCatalog.Find("mirejaw");
            string Said(RaidBoss boss, string style) => session.Combat.RightPartsText(boss, style);
            Assert.AreEqual("Weak to slashing in part 2 of 3.", Said(mirejaw, "melee"));
            Assert.AreEqual("Weak to fire in part 1 of 3.", Said(mirejaw, "magic"));
            Assert.AreEqual("Weak to piercing in part 3 of 3.", Said(mirejaw, "ranged"));
            session.Combat.ChooseType(CombatDamageType.Blunt);
            Assert.AreEqual("Weak to blunt in part 1 of 3.", Said(mirejaw, "ranged"));
            Assert.AreEqual("Weak to slashing in parts 1 and 4 of 4.", Said(RaidCatalog.Find("duskwyrm"), "melee"));
            Assert.AreEqual("Weak to fire in part 1 of 3.", Said(RaidCatalog.Giant, "magic"));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
                foreach (string style in RaidFighter.Styles)
                    foreach (var type in DamageTypes.Of(style)) { session.Combat.TakeType(type); StringAssert.DoesNotContain("No part", Said(boss, style)); }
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
            var weak = new WeakSpot(new[] { (CombatDamageType.Blunt, 30), (CombatDamageType.Slashing, 20) });
            Assert.AreEqual("Your blunt tips are right for it: 30% more damage.", DamageWords.Right("ranged", CombatDamageType.Blunt, weak));
            Assert.AreEqual("Nothing is lost. Blunt tips would do 30% more.", DamageWords.Better("ranged", CombatDamageType.Blunt, weak));
            Assert.AreEqual("Nothing is lost. Razor points would do 20% more.", DamageWords.Better("ranged", CombatDamageType.Slashing, weak));
            var ammo = database.FindItem("yew_arrows");
            Assert.AreEqual($"{ammo.DisplayName} with blunt tips", DamageWords.WithPoints(ammo, CombatDamageType.Blunt));
            var shell = Enemies.First(e => e.Spot.Bonus(CombatDamageType.Blunt) > 0 && e.Spot.Bonus(CombatDamageType.Piercing) == 0 && e.Spot.Bonus(CombatDamageType.Slashing) == 0);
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
            Assert.IsFalse(combat.UsesChoice("ranged"));
            CombatEnemyDefinition Foe(CombatDamageType weak) => new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, new WeakSpot(new[] { (weak, 30) }));
            var mirejaw = RaidCatalog.Find("mirejaw"); // piercing is right in its third part
            foreach (var points in DamageTypes.Hits)
            {
                combat.TakeType(points);
                Assert.AreEqual(($"Without {ammo} your {bow} pierces. That is right for it: 30% more damage.", true), combat.MatchupText(Foe(CombatDamageType.Piercing), "ranged"));
                Assert.AreEqual(($"Blunt tips would do 30% more, but you need {ammo} for that.", false), combat.MatchupText(Foe(CombatDamageType.Blunt), "ranged"));
                Assert.AreEqual($"Without {ammo} your {bow} pierces. Weak to piercing in part 3 of 3.", combat.RightPartsText(mirejaw, "ranged"));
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
            string Named(UnityEngine.UIElements.Button button) => button.text.Split('\n')[0];
            CollectionAssert.AreEqual(DamageTypes.Elements.Select(DamageWords.Name), buttons.Select(Named), "and below it how many runes there are (RuneTests)");
            session.Combat.ChooseType(CombatDamageType.Ice);
            picker.Refresh(session.Combat, "magic");
            Assert.AreEqual("Ice", Named(buttons.Single(b => b.ClassListContains("damage-type__chosen"))));
            Assert.IsTrue(Start(session, "cave_troll", "magic"), session.Combat.LastMessage);
            picker.Refresh(session.Combat, "magic");
            Assert.IsTrue(buttons.All(b => b.enabledSelf), "also in a fight: then it counts from the next enemy on");
        }

        // ---- "Take my best" ----

        [Test]
        public void TakeMyBestTakesWeaponPointsAndElement()
        {
            var session = Fighter(60);
            foreach (var spear in database.GearFor("melee", EquipmentSlot.Tool).Where(i => i.IsSpear() && i.RequiredSkillLevel <= 60)) session.Inventory.Set(spear.Id, 1);
            var pierced = Enemies.First(e => e.Spot.Bonus(CombatDamageType.Piercing) == 30 && e.Spot.Bonus(CombatDamageType.Slashing) == 0);
            var best = BestWeapon.For(session, database, "melee", pierced);
            Assert.AreEqual((true, CombatDamageType.Piercing), (best.NewWeapon, best.Type));
            string said = best.Take(session, "melee");
            Assert.AreEqual($"You take your {best.Weapon.DisplayName}. It does the most damage here. It needs both hands, so your shield is in your bank.", said);
            Assert.AreEqual(best.Weapon.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.AreEqual(BestWeapon.AlreadyText, BestWeapon.For(session, database, "melee", pierced).Take(session, "melee"));

            var watery = Enemies.First(e => e.Spot.Bonus(CombatDamageType.Water) > 0 && e.Spot.Bonus(CombatDamageType.Fire) == 0);
            Assert.AreEqual("You take water. It does the most damage here.", BestWeapon.For(session, database, "magic", watery).Take(session, "magic"));
            Assert.AreEqual(CombatDamageType.Water, session.Combat.Element);
            var slashed = Enemies.First(e => e.Spot.Bonus(CombatDamageType.Slashing) == 30 && e.Spot.Bonus(CombatDamageType.Piercing) == 0);
            Assert.AreEqual("You take Razor points. They do the most damage here.", BestWeapon.For(session, database, "ranged", slashed).Take(session, "ranged"));

            Assert.IsTrue(Start(session, "cave_troll", "magic"), session.Combat.LastMessage);
            session.Combat.TakeType(CombatDamageType.Fire);
            Assert.AreEqual("You take water from the next enemy on. It does the most damage here.", BestWeapon.For(session, database, "magic", watery).Take(session, "magic"));
            Assert.AreEqual((CombatDamageType.Fire, CombatDamageType.Water), (session.Combat.Element, session.Combat.NextType("magic").GetValueOrDefault()));
            Assert.AreEqual(BestWeapon.AlreadyText, BestWeapon.For(session, database, "magic", watery).Take(session, "magic"), "what waits counts");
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
                    StringAssert.IsMatch(@"^Best here: (blunt tips|\w+( points)?)\. \d of \d (is|are) weak to it\.$", text, $"{dungeon.Id}, {style}");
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
            Assert.AreEqual($"You now wear {mage.Name}. Earth from the next enemy on.", session.GearSets.Wear(mage).Text);
            Assert.AreEqual((CombatDamageType.Ice, true), (session.Combat.Element, session.GearSets.IsWorn(mage)));
        }

        // ---- Words ----

        [Test]
        public void TheWordsAreThoseOfThePlan()
        {
            var both = new WeakSpot(new[] { (CombatDamageType.Slashing, 30), (CombatDamageType.Piercing, 20), (CombatDamageType.Ice, 20) });
            var magic = new WeakSpot(DamageTypes.Elements.Select(e => (e, 30)).Append((CombatDamageType.Blunt, 20)).ToArray());
            Assert.AreEqual("Weak to slashing. A little weak to piercing and ice.", DamageWords.WeakTo(both));
            Assert.AreEqual("Weak to any magic. A little weak to blunt.", DamageWords.WeakTo(magic));
            Assert.AreEqual("slashing, piercing and ice", DamageWords.Kinds(both.Right));
            Assert.AreEqual("everything", DamageWords.Kinds(DamageTypes.Hits.Concat(DamageTypes.Elements)));
            Assert.AreEqual("Your weapon is right for it: 30% more damage.", DamageWords.Right("melee", CombatDamageType.Slashing, both));
            Assert.AreEqual("Your Needle points are right for it: 20% more damage.", DamageWords.Right("ranged", CombatDamageType.Piercing, both));
            Assert.AreEqual("Your ice is right for it: 20% more damage.", DamageWords.Right("magic", CombatDamageType.Ice, both));
            Assert.AreEqual("Any element is right here: 30% more damage.", DamageWords.Right("magic", CombatDamageType.Wind, magic));
            Assert.AreEqual("Nothing is lost. Ice would do 20% more.", DamageWords.Better("magic", CombatDamageType.Ice, both));
            Assert.AreEqual("Nothing is lost. A piercing weapon would do 20% more.", DamageWords.Better("melee", CombatDamageType.Piercing, both));
            Assert.AreEqual("", DamageWords.ElementAndDodge(both));
            var ammo = database.AllItems.First(i => i.IsAmmo && !i.IsBoltAmmo);
            Assert.AreEqual($"{ammo.DisplayName} with Razor points", DamageWords.WithPoints(ammo, CombatDamageType.Slashing));
            Assert.AreEqual("Blunt tips", DamageWords.BluntPoints, "as the owner wants it");
            foreach (var type in DamageTypes.Elements) StringAssert.DoesNotContain("frost", DamageWords.Of(type));
        }
    }
}
