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
                double Now(CombatDamageType type) => 1 + DamageTypes.Bonus(enemy.WeakTo, type) / 100.0;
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
                Assert.IsTrue(enemy.WeakTo.Any(w => DamageTypes.IsHit(w.Type)), $"{enemy.Id}: no hit");
                Assert.IsTrue(enemy.WeakTo.Any(w => DamageTypes.IsElement(w.Type)), $"{enemy.Id}: no element");
                Assert.IsTrue(enemy.WeakTo.All(w => w.Percent is DamageTypes.Strong or DamageTypes.Small), enemy.Id);
                CollectionAssert.AllItemsAreUnique(enemy.WeakTo.Select(w => w.Type), enemy.Id);
                StringAssert.EndsWith(".", WeakSpots.WhyOf(enemy.Id), enemy.Id);
                StringAssert.Contains("eak to ", DamageWords.WeakTo(enemy.WeakTo), enemy.Id);
            }
            foreach (var element in DamageTypes.Elements)
                Assert.GreaterOrEqual(Enemies.Count(e => !DamageTypes.IsAnyMagic(e.WeakTo) && DamageTypes.Bonus(e.WeakTo, element) > 0), 9, $"enemies of its own for {element}");
        }

        [Test]
        public void TheRightKindDoesMoreAndTheWrongOneCostsNothing()
        {
            var session = Fighter();
            CombatEnemyDefinition Foe(params DamageWeakness[] weak) => new("dummy", "Dummy", 60, 1000, 10, 10, 10, CombatDamageType.Melee, 2f, 1, null, null, false, weak);
            foreach (var (style, right) in new[] { ("melee", CombatDamageType.Slashing), ("ranged", CombatDamageType.Piercing), ("magic", CombatDamageType.Fire) })
            {
                double none = session.Combat.RaidHit(Foe(), style);
                Assert.AreEqual(1.3, session.Combat.RaidHit(Foe(new DamageWeakness(right, 30)), style) / none, .02, style);
                Assert.AreEqual(1.2, session.Combat.RaidHit(Foe(new DamageWeakness(right, 20)), style) / none, .02, style);
                Assert.AreEqual(none, session.Combat.RaidHit(Foe(new DamageWeakness(CombatDamageType.Blunt, 30), new DamageWeakness(CombatDamageType.Water, 30)), style), style);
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
                Assert.AreEqual(weapon.IsSpear() ? CombatDamageType.Piercing : weapon.IsMace() ? CombatDamageType.Blunt : CombatDamageType.Slashing, weapon.HitType(), weapon.Id);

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
            while (session.Tower.RestLeft > 0) session.Tower.Tick(.25f);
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
        public void AnotherClassIsAdvisedOnlyWhenItBringsWhatIsRight()
        {
            var session = Fighter(30);
            var mirejaw = RaidCatalog.Find("mirejaw"); // blunt, fire, earth / slashing, lightning, wind / piercing, water, ice
            session.Raids.UseStyle("melee");
            Assert.AreEqual("magic", session.Raids.AdvisedStyle(mirejaw, 0), "his fire");
            Assert.IsNull(session.Raids.AdvisedStyle(mirejaw, 1), "the sword is right");
            Assert.AreEqual("ranged", session.Raids.AdvisedStyle(mirejaw, 2));
            session.Combat.ChooseType(CombatDamageType.Water);
            Assert.IsNull(session.Raids.AdvisedStyle(mirejaw, 0), "nobody brings blunt, fire or earth now");
        }

        // ---- "Take my best" ----

        [Test]
        public void TakeMyBestTakesWeaponPointsAndElement()
        {
            var session = Fighter(60);
            foreach (var spear in database.GearFor("melee", EquipmentSlot.Tool).Where(i => i.IsSpear() && i.RequiredSkillLevel <= 60)) session.Inventory.Set(spear.Id, 1);
            var pierced = Enemies.First(e => DamageTypes.Bonus(e.WeakTo, CombatDamageType.Piercing) == 30 && DamageTypes.Bonus(e.WeakTo, CombatDamageType.Slashing) == 0);
            var best = BestWeapon.For(session, database, "melee", pierced);
            Assert.AreEqual((true, CombatDamageType.Piercing), (best.NewWeapon, best.Type));
            string said = best.Take(session, "melee");
            Assert.AreEqual($"You take your {best.Weapon.DisplayName}. It does the most damage here. It needs both hands, so your shield is in your bank.", said);
            Assert.AreEqual(best.Weapon.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.AreEqual(BestWeapon.AlreadyText, BestWeapon.For(session, database, "melee", pierced).Take(session, "melee"));

            var watery = Enemies.First(e => DamageTypes.Bonus(e.WeakTo, CombatDamageType.Water) > 0 && DamageTypes.Bonus(e.WeakTo, CombatDamageType.Fire) == 0);
            Assert.AreEqual("You take water. It does the most damage here.", BestWeapon.For(session, database, "magic", watery).Take(session, "magic"));
            Assert.AreEqual(CombatDamageType.Water, session.Combat.Element);
            var slashed = Enemies.First(e => DamageTypes.Bonus(e.WeakTo, CombatDamageType.Slashing) == 30 && DamageTypes.Bonus(e.WeakTo, CombatDamageType.Piercing) == 0);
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
                    StringAssert.IsMatch(@"^Best here: \w+( points)?\. Right for \d of \d\.$", text, $"{dungeon.Id}, {style}");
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
            var both = new[] { new DamageWeakness(CombatDamageType.Slashing, 30), new DamageWeakness(CombatDamageType.Piercing, 20), new DamageWeakness(CombatDamageType.Ice, 20) };
            var magic = DamageTypes.Weak(30, DamageTypes.Elements.ToArray()).Append(new DamageWeakness(CombatDamageType.Blunt, 20)).ToArray();
            Assert.AreEqual("Weak to slashing. A little weak to piercing and ice.", DamageWords.WeakTo(both));
            Assert.AreEqual("Weak to any magic. A little weak to blunt.", DamageWords.WeakTo(magic));
            Assert.AreEqual("slashing, piercing and ice", DamageWords.Kinds(both));
            Assert.AreEqual("everything", DamageWords.Kinds(DamageTypes.Everything(30)));
            Assert.AreEqual("Your weapon is right for it: 30% more damage.", DamageWords.Right("melee", CombatDamageType.Slashing, both));
            Assert.AreEqual("Your Needle points are right for it: 20% more damage.", DamageWords.Right("ranged", CombatDamageType.Piercing, both));
            Assert.AreEqual("Your ice is right for it: 20% more damage.", DamageWords.Right("magic", CombatDamageType.Ice, both));
            Assert.AreEqual("Any element is right here: 30% more damage.", DamageWords.Right("magic", CombatDamageType.Wind, magic));
            Assert.AreEqual("Nothing is lost. Water would do 20% more.", DamageWords.Better("magic", new DamageWeakness(CombatDamageType.Water, 20)));
            Assert.AreEqual("Nothing is lost. A piercing weapon would do 20% more.", DamageWords.Better("melee", new DamageWeakness(CombatDamageType.Piercing, 20)));
            var ammo = database.AllItems.First(i => i.IsAmmo && !i.IsBoltAmmo);
            Assert.AreEqual($"{ammo.DisplayName} with Razor points", DamageWords.WithPoints(ammo, CombatDamageType.Slashing));
            CollectionAssert.DoesNotContain(new[] { "Hammer", "Crusher", "Knuckle", "Ram", "Stone" }, DamageWords.BluntPoints);
            foreach (var type in DamageTypes.Elements) StringAssert.DoesNotContain("frost", DamageWords.Of(type));
        }
    }
}
