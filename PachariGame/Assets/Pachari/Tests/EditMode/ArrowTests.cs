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
    /// Stone arrows are what a bow does, every better kind adds 2%, and without any an archer shoots makeshift ones for half the damage. Every shot takes
    /// one. How strong an archer is beside the others stands in ClassBalanceTests. Nothing is called safe that is only safe while the arrows last.
    /// </summary>
    public class ArrowTests
    {
        private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static IEnumerable<string> DungeonIds => Database().Dungeons.Select(d => d.Id);
        private static CombatEnemyDefinition Foe(int level, int armour = 5) => new("even", "Even", level, 1000, 10, 10, 10, CombatDamageType.Neutral, 3, armour, null);
        private static readonly string[] Arrows = "wood_arrow birch_arrows oak_arrows yew_arrows maple_arrows ash_arrows redwood_arrows cedar_arrows ironwood_arrows elderwood_arrows worldheart_arrows".Split(' ');
        private static readonly string[] Bolts = "pine_bolts birch_bolts oak_bolts yew_bolts maple_bolts ash_bolts redwood_bolts cedar_bolts ironwood_bolts elderwood_bolts worldheart_bolts".Split(' ');

        private static GameSession Archer(int level, string ammo, long count, bool crossbow = false)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, level);
            foreach (string old in session.Inventory.Slots.Where(id => db.FindItem(id) is { IsAmmo: true, IsRune: false }).ToList()) session.Inventory.Set(old, 0);
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
            if (crossbow)
            {
                var weapon = db.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.IsCrossbow && i.RequiredSkillLevel <= level && db.Get("woodworking").Actions.Any(a => a?.Item == i)).OrderByDescending(i => i.CombatPower).First();
                session.Equipment.Unequip("ranged", EquipmentSlot.Tool, session.Inventory);
                Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Tool, weapon.Id, db, level));
            }
            if (ammo == null) return session;
            Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Ammo, ammo, db, 99), ammo);
            session.Inventory.Set(ammo, count);
            return session;
        }

        // ---- The damage ----

        [Test]
        public void StoneAddsNothingAndEveryBetterKindTwoPercent()
        {
            var db = Database();
            for (int i = 0; i < Arrows.Length; i++)
                foreach (string id in new[] { Arrows[i], Bolts[i] }) Assert.AreEqual(2 * i, db.FindItem(id).AmmoDamagePercent, id);
            foreach (string first in new[] { Arrows[0], Bolts[0] }) Assert.AreEqual(1, db.FindItem(first).RequiredSkillLevel, "for the first bow and the first crossbow");
        }

        /// <summary>With the same bow and the same arrows a level more is never a weaker hit, although the archer's own part goes up and down.</summary>
        [Test]
        public void ALevelMoreNeverMakesAnArcherWeaker()
        {
            var db = Database();
            foreach (bool crossbow in new[] { false, true })
                for (int level = 1; level < 99; level++)
                {
                    string ammo = (crossbow ? Bolts : Arrows).Last(id => db.FindItem(id).RequiredSkillLevel <= level);
                    var session = Archer(level, ammo, 100, crossbow);
                    foreach (int armour in new[] { 0, 3, 10, 30 })
                    {
                        double now = session.Combat.RaidHit(Foe(level, armour), "ranged");
                        session.Skills.SetXp("ranged", XpTable.XpForLevel(level + 1));
                        Assert.GreaterOrEqual(session.Combat.RaidHit(Foe(level, armour), "ranged"), now, $"from level {level} to the next, armour {armour}");
                        session.Skills.SetXp("ranged", XpTable.XpForLevel(level));
                    }
                }
        }

        [TestCase(false, "maple_arrows", "maple_bolts", "Makeshift Arrows")]
        [TestCase(true, "maple_bolts", "maple_arrows", "Makeshift Bolts")]
        public void WithoutFittingOnesTheyAreMakeshiftForHalfTheDamage(bool crossbow, string right, string wrong, string name)
        {
            string stone = crossbow ? "pine_bolts" : "wood_arrow";
            double full = Archer(40, stone, 5, crossbow).Combat.RaidHit(Foe(40), "ranged");
            Assert.AreEqual(1.08, Archer(40, right, 5, crossbow).Combat.RaidHit(Foe(40), "ranged") / full, .015);
            foreach (var (what, session) in new[]
                     {
                         ("an empty slot", Archer(40, null, 0, crossbow)), ("none left", Archer(40, right, 0, crossbow)), ("the wrong kind", Archer(40, wrong, 500, crossbow)),
                         ("a level too low", Archer(40, crossbow ? "worldheart_bolts" : "worldheart_arrows", 500, crossbow)),
                     })
            {
                var combat = session.Combat;
                combat.TakeType(CombatDamageType.Slashing);
                Assert.AreEqual(full / 2, combat.RaidHit(Foe(40), "ranged"), 1, what);
                Assert.IsTrue(combat.IsMakeshift("ranged"), what);
                Assert.AreEqual((name, CombatDamageType.Piercing, false), (combat.MakeshiftName("ranged"), combat.DamageTypeOf("ranged"), combat.UsesChoice("ranged")), what);
                Assert.IsFalse(combat.IsMakeshift("melee") || combat.IsMakeshift("magic"), "a knight needs nothing, and the mage has runes");
            }
        }

        [Test]
        public void WhenOneKindIsGoneTheBestOfTheOthersGoesOn()
        {
            var session = Archer(40, "oak_arrows", 5);
            var combat = session.Combat;
            foreach (string id in new[] { "wood_arrow", "yew_arrows", "maple_arrows", "maple_bolts", "worldheart_arrows" }) session.Inventory.Set(id, 7);
            string InOrder() => string.Join(" ", combat.AmmoInOrder("ranged").Select(a => a.ammo.Id));
            Assert.AreEqual("oak_arrows maple_arrows yew_arrows wood_arrow", InOrder(), "the slot first, then the best, and none that does not fit");
            Assert.AreEqual(26, combat.AmmoHeld("ranged"));
            session.Inventory.Set("oak_arrows", 0);
            Assert.AreEqual("maple_arrows", combat.AmmoFor("ranged").Id);
            session.Inventory.Marks.SetLocked("maple_arrows", true);
            Assert.AreEqual("yew_arrows wood_arrow", InOrder(), "locked ones are kept");
            combat.IsAskedFor = id => id == "yew_arrows";
            Assert.AreEqual("wood_arrow", InOrder(), "and those a quest asks for");
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
            Assert.AreEqual("", InOrder(), "an empty slot means none, as with the potions");
        }

        [Test]
        public void ArrowsForARunningQuestAreNotShot()
        {
            var session = Archer(40, "oak_arrows", 0);
            session.Inventory.Set("birch_arrows", 100);
            Assert.AreEqual("birch_arrows", session.Combat.AmmoFor("ranged")?.Id);
            Assert.IsFalse(session.Quests.WantsArrows("birch_arrows"));
            Assert.AreEqual(session.Quests.Wants("birch_arrows"), session.Quests.WantsArrows("birch_arrows"));
        }

        // ---- Forecasts ----

        /// <summary>Potions for days but arrows for a few runs: the runs go on with makeshift ones, until the archer falls.</summary>
        [Test] public void TheRunsGoOnWhenTheArrowsAreGone() => Cases.Run(this);
        private void TheRunsGoOnWhenTheArrowsAreGone([ValueSource(nameof(DungeonIds))] string id)
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == id);
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            for (int night = 0; night < 2; night++)
            {
                var session = Archer(dungeon.RecommendedLevel, ammo, 1_000_000);
                DungeonSimulation.Open(session, id);
                Assert.IsTrue(session.Combat.PlayOut(dungeon, "ranged", db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion)), null, out long worst).CanFinish);
                session.Inventory.Set(ammo, worst * 4 + night * 70);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, "ranged"), session.Combat.LastMessage);
                session.WorkGoals.SetRunsUntilFall(WorkGoals.DungeonId(id), "ranged");
                UnityEngine.Random.InitState(night);
                var fight = session.ApplyOfflineProgress(T0, T0.AddHours(12)).Fight;
                Assert.That(fight.Stop, Is.EqualTo(CombatAwayStop.Defeated).Or.EqualTo(CombatAwayStop.StillFighting), $"night {night} after {fight.Runs} runs");
                Assert.AreEqual(fight.Stop == CombatAwayStop.StillFighting, session.Combat.IsActive);
                Assert.AreEqual(0, session.Inventory.Count(ammo), $"night {night} after {fight.Runs} runs: the arrows are used up first");
                Assert.GreaterOrEqual(fight.Runs, 2, "some runs were done");
            }
        }

        [Test]
        public void TheCardNamesTheArrowsThatAreMissing()
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "frostbound_crypt");
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            (string text, bool isReady) Card(long arrows)
            {
                var session = Archer(dungeon.RecommendedLevel, ammo, 1_000_000);
                DungeonSimulation.Open(session, dungeon.Id);
                // Just enough potions for whoever has arrows.
                session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), session.Combat.NeedOf(dungeon, "ranged").Potions);
                session.Inventory.Set(ammo, arrows);
                return session.Combat.WhatToBring(dungeon, "ranged");
            }
            Assert.IsTrue(Card(1_000_000).isReady, Card(1_000_000).text);
            Assert.AreEqual(("Your arrows will not last for this dungeon. Bring more: without them you do half the damage.", false), Card(30));
            Assert.AreEqual(("Do not go in there like this: you have no arrows, so you do half the damage.", false), Card(0));
        }

        /// <summary>Potions enough for makeshift arrows too: the card is green, but the arrows that run out are a warning in it, the sentence and the time.</summary>
        [Test]
        public void ArrowsThatRunOutStandAsAWarningOnAGreenCard()
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "frostbound_crypt");
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            string[] Card(long arrows)
            {
                var session = Archer(dungeon.RecommendedLevel, ammo, arrows);
                DungeonSimulation.Open(session, dungeon.Id);
                var (text, isReady) = session.Combat.WhatToBring(dungeon, "ranged");
                Assert.IsTrue(isReady, text);
                return Pachari.UI.CombatPanel.BringText(session.Combat, dungeon, "ranged", text, true, true).Split('\n');
            }
            Assert.IsFalse(Card(1_000_000).Any(line => line.Contains("<color")));
            var few = Card(30);
            Assert.AreEqual("You look well prepared. <color=#ffb278>But your arrows will not last for all of it.</color>", few[0]);
            StringAssert.StartsWith("Potions: ", few[1]);
            StringAssert.IsMatch("^<color=#ffb278>Arrows: about .*</color>$", few[2]);
            var none = Card(0);
            Assert.AreEqual("You look well prepared. <color=#ffb278>But you have no arrows, so you do half the damage.</color>", none[0]);
            Assert.AreEqual("<color=#ffb278>Arrows: none</color>", none[2]);
        }

        [Test]
        public void ARunOnTheWayOnlyNeedsArrowsForItsRest()
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "frostbound_crypt");
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            var session = Archer(dungeon.RecommendedLevel, ammo, 1_000_000);
            DungeonSimulation.Open(session, dungeon.Id);
            session.Combat.PlayOut(dungeon, "ranged", db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion)), null, out long worst);
            session.Inventory.Set(ammo, worst * 12 / 10 + 30);
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "ranged"), session.Combat.LastMessage);
            while (session.Combat.IsActive)
            {
                StringAssert.DoesNotContain("will not last", session.Combat.SurvivalText, $"with {session.Inventory.Count(ammo)} arrows left");
                for (int i = 0; i < 20 && session.Combat.IsActive; i++) session.Combat.Tick(.25f);
            }
            Assert.AreEqual(1, session.Combat.DefeatedCount(dungeon.Id));
        }

        // ---- The time away ----

        [Test]
        public void WhatIsUsedAndWhenTheArrowsRanOutIsToldAfterwards()
        {
            var db = Database();
            var session = Archer(60, "redwood_arrows", 1000);
            session.Inventory.Set("oak_arrows", 600);
            var area = db.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "goblin_scout"), "ranged"));
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(6));
            CollectionAssert.AreEqual(new[] { ("redwood_arrows", 1000L), ("oak_arrows", 600L) }, report.Fight.AmmoUsed.Select(a => (a.item.Id, a.quantity)));
            Assert.That(report.Fight.AmmoOutAfter, Is.InRange(1600 * 2, 1600 * 8), "1,600 shots");
            Assert.AreEqual(CombatAwayStop.StillFighting, report.Fight.Stop, "a weak enemy is beaten without them too");
            Assert.IsTrue(session.Combat.IsMakeshift("ranged"));
        }

        // ---- Beginning and update ----

        [TestCase("rough_bow", "wood_arrow")]
        [TestCase("pine_crossbow", "pine_bolts")]
        public void TheFirstBowComesWithArrowsOnce(string bow, string ammo)
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "New", T0, db);
            session.Inventory.Add(bow, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, db.FindItem(bow)));
            Assert.AreEqual((ammo, (long)GameSession.FirstArrows), (session.Combat.AmmoFor("ranged")?.Id, session.Inventory.Count(ammo)), "loaded, from the first fight on");
            Assert.That(GameSession.FirstArrows, Is.InRange(1200, 1600), "about the first hour of shooting");
            session.Inventory.Set(ammo, 0);
            var again = GameSession.FromSave(0, session.ToSaveData(T0), db);
            Assert.IsTrue(again.Combat.TryUnequipItem("ranged", EquipmentSlot.Tool));
            Assert.IsTrue(again.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, db.FindItem(bow)));
            Assert.AreEqual(0, again.Inventory.Count(ammo), "only once");
        }

        // An archer in a fight without arrows, as the game before the update wrote it down.
        private static SaveData FromBefore(GameSession session)
        {
            var data = session.ToSaveData(T0);
            data.version = 34;
            data.arrowRuleTold = data.firstArrowsGiven = data.arrowsAreShots = false;
            return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
        }

        [Test]
        public void TheTimeAwayFromBeforeTheUpdateIsPaidByTheOldRule()
        {
            var db = Database();
            var area = db.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "cave_troll"));
            int Kills(bool old, out GameSession session)
            {
                var archer = Archer(40, null, 0);
                foreach (var place in db.CombatAreas) archer.Combat.Records[place.Id] = 1000;
                foreach (var dungeon in db.Dungeons) archer.Combat.Records[dungeon.Id] = 1000;
                Assert.IsTrue(archer.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "cave_troll"), "ranged"), archer.Combat.LastMessage);
                var data = old ? FromBefore(archer) : JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(archer.ToSaveData(T0)));
                session = GameSession.FromSave(0, data, db);
                Assert.AreEqual(old, session.LoadNotes.Contains(GameSession.ArrowsNote));
                UnityEngine.Random.InitState(3);
                return session.ApplyOfflineProgress(T0, T0.AddHours(2)).Fight.Kills;
            }
            int before = Kills(true, out var updated), now = Kills(false, out _);
            Assert.Greater(before, now * 1.4, "a bow without arrows shot at full strength then");
            Assert.IsFalse(updated.Combat.OldArrowRule, "from now on it is the new rule");
            Assert.IsTrue(updated.Combat.IsMakeshift("ranged"), "and nothing is given");
            Assert.AreEqual(0, updated.Inventory.Slots.Count(id => db.FindItem(id) is { IsAmmo: true, IsRune: false }));
            var next = GameSession.FromSave(0, updated.ToSaveData(T0.AddHours(2)), db);
            Assert.IsFalse(next.LoadNotes.Contains(GameSession.ArrowsNote), "told once");
        }

        /// <summary>
        /// A dungeon is judged with the points and the element that are chosen, not with Needle and fire. Seen in the time a run takes for a fighter at the level of the dungeon
        /// (a far stronger one beats weak enemies with as many hits of any kind): the right kind saves at least half as much of it as it saves of the health to beat.
        /// </summary>
        [Test]
        public void ARunIsJudgedWithTheKindOfDamageThatIsChosen([Values("ranged", "magic")] string style)
        {
            var db = Database();
            var kinds = DamageTypes.Of(style);
            int seen = 0;
            foreach (var dungeon in db.Dungeons.Where(d => d.RecommendedLevel >= 40))
            {
                double Health(CombatDamageType type) => dungeon.Waves.Sum(w => w.Count * w.Enemy.MaximumHealth / (1 + w.Enemy.Spot.Bonus(type) / 100.0) / (w.Enemy.Spot.HitChance(type) / 100.0));
                CombatDamageType best = kinds.OrderBy(Health).First(), worst = kinds.OrderByDescending(Health).First();
                double saves = 1 - Health(best) / Health(worst);
                if (saves < .05) continue; // less than one hit more or less for many enemies
                var session = RaidSimulation.Crafted(db, dungeon.RecommendedLevel);
                // The elements open their grades at different levels: here all have the same runes, so that only the kind counts.
                foreach (var rune in db.GearFor("magic", EquipmentSlot.Ammo)) session.Inventory.Set(rune.Id, rune.RequiredSkillLevel <= 1 ? 1_000_000 : 0);
                var potion = db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
                double Seconds(CombatDamageType type)
                {
                    session.Combat.TakeType(type);
                    return Enumerable.Range(1, 5).Average(luck =>
                    {
                        var start = new RunStart { Health = session.Combat.PlayerMaximumHealth };
                        session.Combat.PlayOut(dungeon, style, potion, luck, out _, start);
                        return start.Seconds;
                    });
                }
                double right = Seconds(best), wrong = Seconds(worst);
                Assert.Greater(1 - right / wrong, saves / 2, $"{dungeon.Id}: {best} {right:0.0} s, {worst} {wrong:0.0} s, {saves:P0} less health to beat");
                seen++;
            }
            Assert.GreaterOrEqual(seen, 5, "dungeons looked at");
        }

        /// <summary>The old rule is about bows. A knight and a mage do then what they always do.</summary>
        [Test]
        public void TheOldRuleForArrowsChangesNothingForTheOtherClasses()
        {
            var session = RaidSimulation.Crafted(Database(), 40);
            double[] Hits() => new[] { "melee", "magic", "ranged" }.Select(style => session.Combat.RaidHit(Foe(40), style)).ToArray();
            var now = Hits();
            session.Combat.OldArrowRule = true;
            var then = Hits();
            CollectionAssert.AreEqual(now.Take(2), then.Take(2));
            Assert.AreNotEqual(now[2], then[2]);
        }

        [Test]
        public void WhoNeverShotIsNotToldAndStillGetsTheFirstArrows()
        {
            var db = Database();
            var knight = GameSession.CreateNew(0, "Knight", T0, db);
            knight.Skills.SetXp("melee", XpTable.XpForLevel(30));
            var session = GameSession.FromSave(0, FromBefore(knight), db);
            Assert.IsFalse(session.LoadNotes.Contains(GameSession.ArrowsNote));
            session.Inventory.Add("rough_bow", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, db.FindItem("rough_bow")));
            Assert.AreEqual(GameSession.FirstArrows, session.Inventory.Count("wood_arrow"));
        }

        // ---- Every kind has its levels ----

        /// <summary>Arrows and bolts ask for the Ranged level of the bow they go with, and for a Woodworking level to be made.</summary>
        [Test]
        public void EveryKindAsksForItsLevelToBeShotAndToBeMade()
        {
            var db = Database();
            int[] ranged = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };
            int[][] woodworking = { new[] { 1, 12, 22, 32, 42, 52, 62, 72, 82, 91, 96 }, new[] { 6, 17, 27, 37, 48, 57, 67, 77, 87, 94, 99 } };
            Assert.AreEqual(Arrows.Length + Bolts.Length, db.AllItems.Count(i => i.IsAmmo && !i.IsRune), "a new kind belongs here too");
            foreach (bool bolts in new[] { false, true })
                for (int i = 0; i < ranged.Length; i++)
                {
                    var ammo = db.FindItem((bolts ? Bolts : Arrows)[i]);
                    var recipe = db.Get("woodworking").Actions.Single(a => a.Item == ammo);
                    Assert.AreEqual((ranged[i], woodworking[bolts ? 1 : 0][i]), (ammo.RequiredSkillLevel, recipe.RequiredLevel), ammo.Id);
                    if (i == 0) continue;
                    // A level too low: not into the slot, not shot from the bank, not made.
                    var session = Archer(ranged[i] - 1, (bolts ? Bolts : Arrows)[i - 1], 5, bolts);
                    session.Inventory.Set(ammo.Id, 100);
                    Assert.IsFalse(session.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, ammo), ammo.Id);
                    CollectionAssert.DoesNotContain(session.Combat.AmmoInOrder("ranged").Select(a => a.ammo), ammo);
                    session.Skills.SetXp("ranged", XpTable.XpForLevel(ranged[i]));
                    Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, ammo), ammo.Id);
                    session.Skills.SetXp("woodworking", XpTable.XpForLevel(recipe.RequiredLevel - 1));
                    Assert.IsFalse(recipe.IsUnlocked(session.Skills), recipe.Id);
                    session.Skills.SetXp("woodworking", XpTable.XpForLevel(recipe.RequiredLevel));
                    Assert.IsTrue(recipe.IsUnlocked(session.Skills), recipe.Id);
                }
        }

        // ---- One arrow is one shot ----

        /// <summary>A craft makes ten times as many as when one arrow was good for ten shots, and all of them together sell for what the few did.</summary>
        [Test]
        public void ABundleIsTenTimesAsManyForTheSameGold()
        {
            var db = Database();
            int[] worth = { 1, 3, 5, 6, 7, 9, 10, 11, 13, 14, 35 }; // for one of them then
            foreach (bool bolts in new[] { false, true })
                for (int i = 0; i < worth.Length; i++)
                {
                    var ammo = db.FindItem((bolts ? Bolts : Arrows)[i]);
                    var recipe = db.Get("woodworking").Actions.Single(a => a.Item == ammo);
                    int before = i == worth.Length - 1 ? 25 : 15, each = bolts && i == worth.Length - 1 ? 38 : worth[i];
                    Assert.AreEqual((before * 10, (long)before * each), (recipe.Quantity, ammo.ValueOf(recipe.Quantity)), ammo.Id);
                    var session = GameSession.CreateNew(0, "Seller", T0, db);
                    session.Inventory.Set(ammo.Id, before * 10);
                    Assert.IsTrue(session.SellItem(ammo.Id, before * 10, db));
                    Assert.AreEqual(before * each, session.Gold, ammo.Id);
                    // One by one is never more, and an arrow that brings no coin stays.
                    long all = session.Gold;
                    session.Inventory.Set(ammo.Id, before * 10);
                    for (int n = 0; n < before * 10; n++) session.SellItem(ammo.Id, 1, db);
                    Assert.LessOrEqual(session.Gold - all, all, ammo.Id);
                    if (each < 10) Assert.AreEqual((all, before * 10L), (session.Gold, session.Inventory.Count(ammo.Id)), ammo.Id);
                }
            Assert.AreEqual(long.MaxValue, db.FindItem("worldheart_arrows").ValueOf(long.MaxValue));
        }

        /// <summary>Every place of a save that can hold arrows, written by the game before: each of them has ten times as many afterwards, once.</summary>
        [Test]
        public void ArrowsFromBeforeAreTurnedIntoTenOfEachOnce()
        {
            var db = Database();
            var data = GameSession.CreateNew(0, "Old", T0, db).ToSaveData(T0);
            const string arrows = "elderwood_arrows", quest = "quest.act2.watch-bows";
            data.items.AddRange(new[] { new ItemCountEntry { id = arrows, count = 123 }, new ItemCountEntry { id = "starforged_bolts", count = 7 }, new ItemCountEntry { id = "copper_arrowheads", count = 45 }, new ItemCountEntry { id = "sunflare_arrows", count = 9 } });
            data.pendingCombatLoot.Add(new ItemCountEntry { id = "maple_arrows", count = 2 });
            data.tradeHeldItems.Add(new ItemCountEntry { id = "oak_bolts", count = 11 });
            (data.tradePendingId, data.tradePendingHost, data.tradePendingGet) = ("t1", "host", "5|coal*4,yew_arrows*20");
            data.tradePendingItems.Add(new ItemCountEntry { id = "ash_arrows", count = 30 });
            data.tradesAside.Add(new HeldTrade { id = "t0", host = "host", get = "0|birch_bolts*3", items = { new ItemCountEntry { id = "cedar_bolts", count = 4 } } });
            data.raidStock.Add(new RaidStockLine { boss = "duskwyrm", item = "worldheart_arrows", count = 150 });
            data.raidStock.Add(new RaidStockLine { boss = "duskwyrm", item = "starwood_logs", count = 75 }); // asked for before the arrows were: half of a player's part
            data.raidGifts.Add(new RaidGiftLine { boss = "duskwyrm", name = "Ann", item = "worldheart_arrows", count = 150 });
            data.raidHeldGifts.Add(new RaidHeldGift { gift = 3, count = 40, camp = "camp", host = "Bob", boss = "cinderhorn", item = "cedar_arrows" });
            data.townHeldGifts.Add(new TownHeldGift { id = "g", host = "h", name = "Bob", building = "watchtower", item = arrows, level = 5, count = 60 });
            data.soldLately.Add(new Sale { itemId = arrows, amount = 10, gold = 140, when = 1 });
            data.town.RemoveAll(b => b.id == "watchtower");
            data.town.Add(new TownBuildingEntry { id = "watchtower", level = 4 });
            data.townDonations.Add(new TownDonationEntry { building = "watchtower", need = 2, amount = 9000, of = 18000, goods = 3, guests = 600 });
            data.quests.RemoveAll(q => q.id == quest);
            data.quests.Add(new QuestProgressEntry { id = quest, accepted = true, parts = { new QuestPartEntry { key = "bring:birch_arrows", count = 120 }, new QuestPartEntry { key = "bring:birch_bow", count = 3 } } });
            data.workGoals.Add(new WorkGoal { id = "woodworking.birch_arrows", skill = "woodworking", amount = 300, done = 45 });
            data.arrowsAreShots = false;

            string Told(SaveData of) => string.Join("\n", new[]
            {
                string.Join(" ", new[] { arrows, "worldheart_bolts", "copper_arrowheads", "sunflare_arrows", "maple_arrows", "oak_bolts" }.Select(id => (of.items.Concat(of.pendingCombatLoot).Concat(of.tradeHeldItems)).Where(i => i.id == id).Sum(i => i.count))),
                of.tradePendingGet + " " + string.Join(" ", of.tradePendingItems.Select(i => i.count)) + " " + string.Join(" ", of.tradesAside.Select(t => t.get + " " + t.items[0].count)),
                string.Join(" ", of.raidStock.Where(l => l.item == "worldheart_arrows").Select(l => l.count)) + " " + string.Join(" ", of.raidGifts.Select(l => l.count)) + " " + string.Join(" ", of.raidHeldGifts.Select(l => l.count)),
                string.Join(" ", of.townHeldGifts.Select(g => g.count)) + " " + string.Join(" ", of.soldLately.Select(s => $"{s.amount} for {s.gold}")),
                string.Join(" ", of.townDonations.Where(d => d.building == "watchtower" && d.need == 2).Select(d => $"{d.amount} of {d.of}, {d.guests}")),
                string.Join(" ", of.quests.Single(q => q.id == quest).parts.Select(p => p.count)) + " " + string.Join(" ", of.workGoals.Select(g => $"{g.done}/{g.amount}")),
            });
            const string expected = "1230 70 45 9 20 110\n5|coal*4,yew_arrows*200 300 0|birch_bolts*30 40\n2250 1500 400\n600 100 for 140\n90000 of 180000, 6000\n1200 3 450/3000";
            data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            var session = GameSession.FromSave(0, data, db);
            Assert.IsFalse(session.Town.GiftsConverted, "the same goods as before");
            var saved = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0)));
            Assert.AreEqual(expected, Told(saved));
            Assert.AreEqual(expected, Told(GameSession.FromSave(0, saved, db).ToSaveData(T0)), "opened again");
            Assert.AreEqual(expected, Told(GameSession.FromSave(0, data, db).ToSaveData(T0)), "the first file once more: it is changed in place, and only once");
        }

        [Test]
        public void TheShopSellsTheFirstArrowsAndBolts()
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "Buyer", T0, db);
            CollectionAssert.AreEquivalent(new[] { "wood_arrow", "pine_bolts" }, ShopTabs.Find(db, "ranged").Ammo.Select(o => o.Item.Id));
            foreach (var offer in ShopTabs.Find(db, "ranged").Ammo)
            {
                Assert.Greater(offer.GoldCost, offer.Item.ValueOf(offer.UnitsPerPurchase), "no gold is made with it");
                session.GiveGold(offer.GoldCost * 11);
                Assert.IsTrue(session.BuyShopOffer(offer.Item.Id, 10, db));
                Assert.IsTrue(session.BuyShopOffer(offer.Item.Id, 1, db), "also with some in the bank");
                Assert.AreEqual(11 * offer.UnitsPerPurchase, session.Inventory.Count(offer.Item.Id));
            }
        }

        // ---- With friends ----

        [Test]
        public void TheHostKnowsWhoHasNoArrows()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[2];
            var session = Archer(boss.Level, "ash_arrows", 50);
            session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory);
            session.Equipment.Unequip("magic", EquipmentSlot.Tool, session.Inventory);
            double loaded = RaidKit.Of(session).MostDamagePerSecond(db, boss);
            session.Inventory.Set("ash_arrows", 0);
            Assert.AreEqual(.5 / 1.1 * loaded, RaidKit.Of(session).MostDamagePerSecond(db, boss), loaded * .02);
            session.Inventory.Set("maple_arrows", 50);
            Assert.AreEqual(1.08 / 1.1 * loaded, RaidKit.Of(session).MostDamagePerSecond(db, boss), loaded * .02, "another kind goes on");
        }

        [Test]
        public void ArrowsThatRunOutInARaidAreMakeshiftAndThePageSaysThatTheyAreTooFew()
        {
            var db = Database();
            foreach (var boss in RaidCatalog.Bosses)
            {
                string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= boss.Level);
                var session = Archer(boss.Level, ammo, 100_000);
                Assert.IsTrue(session.Combat.CanDoAShare(boss, "ranged"), $"{boss.Id} with enough arrows");
                Assert.AreEqual(session.Combat.SecondsForShare(boss, "ranged") * 1.8 < boss.Minutes * 60, Archer(boss.Level, ammo, 0).Combat.CanDoAShare(boss, "ranged"), $"{boss.Id} without");
                var me = new RaidFighter(session, db, boss, 1, "ranged", new System.Random(1));
                session.Inventory.Set(ammo, 10);
                var now = new RaidMoment(boss.Foe(0, boss.Level), 1, 0);
                var hits = new List<int>();
                me.Struck += (strike, damage) => { if (strike == RaidStrike.Hit) hits.Add(damage); };
                for (int i = 0; i < 400; i++) me.Tick(.25f, now);
                Assert.Greater(hits.Count, 13);
                Assert.Less(hits.Skip(10).Average(), hits.Take(10).Average() * .75, boss.Id);
            }
        }
    }
}
