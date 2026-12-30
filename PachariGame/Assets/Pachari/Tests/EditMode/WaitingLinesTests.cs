using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// After new gear, a new level or the last potion of a kind the old line of a fight stays until the new one is known. In the end it must be the right one, on a slow PC too, and
    /// no old line may stay for good. The judge is always the same question with everything forgotten that was worked out before.
    /// </summary>
    public class WaitingLinesTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [SetUp] public void LinesWait() => (FightLines.Waits, FightLines.Patience) = (true, 1e-9); // one answer in each picture
        [TearDown] public void AsBefore() => (FightLines.Waits, FightLines.Patience) = (null, CombatManager.PatienceInTheFight);

        /// <summary>Everything the fight keeps is thrown away, so the next answer is worked out from nothing.</summary>
        internal static T FromNothing<T>(CombatManager combat, Func<T> read)
        {
            foreach (string kept in new[] { "risks", "losses", "forecasts", "shapes", "trials", "runNeeds", "bareRuns" })
                ((IDictionary)typeof(CombatManager).GetField(kept, Hidden).GetValue(combat)).Clear();
            typeof(CombatManager).GetField("paceFor", Hidden).SetValue(combat, default((DungeonDefinition, string, int, float, int, int, int, int, int, bool, Stance)));
            return combat.ReadAtOnce(read);
        }

        // Somebody in a hard fight. In the slot is the weakest potion that is strong enough, with others below and above it; an archer has every kind of arrows.
        private static (GameSession session, Func<string> words) Fighter(string style, int level, int potionKinds = 99)
        {
            var db = Database();
            var session = FightClimb.Fighter(db, level, level - 5);
            var combat = session.Combat;
            var (area, enemy) = db.CombatAreas.Where(a => a.RequiredLevel <= level).SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.e.Level <= level && !x.e.IsBoss)
                .OrderByDescending(x => x.e.Level).First();
            foreach (var potion in db.HealingItems) session.Inventory.Set(potion.Id, 0);
            var potions = db.HealingItems.OrderBy(i => i.HealingAmount).ToList();
            int enough = Math.Max(0, potions.FindIndex(p => combat.IsStrongEnough(p, enemy, style)));
            foreach (var potion in potions.Skip(Math.Max(0, enough - potionKinds / 2)).Take(potionKinds)) session.Inventory.Set(potion.Id, 200);
            session.Inventory.Set(potions[enough].Id, 200);
            Assert.IsTrue(session.Equipment.Restore("combat", EquipmentSlot.Potion, potions[enough].Id, db, 99));
            foreach (var arrows in db.AllItems.Where(i => i != null && i.IsAmmo)) session.Inventory.Set(arrows.Id, 3000);
            Assert.IsTrue(combat.StartAreaCombat(area, enemy, style), combat.LastMessage);
            return (session, () => $"{FightOutlook.Line(combat, db, n => n.ToString("R"))} | {FightOutlook.IsLosing(combat, db)} | {combat.SurvivalText} | {combat.EstimatedKillsPerHour:R} | {combat.PotionTooWeak}");
        }

        // What can change in the middle of a fight.
        private static (string name, Action<GameSession> change)[] Changes(string style)
        {
            void Wear(GameSession session, EquipmentSlot slot, string skill)
            {
                var db = Database();
                string worn = session.Equipment.GetItemId(skill, slot);
                foreach (var other in db.GearFor(skill, slot).Where(i => i.Id != worn && i.RequiredSkillLevel <= session.Skills.GetLevel(skill)).OrderByDescending(i => i.RequiredSkillLevel).Skip(3))
                {
                    session.Inventory.Add(other.Id, 1);
                    if (session.Combat.TryEquipItem(skill, slot, other)) break;
                }
                Assert.AreNotEqual(worn, session.Equipment.GetItemId(skill, slot), session.Combat.LastMessage);
            }
            var all = new (string, Action<GameSession>)[]
            {
                ("another helmet", s => Wear(s, EquipmentSlot.Helmet, style)),
                ("a new level", s => s.Skills.SetXp(style, XpTable.XpForLevel(s.Skills.GetLevel(style) + 1))),
                ("the last potion of the kind in the slot", s => s.Inventory.Set(s.Equipment.GetItemId("combat", EquipmentSlot.Potion), 0)),
                ("the last potion of all", s => { foreach (var potion in Database().HealingItems) s.Inventory.Set(potion.Id, 0); }),
            };
            return style != "ranged" ? all : all.Append(("the last arrow of the kind in the slot", s => s.Inventory.Set(s.Equipment.GetItemId(style, EquipmentSlot.Ammo), 0))).ToArray();
        }

        [Test]
        public void TheNewLineIsRightInTheEnd()
        {
            int waited = 0;
            foreach (string style in RaidFighter.Styles)
                foreach (int level in new[] { 45, 90 })
                {
                    var (session, words) = Fighter(style, level, 6);
                    var line = new FightLine<string>();
                    Assert.IsTrue(line.Read(session.Combat, 0, words), "the first line is there at once");
                    foreach (var (name, change) in Changes(style))
                    {
                        string where = $"{style} {level}, {name}", before = line.Shown;
                        change(session);
                        int looks = 1;
                        for (; !line.Read(session.Combat, 0, words); looks++) // the clock stands still, so the last limit cannot help
                        {
                            Assert.IsTrue(line.IsWaiting);
                            Assert.AreEqual(before, line.Shown, where);
                            Assert.Less(looks, 20_000, $"{where}: it never comes to an end");
                        }
                        if (looks > 1) waited++;
                        Assert.IsFalse(line.IsWaiting);
                        Assert.AreEqual(FromNothing(session.Combat, words), line.Shown, where);
                    }
                }
            Assert.Greater(waited, 10, "hardly anything had to wait, so little was tried");
        }

        /// <summary>
        /// Every kind of arrows and of potions, but few of each: that takes more answers than any other fight. All of them must be kept until the last one is known, or it would begin
        /// again with each picture.
        /// </summary>
        [Test]
        public void AnArcherWithEverythingGetsALineToo()
        {
            var (session, words) = Fighter("ranged", 99);
            foreach (var goods in Database().AllItems.Where(i => i != null && (i.IsAmmo || i.HealingAmount > 0))) session.Inventory.Set(goods.Id, 40);
            var line = new FightLine<string>();
            line.Read(session.Combat, 0, words);
            foreach (var (name, change) in Changes("ranged").Take(3))
            {
                change(session);
                int looks = 1;
                for (; !line.Read(session.Combat, 0, words); looks++) Assert.Less(looks, 20_000, $"{name}: it never comes to an end");
                Assert.AreEqual(FromNothing(session.Combat, words), line.Shown, name);
            }
            // The store is empty before each comparison, so what is in it now was needed for one line.
            int kept = ((ICollection)typeof(CombatManager).GetField("risks", Hidden).GetValue(session.Combat)).Count;
            Assert.Greater(kept, 30, "too easy a fight to say anything");
            Assert.Less(kept * 2, CombatManager.KeptRisks, "one line needs nearly all the room there is");
        }

        /// <summary>A fight that changes with every picture can never be worked out in small steps. After a moment it is done at once.</summary>
        [Test]
        public void NoOldLineStaysForGood()
        {
            var (session, words) = Fighter("ranged", 70, 6);
            var line = new FightLine<string>();
            line.Read(session.Combat, 0, words);
            double now = 0, waits = 0;
            int told = 0;
            for (int i = 1; i <= 400; i++)
            {
                now += .05;
                session.Skills.SetXp("ranged", XpTable.XpForLevel(60 + i % 30) + i);
                session.Skills.SetXp("defence", XpTable.XpForLevel(40 + i % 37) + i);
                if (line.Read(session.Combat, now, words)) { told++; waits = 0; Assert.AreEqual(FromNothing(session.Combat, words), line.Shown); }
                else Assert.LessOrEqual(waits += .05, FightLine<string>.LongestWait + .051, "too old");
                foreach (string kept in new[] { "risks", "losses" }) ((IDictionary)typeof(CombatManager).GetField(kept, Hidden).GetValue(session.Combat)).Clear();
            }
            Assert.GreaterOrEqual(told, 8);
        }

        [Test]
        public void AnotherFightDoesNotShowTheLineOfTheLastOne()
        {
            var (session, words) = Fighter("melee", 60, 6);
            var line = new FightLine<string>();
            line.Read(session.Combat, 0, words);
            string first = line.Shown;
            session.Combat.Stop();
            var easy = Database().CombatAreas.First();
            Assert.IsTrue(session.Combat.StartAreaCombat(easy, easy.Enemies[0], "melee"));
            Assert.IsTrue(line.Read(session.Combat, .02, words), "at once");
            Assert.AreNotEqual(first, line.Shown);
            line.Forget();
            session.Skills.SetXp("melee", XpTable.XpForLevel(75));
            Assert.IsTrue(line.Read(session.Combat, .04, words), "forgotten: at once");
        }
    }

    public class WaitingLinesPageTests : PageTests
    {
        [SetUp] public void LinesWait() => (FightLines.Waits, FightLines.Patience) = (true, 1e-9);
        [TearDown] public void AsBefore() => (FightLines.Waits, FightLines.Patience) = (null, CombatManager.PatienceInTheFight);

        /// <summary>The same on the page itself: the words on the stage and the bar at the bottom, picture by picture as the game does it.</summary>
        [Test]
        public void TheStageAndTheBarSayTheRightThingInTheEnd()
        {
            int waited = 0;
            foreach (string style in new[] { "ranged", "melee" })
            {
                var session = Play(88, true);
                var combat = session.Combat;
                foreach (var slot in new[] { EquipmentSlot.Tool, EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Ammo })
                    foreach (var item in database.GearFor(style, slot).Where(i => i.RequiredSkillLevel <= 80).OrderByDescending(i => i.RequiredSkillLevel))
                        if (combat.TryEquipItem(style, slot, item)) break;
                foreach (string id in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id)))
                    combat.Records[id] = 1000; // every place is open
                Assert.IsTrue(database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.e.Level <= 88 && !x.e.IsBoss).OrderByDescending(x => x.e.Level)
                    .Any(x => combat.StartAreaCombat(x.a, x.e, style)), combat.LastMessage);
                var enough = database.HealingItems.OrderBy(i => i.HealingAmount).First(p => combat.IsStrongEnough(p, combat.CurrentEnemy, style));
                Assert.IsTrue(combat.TryEquipItem("combat", EquipmentSlot.Potion, enough), combat.LastMessage);
                Call("Select", database.Get(style));
                var panel = (CombatPanel)Get("combatPanel");
                T Of<T>(object from, string name) => (T)from.GetType().GetField(name, Hidden).GetValue(from);
                var said = Of<SupplyText>(panel, "stagePace");
                var saidWords = said.Q<Label>(className: "supply-text__words");
                VisualElement Potions() => said.Query(className: "supply").First();
                string Pace() => (string)typeof(CombatPanel).GetMethod("PaceText", Hidden).Invoke(panel, new object[] { style });
                int Until(string what)
                {
                    int looks = 0;
                    panel.Refresh(); // as after the next blow
                    var stage = Of<FightLine<string>>(panel, "pace");
                    var bar = (FightLine<(string line, bool isLosing)>)Get("nowOutlook");
                    do
                    {
                        panel.UpdateAnimation(0, .02f, false);
                        Call("RefreshNowBar");
                        Assert.Less(++looks, 20_000, $"{style}, {what}: it never comes to an end");
                    } while (stage.IsWaiting || bar.IsWaiting);
                    string words = WaitingLinesTests.FromNothing(combat, Pace);
                    Assert.Greater(words.Length, 0, $"{style}, {what}");
                    Assert.IsTrue(saidWords.text.StartsWith(words), $"{style}, {what}: \"{saidWords.text}\" and not \"{words}\"");
                    Assert.AreEqual((DisplayStyle.Flex, DisplayStyle.Flex), (said.style.display.value, saidWords.style.display.value), $"{style}, {what}: hidden");
                    // Beside the time of the potions stands the one that is drunk next, or the empty slot.
                    var picture = Potions().Q<Image>(className: "supply__icon");
                    Assert.AreEqual(combat.NextPotion == null, picture.ClassListContains("supply__icon--empty"), $"{style}, {what}");
                    Assert.AreSame(combat.NextPotion != null ? combat.NextPotion.Icon : EquipmentSlotIcons.For(EquipmentSlot.Potion, combat: true), picture.image, $"{style}, {what}");
                    string line = WaitingLinesTests.FromNothing(combat, () => FightOutlook.Line(combat, database, n => (string)Call("FormatForecastRate", n)));
                    Assert.Greater(line.Length, 0);
                    // The times in it run down by a clock of their own, so only the words before them count.
                    StringAssert.Contains(line.Split("about")[0], root.Query<Label>(className: "now-bar__text").First().text, $"{style}, {what}");
                    return looks;
                }
                Until("the beginning");
                var helmet = database.GearFor(style, EquipmentSlot.Helmet).Where(i => i.RequiredSkillLevel <= 40).OrderByDescending(i => i.RequiredSkillLevel).First();
                Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Helmet, helmet), combat.LastMessage);
                if (Until("another helmet") > 1) waited++;
                session.Skills.SetXp(style, XpTable.XpForLevel(89));
                if (Until("a new level") > 1) waited++;
                session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), 0);
                if (Until("the last potion of the kind in the slot") > 1) waited++;
                foreach (var potion in database.HealingItems) session.Inventory.Set(potion.Id, 0);
                Until("the last potion of all");
                Assert.IsNull(combat.NextPotion);
                // The times are worked out after the words, so they may take a few pictures more.
                for (int looks = 0; Potions().Q<Label>(className: "supply__time").text != "Potions: none"; looks++)
                {
                    Assert.Less(looks, 20_000, $"{style}: \"{Potions().Q<Label>(className: "supply__time").text}\" stays although there is none left");
                    panel.UpdateAnimation(0, .02f, false);
                }
                Assert.IsTrue(saidWords.text.StartsWith(WaitingLinesTests.FromNothing(combat, Pace)), $"{style}, at the very end: \"{saidWords.text}\"");
                combat.Stop();
            }
            Assert.Greater(waited, 2, "hardly anything had to wait, so little was tried");
        }
    }
}
