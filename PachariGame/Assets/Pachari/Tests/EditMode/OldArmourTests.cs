using System.Collections.Generic;
using System.Linq;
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
    /// Armour that is too old for a fight is named before the fight, during it and after a fall, always by the same judgement. And
    /// potions in the bank never make the fight that is offered instead a worse one.
    /// </summary>
    public class OldArmourTests
    {
        private static readonly string[] Styles = RaidFighter.Styles;
        private static readonly EquipmentSlot[] Armour = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
        private const string Large = "large_health_potion", Medium = "medium_health_potion", Greater = "greater_health_potion", Divine = "divine_health_potion", TooOld = "Your armor is too old for this fight.";
        private SkillDatabase database;
        private CombatPanel panel;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        [TearDown]
        public void TearDown()
        {
            panel?.Unbind();
            panel = null;
        }

        /// <summary>With this potion in the slot and only the potions named in the bank.</summary>
        private GameSession Fighter(int level, int olderArmour, string worn, params (string id, long count)[] potions)
        {
            var session = FightClimb.Fighter(database, level, level, olderArmour);
            if (worn != null)
            {
                session.Inventory.Set(worn, 1);
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, database.FindItem(worn), session.Inventory));
                session.Inventory.Set(worn, 0);
            }
            foreach (var (id, count) in potions) session.Inventory.Set(id, count);
            return session;
        }

        private static void Strip(GameSession session, string style, params EquipmentSlot[] slots)
        {
            foreach (var slot in slots) session.Equipment.Unequip(style, slot, session.Inventory);
            foreach (string id in session.Inventory.Slots.ToList()) if (id != null && !id.EndsWith("_potion")) session.Inventory.Set(id, 0);
        }

        private CombatEnemyDefinition Hardest(int level) => database.CombatAreas.Where(a => a.RequiredLevel <= level).SelectMany(a => a.Enemies).Where(e => e.Level <= level).OrderBy(e => e.Level).Last();
        private CombatAreaDefinition AreaOf(CombatEnemyDefinition enemy) => database.CombatAreas.First(a => a.Enemies.Contains(enemy));

        // A fall that took no piece of gear: losing one is advised about by itself.
        private GameSession Fallen(System.Func<GameSession> fighter, string style, CombatEnemyDefinition enemy)
        {
            for (int seed = 1; ; seed++)
            {
                var session = fighter();
                Assert.IsTrue(session.Combat.StartAreaCombat(AreaOf(enemy), enemy, style), session.Combat.LastMessage);
                UnityEngine.Random.InitState(seed);
                for (int i = 0; i < 72000 && !session.Combat.IsDead; i++) session.Combat.Tick(.1f);
                Assert.IsTrue(session.Combat.IsDead, "a fall was expected");
                if (session.Combat.LastDeathItemId == null) return session;
            }
        }

        private VisualElement Page(GameSession session, string style)
        {
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Pachari/UI/MainScreen.uxml").CloneTree();
            panel?.Unbind();
            shownRoot = root;
            panel = new CombatPanel(root);
            panel.Bind(session.Combat, database);
            panel.ShowForSkill(style);
            return root;
        }

        // Until the cards have their answer: they do not make one picture wait for it.
        private void Redraw()
        {
            panel.Refresh();
            for (int i = 0; i < 300; i++) { panel.UpdateAnimation(0, .1f); if (!Cards().Any(c => c.Contains(CombatManager.TryingOutText))) return; }
            Assert.Fail("the cards never knew");
        }
        private VisualElement shownRoot;
        private IEnumerable<string> Cards() => shownRoot.Query(className: "enemy-card").ToList().Select(Texts);

        private static bool IsShown(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element.style.display == DisplayStyle.None) return false;
            return true;
        }
        private static string Texts(VisualElement view) => string.Join("\n", view.Query<Label>().ToList().Where(IsShown).Select(l => l.text));
        private static VisualElement Card(VisualElement root, CombatEnemyDefinition enemy) => root.Query(className: "enemy-card").ToList().Single(c => c.Q<Label>(className: "enemy-card__title").text == enemy.DisplayName);

        // ---- After a fall ----

        [Test] public void TheFirstFallInOldArmourSaysSoAndNamesTheNextPieceOfArmour() => Cases.Run(this);
        private void TheFirstFallInOldArmourSaysSoAndNamesTheNextPieceOfArmour([ValueSource(nameof(Styles))] string style)
        {
            var session = Fallen(() =>
            {
                var fighter = Fighter(49, 2, Medium, (Medium, 2000));
                foreach (string skill in new[] { "smithing", "weaving", "leatherworking", "woodworking" }) fighter.Skills.SetXp(skill, XpTable.XpForLevel(24));
                return fighter;
            }, style, Hardest(49));
            Assert.IsFalse(session.Combat.WasCrushed);
            Assert.Less(session.Stats.Get(GameStats.Deaths), FallAdvice.FromFall);
            var lines = FallAdvice.For(session, database, style, session.Combat.CurrentEnemy);
            Assert.IsNotEmpty(lines);
            StringAssert.StartsWith($"{TooOld} A set for your own level helps most. Next: ", lines[0]);
            var piece = FallAdvice.Gear(GearPath.For(session, database, style), session);
            CollectionAssert.Contains(Armour, piece.Slot, "a better weapon does not make up for old armour");
            StringAssert.Contains($"Next: {piece.Next.DisplayName}. {piece.Text}", lines[0]);
        }

        [Test]
        public void AFirstFallInGoodArmourIsStillBadLuck()
        {
            var session = Fallen(() => Fighter(49, 0, null), "melee", Hardest(49));
            Assert.IsEmpty(FallAdvice.For(session, database, "melee", session.Combat.CurrentEnemy));
        }

        [Test] public void TheEmptyPlacesAreNamedTheQuickestFirst() => Cases.Run(this);
        private void TheEmptyPlacesAreNamedTheQuickestFirst([ValueSource(nameof(Styles))] string style)
        {
            var session = Fallen(() =>
            {
                var fighter = Fighter(20, 0, Divine, (Divine, 1000));
                Strip(fighter, style, Armour);
                foreach (string skill in new[] { "smithing", "weaving", "leatherworking" }) fighter.Skills.SetXp(skill, XpTable.XpForLevel(20));
                return fighter;
            }, style, Hardest(20));
            Assert.IsTrue(session.Combat.WasCrushed);
            string Line() => FallAdvice.For(session, database, style, session.Combat.CurrentEnemy)[0];
            StringAssert.IsMatch(@"^Fill your empty armor places: (boots|helmet|legs|chest)(, (boots|helmet|legs|chest)){3}\. Next: ", Line());
            var piece = FallAdvice.Gear(GearPath.For(session, database, style), session);
            StringAssert.StartsWith($"Fill your empty armor places: {piece.Name.ToLowerInvariant()},", Line(), "the button leads to the first one named");

            // One place is filled: it is not named any more.
            session.Equipment.Restore(style, piece.Slot, piece.Next.Id, database, 99);
            StringAssert.DoesNotContain(piece.Name.ToLowerInvariant(), Line().Split('.')[0]);
            foreach (var slot in Armour.Where(s => s != EquipmentSlot.Chest)) session.Equipment.Restore(style, slot, FightClimb.Fighter(database, 20, 20).Equipment.GetItemId(style, slot), database, 99);
            StringAssert.StartsWith("Fill your empty armor place: chest. Next: ", Line());
        }

        [Test]
        public void OnlyPiecesThatCanBeMadeAreNamed()
        {
            var session = Fallen(() =>
            {
                var fighter = Fighter(20, 0, Divine, (Divine, 1000));
                Strip(fighter, "melee", Armour);
                return fighter;
            }, "melee", Hardest(20));
            StringAssert.StartsWith("Fill your empty armor places: boots. Next: Stone Boots.", FallAdvice.For(session, database, "melee", session.Combat.CurrentEnemy)[0], "a new smith can make nothing else yet");
        }

        // ---- Before the fight ----

        /// <summary>Over many levels and kits: the card warns of old armour exactly when the fight itself does.</summary>
        [Test] public void TheCardSaysTheSameAsTheFight() => Cases.Run(this);
        private void TheCardSaysTheSameAsTheFight([ValueSource(nameof(Styles))] string style, [Values(0, 1, 2, 3)] int older)
        {
            int warned = 0;
            foreach (int level in new[] { 39, 49, 69, 89, 99 })
                foreach (var (worn, held, other) in new[] { (Large, 5000L, 0L), (Large, 0L, 0L), (Divine, 5000L, 0L), (Large, 5000L, 5000L) })
                {
                    var enemy = Hardest(level);
                    var session = Fighter(level, older, worn, (worn, held));
                    if (other > 0) session.Inventory.Set(Divine, other);
                    var root = Page(session, style);
                    panel.ShowArea(AreaOf(enemy).Id, enemy.Id);
                    Redraw();
                    string card = Texts(Card(root, enemy)), where = $"level {level}, {older} sets older, {held} {worn}, {other} better ones";
                    Assert.IsTrue(session.Combat.StartAreaCombat(AreaOf(enemy), enemy, style), session.Combat.LastMessage);
                    Redraw();
                    string fight = Texts(root.Q("combat-stage"));
                    Assert.AreEqual(fight.Contains(TooOld), card.Contains(TooOld), $"{where}\n{card}\n--\n{fight}");
                    if (older == 0) StringAssert.DoesNotContain("too old", card, where);
                    if (!card.Contains(TooOld)) continue;
                    warned++;
                    var wins = System.Text.RegularExpressions.Regex.Match(card, @"(About|Less than) [\d,]+ wins? before you fall\.");
                    if (wins.Success && held > 0) StringAssert.Contains(wins.Value, fight, where);
                }
            Assert.AreEqual(older == 2, warned > 0, $"{warned} cards"); // three sets older is crushed, which has its own words
        }

        /// <summary>An archer whose armour is too old and whose potions are weak: that takes a moment to work out. Until then the card says so, and nothing else.</summary>
        [Test]
        public void ACardThatDoesNotKnowYetSaysThatAndNotThatAllIsWell()
        {
            var session = Fighter(89, 2, "minor_health_potion", ("minor_health_potion", 5000));
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "veil_magus");
            var root = Page(session, "ranged");
            Assert.IsNull(session.Combat.OutlookSoon(enemy, "ranged", 0), "nobody has asked yet");
            panel.ShowArea(AreaOf(enemy).Id, enemy.Id); // there was no picture yet, so there is no time for it
            StringAssert.Contains(CombatManager.TryingOutText, Texts(Card(root, enemy)));
            StringAssert.DoesNotContain(TooOld, Texts(Card(root, enemy)));
            Redraw();
            StringAssert.Contains(TooOld, Texts(Card(root, enemy)));
            Assert.AreEqual(FightSafety.Dangerous, session.Combat.OutlookSoon(enemy, "ranged", 0)?.word, "from now on it is just looked up");
            Assert.IsTrue(session.Combat.IsLostByOldArmour(enemy, "ranged"));
        }

        [Test]
        public void TheCardAlsoWarnsWhileAnotherFightOrADungeonGoesOn()
        {
            var session = Fighter(49, 2, Medium, (Medium, 2000));
            var enemy = Hardest(49);
            var root = Page(session, "melee");
            panel.ShowArea(AreaOf(enemy).Id, enemy.Id);
            Redraw();
            string before = Texts(Card(root, enemy));
            StringAssert.Contains(TooOld, before);
            Assert.IsTrue(session.Combat.StartDungeon(database.Dungeons.OrderBy(d => d.RecommendedLevel).First(), "melee"), session.Combat.LastMessage);
            panel.ShowArea(AreaOf(enemy).Id, enemy.Id);
            Redraw();
            Assert.AreEqual(before, Texts(Card(root, enemy)));
        }

        [Test]
        public void HowSafeADungeonIsStandsDirectlyUnderItsNameAndOnAPhoneUnderTheButtonThatEntersIt()
        {
            var session = Fighter(50, 0, Large, (Large, 2000));
            var root = Page(session, "melee");
            foreach (bool phone in new[] { false, true })
            {
                root.EnableInClassList("computer", !phone);
                root.EnableInClassList("phone", phone);
                panel.ShowDungeons();
                var lines = root.Query<Label>("dungeon-bring").ToList();
                Assert.AreEqual(database.Dungeons.Count, lines.Count);
                foreach (var line in lines)
                {
                    int place = line.parent.IndexOf(line);
                    Assert.IsTrue(line.parent[place - 1].ClassListContains(phone ? "dungeon-start" : "dungeon-card__header"));
                    Assert.Less(place, line.parent.IndexOf(line.parent.Q(className: "dungeon-waves")), "above everything that needs scrolling");
                    Assert.IsNotNull(root.Q(className: "dungeon-start"));
                }
            }
        }

        // ---- Without any armour ----

        [Test] public void WhoWearsNoArmourIsToldFromLevelEightOn() => Cases.Run(this);
        private void WhoWearsNoArmourIsToldFromLevelEightOn([ValueSource(nameof(Styles))] string style, [Values(false, true)] bool fighting)
        {
            foreach (int level in new[] { 7, 8, 16 })
            {
                var session = Fighter(level, 0, null);
                var root = Page(session, style);
                if (fighting) Assert.IsTrue(session.Combat.StartAreaCombat(database.CombatAreas[0], database.CombatAreas[0].Enemies[0], style), session.Combat.LastMessage);
                Redraw();
                var view = root.Q("combat-stage");
                StringAssert.DoesNotContain("You wear no armor", Texts(view));
                Strip(session, style, Armour);
                Redraw();
                string note = $"You wear no armor. From enemies of level {CombatManager.CrushingFromLevel} on, one blow can take all your health.";
                Assert.AreEqual(level >= 8, Texts(view).Contains(note), $"level {level}");
                session.Equipment.Restore(style, EquipmentSlot.Boots, FightClimb.Fighter(database, level, level).Equipment.GetItemId(style, EquipmentSlot.Boots), database, 99);
                Redraw();
                StringAssert.DoesNotContain("You wear no armor", Texts(view), "with the first piece on it goes");
            }
        }

        // ---- The fight that is offered instead ----

        private static readonly string[] Kinds = { "tiny", "minor", "small", "medium", "large", "greater", "superior", "grand", "royal", "divine" };

        [Test] public void BetterPotionsNeverMakeTheOfferedFightWorse() => Cases.Run(this);
        private void BetterPotionsNeverMakeTheOfferedFightWorse([ValueSource(nameof(Styles))] string style)
        {
            foreach (int level in new[] { 40, 59, 75, 99 })
                for (int kind = 4; kind < Kinds.Length - 1; kind++)
                {
                    string plain = Kinds[kind] + "_health_potion", better = Kinds[kind + 1] + "_health_potion";
                    var enemy = Fighter(level, 0, plain, (plain, 5000)).Combat.BestHeldFight(style).enemy;
                    foreach (int few in new[] { 1, 30, 100 })
                    {
                        var with = Fighter(level, 0, better, (better, few), (plain, 5000)).Combat.BestHeldFight(style).enemy;
                        Assert.GreaterOrEqual(with?.Level ?? 0, enemy?.Level ?? 0, $"level {level}: {few} {better} and 5,000 {plain}");
                    }
                }
        }

        /// <summary>The whole ten hours, through the change from one kind to the next, with the luck of several nights.</summary>
        [Test] public void TheOfferedFightIsHeldForTheWholeNight() => Cases.Run(this);
        private void TheOfferedFightIsHeldForTheWholeNight([ValueSource(nameof(Styles))] string style)
        {
            foreach (int level in new[] { 45, 59, 80 })
                foreach (var potions in new[] { new[] { (Greater, 30L), (Large, 6000L) }, new[] { (Large, 200L), (Greater, 5000L) }, new[] { (Greater, 100L), (Large, 100L), (Divine, 3000L) } })
                {
                    var probe = Fighter(level, 0, potions[0].Item1, potions);
                    var (area, enemy) = probe.Combat.BestHeldFight(style);
                    if (enemy == null) continue;
                    for (int seed = 1; seed <= 3; seed++)
                    {
                        var session = Fighter(level, 0, potions[0].Item1, potions);
                        Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
                        UnityEngine.Random.InitState(seed);
                        for (double t = 0; t < 10 * 3600 && !session.Combat.IsDead; t += CombatManager.AwayStepSeconds) session.Combat.Tick(CombatManager.AwayStepSeconds);
                        Assert.IsFalse(session.Combat.IsDead, $"level {level}, {enemy.Id}, {string.Join(" ", potions)}, night {seed}");
                    }
                }
        }

        [Test]
        public void PotionsThatMayNotBeDrunkDoNotCount()
        {
            var session = Fighter(59, 0, Greater, (Greater, 30), (Large, 5000));
            int with = session.Combat.BestHeldFight("melee").enemy.Level;
            session.Combat.UseOtherPotions(false);
            Assert.Less(session.Combat.BestHeldFight("melee").enemy?.Level ?? 0, with);
        }
    }
}
