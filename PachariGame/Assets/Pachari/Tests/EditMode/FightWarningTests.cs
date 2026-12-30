using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>What pops up over a fight on the real page: the exclamation point of a heavy blow, when it lands.</summary>
    public class FightWarningTests : PageTests
    {
        private CombatPanel Panel => (CombatPanel)Get("combatPanel");
        private FightEffects Effects => (FightEffects)typeof(CombatPanel).GetField("effects", Hidden).GetValue(Panel);
        private VisualElement Scene => root.Q(className: "combat-scene");
        private GameSession session;
        private CombatManager Combat => session.Combat;

        private void Size(float width, float height, int percent, float pixels = 1f)
        {
            root.Q("profile-screen").style.display = DisplayStyle.None;
            PixelsPerPoint(pixels);
            typeof(VisualElement).GetMethod("SetSize", Hidden).Invoke(root.panel.visualTree, new object[] { new Vector2(width, height) });
            TextAt(percent);
            Pictures();
        }
        private void Pictures(int count = 5) { for (int i = 0; i < count; i++) { Panel.UpdateAnimation(0, .05f, false); Picture(50); } }

        // In points of the page: a computer, the Steam Deck, a small computer (both with larger pages), and a window of 1024 x 700.
        private static readonly (float width, float height, float scale)[] Windows = { (1920, 1080, 1f), (1518, 949, .84f), (1600, 900, 1.2f), (1741, 1190, .59f) };

        private void Fight(string enemyId, string style = "melee")
        {
            Prepare(style);
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == enemyId));
            Assert.IsTrue(Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == enemyId), style), Combat.LastMessage);
        }

        private void Prepare(string style)
        {
            session = RaidSimulation.Crafted(database, 99);
            foreach (string id in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id))) Combat.Records[id] = 1000;
            Call("Bind", session);
            Call("Select", database.Get(style));
        }

        private VisualElement Alert => Scene.Q("heavy-blow-alert");
        private Button StanceButton => root.Q<Button>("combat-stance");
        private bool IsWarned => Alert.style.display == DisplayStyle.Flex;
        private int calls, hits;
        private bool wasBlocked;
        private void OnHit(BossMove move) => hits++;

        private void FightStrong(Stance stance = Stance.Attack)
        {
            Prepare("melee");
            var foes = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (area: a, enemy: e))).Where(x => BossMoves.IsStrong(x.enemy)).OrderByDescending(x => x.enemy.Level);
            Assert.IsTrue(foes.Any(x => Combat.StartAreaCombat(x.area, x.enemy, "melee")), Combat.LastMessage); // the strongest one that is open
            Size(1920, 1080, 100);
            Combat.SetStance("melee", stance);
            Pictures(1);
            calls = hits = 0;
            Combat.HeavyBlowHit += OnHit;
            Effects.Moves.Call = () => calls++;
        }

        /// <summary>Lets the fight go on until so many seconds are left before a heavy blow.</summary>
        private void GoToWarning(double left = BossMoves.WarnSeconds)
        {
            for (int i = 0; i < 20 * 900; i++)
            {
                Combat.Tick(.05f);
                Panel.UpdateAnimation(0, .05f, false);
                if (Combat.Warning.move != null && Combat.Warning.seconds <= left) { Pictures(3); return; }
            }
            Assert.Fail("no heavy blow came");
        }

        /// <summary>Lets the blow come. True when it got through, false when it was blocked or the enemy fell before it.</summary>
        private bool GoOnUntilItLands()
        {
            int before = hits, blocked = 0, fallen = 0;
            void Count() => blocked++;
            void Fall(string _) => fallen++;
            Combat.AttackBlocked += Count;
            Combat.EnemyDefeated += Fall;
            for (int i = 0; i < 20 * 5 && Combat.Warning.move != null; i++)
            {
                Assert.IsFalse(IsWarned, "not before it lands");
                blocked = 0;
                Combat.Tick(.05f);
                Panel.UpdateAnimation(0, .05f, false);
            }
            Combat.AttackBlocked -= Count;
            Combat.EnemyDefeated -= Fall;
            Assert.IsNull(Combat.Warning.move);
            if (fallen == 0) Assert.AreEqual(blocked == 0 ? 1 : 0, hits - before, "it got through, or it was blocked");
            else Assert.LessOrEqual(hits - before, 1);
            wasBlocked = blocked > 0 && hits == before;
            Pictures(1);
            return hits > before;
        }

        private void GoOnUntilOneGetsThrough()
        {
            for (int i = 0; i < 40; i++) { GoToWarning(); if (GoOnUntilItLands()) return; }
            Assert.Fail("every heavy blow was blocked");
        }

        [Test]
        public void TheSoundIsOnlyForSomeoneWhoTakesTheBlowWhole()
        {
            foreach (bool isOpen in new[] { false, true })
                foreach (bool isInFront in new[] { false, true }) Assert.AreEqual(isOpen && isInFront, BossMoveFx.IsCalled(isOpen, isInFront));
            string key = "cue_" + Audio.SoundEffects.HeavyBlowWarning;
            Assert.IsTrue(Resources.LoadAll<AudioClip>(Audio.SoundEffects.ClipFolder).Any(c => c.name == key + "_1" && Audio.SoundEffects.SkillOf(c.name) == key));
            Assert.DoesNotThrow(Audio.SoundEffects.PlayHeavyBlowWarning, "no game is running here");
        }

        [Test]
        public void TheExclamationPointAndItsSoundComeOnlyWhenAHeavyBlowGetsThrough()
        {
            FightStrong();
            Assert.IsFalse(IsWarned);
            int landed = 0, blocked = 0;
            for (int blow = 1; blow <= 200 && (landed < 3 || blocked < 2); blow++)
            {
                GoToWarning();
                Assert.IsFalse(IsWarned, "nothing before it lands");
                Assert.AreEqual(DisplayStyle.Flex, root.Q("boss-warning").style.display.value, "the bar fills up as before");
                Assert.IsTrue(StanceButton.ClassListContains("stance--wanted"), "the button to press is lit");
                Assert.AreEqual(landed, calls);
                int before = hits;
                if (GoOnUntilItLands()) landed++; else if (wasBlocked) blocked++;
                Assert.AreEqual(landed, calls, "once for each one that got through, never for one that was blocked");
                Assert.AreEqual(hits > before, IsWarned);
                Assert.IsFalse(StanceButton.ClassListContains("stance--wanted"));
                if (IsWarned) Assert.AreEqual("!", ((Label)Alert).text);
                Picture((int)BossMoveFx.AlertMs + 50);
                Picture(50);
                Assert.IsFalse(IsWarned, "only for a moment");
            }
            Assert.GreaterOrEqual(landed, 3);
            Assert.GreaterOrEqual(blocked, 2);
        }

        [Test]
        public void NothingComesWhenTheFightEndsBeforeTheBlow()
        {
            FightStrong();
            GoToWarning(1);
            Combat.Stop();
            for (int i = 0; i < 40; i++) { Combat.Tick(.05f); Panel.UpdateAnimation(0, .05f, false); }
            Pictures();
            Assert.IsFalse(IsWarned);
            Assert.AreEqual((0, 0), (hits, calls));
        }

        [Test]
        public void NothingComesWhenTheEnemyFallsBeforeItsBlow()
        {
            FightStrong();
            var health = typeof(CombatManager).GetField("enemyHealth", Hidden);
            int fallen = 0;
            Combat.EnemyDefeated += _ => fallen++;
            for (int i = 0; i < 20 && fallen == 0; i++)
            {
                GoToWarning();
                hits = calls = fallen = 0;
                for (int t = 0; t < 20 * 5 && fallen == 0 && Combat.Warning.move != null; t++) { health.SetValue(Combat, 1); Combat.Tick(.05f); Panel.UpdateAnimation(0, .05f, false); }
                if (hits > 0) { fallen = 0; Picture((int)BossMoveFx.AlertMs + 50); Picture(50); }
            }
            Assert.AreEqual(1, fallen);
            Pictures();
            Assert.IsFalse(IsWarned);
            Assert.AreEqual((0, 0), (hits, calls));
        }

        /// <summary>The tower, raids and dungeons together: the page follows this player's own fighter, on every computer its own.</summary>
        [Test]
        public void WithOthersItComesWithTheBlowThatHitsThisPlayer([Values("melee", "ranged")] string style)
        {
            Size(1920, 1080, 100);
            var scene = new VisualElement();
            var foe = new VisualElement();
            scene.Add(foe);
            root.Add(scene);
            session = RaidSimulation.Crafted(database, 60, 100000);
            var boss = RaidCatalog.Find("galeshriek");
            var fighter = new RaidFighter(session, database, boss, 1, style, new System.Random(3));
            var effects = new FightEffects(scene, foe);
            effects.Moves = new BossMoveFx(scene, foe, () => fighter.Warning, () => true) { Call = () => calls++ };
            effects.Watch(fighter);
            Picture(50);
            Assert.IsTrue(LivelyTouches.IsShown(scene));
            calls = 0;
            var sign = scene.Q("heavy-blow-alert");
            for (int i = 0; i < 4 * 600 && !fighter.IsDown; i++)
            {
                int before = calls;
                fighter.Tick(.25f, new RaidMoment(boss.Foe(0, 60), 1, 1));
                effects.ShowFighter(style, 60);
                if (calls > before) { Assert.IsTrue(sign.style.display == DisplayStyle.Flex); Picture((int)BossMoveFx.AlertMs + 50); Picture(50); }
                Assert.IsTrue(sign.style.display == DisplayStyle.None, "never without a blow that got through");
            }
            Assert.Greater(calls, 2);
            effects.Watch(null);
            scene.RemoveFromHierarchy();
        }

        [Test]
        public void InTheOtherStancesItIsShownAndSilent([Values(Stance.Guard, Stance.HeavyBlows)] Stance stance)
        {
            FightStrong(stance);
            GoOnUntilOneGetsThrough();
            Assert.AreEqual(stance, Combat.StanceOf("melee"));
            Assert.IsTrue(IsWarned);
            Assert.AreEqual(0, calls);
            Assert.IsFalse(StanceButton.ClassListContains("stance--wanted"));
        }

        [Test]
        public void BehindAnotherWindowItIsSilent()
        {
            FightStrong();
            bool before = GameSettings.InBackground;
            GameSettings.InBackground = true;
            try { GoOnUntilOneGetsThrough(); Assert.IsTrue(IsWarned); Assert.AreEqual(0, calls); }
            finally { GameSettings.InBackground = before; }
        }

        [Test]
        public void WithoutFightEffectsItStandsThereAtOnce()
        {
            FightStrong();
            bool before = GameSettings.FightEffects;
            GameSettings.FightEffects = false;
            try
            {
                GoOnUntilOneGetsThrough();
                Assert.IsTrue(IsWarned);
                Assert.IsFalse(Alert.ClassListContains("move-alert--small"), "no jump");
            }
            finally { GameSettings.FightEffects = before; }
        }

        [Test]
        public void ItCoversNothingThatIsReadAtAnySize()
        {
            FightStrong();
            var plain = StanceButton.worldBound.size;
            GoToWarning(2);
            Assert.AreEqual(plain, StanceButton.worldBound.size, "the lit button is as large as before");
            var covered = new List<string>();
            foreach (var (width, height, scale) in Windows)
                foreach (int percent in GameSettings.TextPercents)
                {
                    Size(width, height, percent, scale);
                    Effects.Moves.Alert(); // as if it landed now: the bar still stands there
                    Pictures(6);
                    string where = $"{width}x{height}, {percent}%";
                    Rect at = Alert.worldBound, room = Scene.worldBound, foe = root.Q("combat-stage-enemy-portrait").worldBound;
                    Assert.IsTrue(IsWarned && at.width > 10, where);
                    Assert.IsTrue(at.xMin >= room.xMin && at.xMax <= room.xMax && at.yMin >= room.yMin && at.yMax <= room.yMax, $"{where}: {at} in {room}");
                    Assert.IsTrue(at.center.x > foe.xMin + foe.width * .25f && at.center.x < foe.xMax - foe.width * .25f, $"{where}: over the enemy, {at} on {foe}");
                    Assert.Less(at.center.y, foe.center.y, where + ": at its top");
                    var read = new[] { "boss-warning", "combat-stage-enemy-name", "combat-stage-enemy-fill", "combat-stage-enemy-health", "combat-stage-location" }.Select(name => root.Q(name));
                    var bar = root.Q("boss-warning");
                    var words = bar.Q<Label>();
                    if (bar.worldBound.Overlaps(Scene.Q(className: "combat-scene__pace").worldBound)) covered.Add($"{where}: the bar covers the words over it, {bar.worldBound}");
                    if (bar.worldBound.Overlaps(Scene.Q(className: "combat-enemy-sheet").worldBound)) covered.Add($"{where}: the bar covers what is known about the enemy, {bar.worldBound}");
                    if (words.MeasureTextSize(words.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > words.contentRect.width + 1) covered.Add($"{where}: {words.text} is cut");
                    foreach (var other in read.Append(Scene.Q(className: "combat-scene__pace")))
                        if (LivelyTouches.IsShown(other) && other.worldBound.width > 0 && at.Overlaps(other.worldBound))
                            covered.Add($"{where}: {other.name} {string.Join(" ", other.GetClasses())}, {at} on {other.worldBound}, bar {root.Q("boss-warning").worldBound}");
                }
            Assert.IsEmpty(covered, string.Join("\n", covered));
        }

        /// <summary>The whole warning is there before every heavy blow, also before the first one.</summary>
        [Test]
        public void EveryHeavyBlowIsShownForTheWholeTime()
        {
            foreach (var foe in database.CombatAreas.SelectMany(a => a.Enemies).Where(e => BossMoves.HeavyOf(e).Count > 0))
            {
                var (first, every) = BossMoves.RhythmOf(foe.AttackInterval);
                Assert.GreaterOrEqual(Math.Min(first, every) * foe.AttackInterval, BossMoves.WarnSeconds, foe.Id);
            }
        }

        /// <summary>The stance counts when the blow lands, so a press during the warning helps.</summary>
        [Test]
        public void APressDuringTheWarningStillHelps()
        {
            int Hurt(bool presses)
            {
                FightStrong();
                GoToWarning(1);
                Combat.FillHealth();
                if (presses) using (var press = NavigationSubmitEvent.GetPooled()) { press.target = StanceButton; StanceButton.SendEvent(press); }
                Assert.AreEqual(presses ? Stance.Guard : Stance.Attack, Combat.StanceOf("melee"));
                Pictures(1);
                Assert.AreNotEqual(presses, StanceButton.ClassListContains("stance--wanted"));
                Assert.IsFalse(IsWarned, "only when the blow lands");
                UnityEngine.Random.InitState(3);
                int withstood = 0;
                void Count(BossMove move, int struckBack) => withstood++;
                Combat.Withstood += Count;
                double before = Combat.DamageTaken;
                GoOnUntilItLands();
                Combat.Withstood -= Count;
                Assert.AreEqual(presses ? 1 : 0, withstood);
                return (int)(Combat.DamageTaken - before);
            }
            int open = Hurt(false), guarded = Hurt(true);
            Assert.Less(guarded, open);
        }
    }
}
