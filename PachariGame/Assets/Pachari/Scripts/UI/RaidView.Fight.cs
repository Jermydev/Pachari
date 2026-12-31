using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>The raid page during a fight and after it.</summary>
    public sealed partial class RaidView
    {
        private readonly Label fightBoss = Text("raid-fight__name"), fightClock = Text("raid-fight__clock"), fightHealth = Text("raid-bar__value"),
            fightWeak = Text("raid-fight__weak"), fightTemper = Text("raid-fight__temper"), fightWarning = Text("raid-fight__warning");
        private readonly VisualElement fightFill = Box("raid-bar__fill"), fightMarks = Box("raid-fight__marks");
        private readonly Image fightPicture = Picture("raid-fight__picture");
        // The party beside the boss, two on each side: standing and fighting on a computer. A phone shows the figures from the camp fire.
        private readonly PartyFighter[] partyFighters = new PartyFighter[RaidCatalog.MaximumPlayers];
        private readonly Image[] partyFigures = new Image[RaidCatalog.MaximumPlayers];
        private readonly Label ownName = Text("raid-fight__name"), ownHealth = Text("raid-bar__value"), ownHits = Text("raid__copy"), ownBrews = Text("raid__copy"), ownNote = Text("raid__why"), ownType = Text("raid__copy raid__own-type");
        private readonly SupplyText ownPotions = new("raid__copy");
        private readonly VisualElement ownBar = Box("raid-bar raid-bar--own"), ownFill = Box("raid-bar__fill raid-bar__fill--own");
        private readonly List<PlayerRow> group = new();
        private Button leaveButton;
        private VisualElement ownColumn, ownNoteBelow;
        private string markedBoss;
        private float leaveUntil;

        private readonly Image resultPicture = Picture("raid-result__picture");
        private readonly Label resultTitle = Text("raid-result__title"), resultReason = Text("raid__copy raid-result__line"), resultPay = Text("raid-result__pay"), resultWaits = Text("raid__copy raid-result__line waiting-goods"), resultGroup = Text("raid__copy raid-result__line");
        private readonly VisualElement resultLoot = Box("raid-result__loot");
        private RaidResult shownResult;
        private FightEffects effects;
        private BarrierBar barrierBar;

        private void BuildFight()
        {
            var top = Add(fightPage, Box("raid-fight__top"));
            var line = Add(top, Box("raid-fight__line"));
            line.Add(fightBoss);
            line.Add(fightClock);
            var bar = Add(top, Box("raid-bar raid-bar--boss"));
            foreach (var part in new VisualElement[] { fightFill, fightMarks, fightHealth }) bar.Add(part);
            var mood = Add(top, Box("raid-fight__line"));
            mood.Add(fightWeak);
            mood.Add(fightTemper);

            var columns = Add(fightPage, Box("raid__columns"));
            var own = ownColumn = Add(columns, Box("raid__column raid__column--own"));
            SoftShade.Behind(own);
            own.Add(ownName);
            ownBar.Add(ownFill);
            ownBar.Add(ownHealth);
            own.Add(ownBar);
            own.Add(ownHits);
            own.Add(ownPotions);
            own.Add(ownBrews);
            own.Add(ownType);
            own.Add(ownNote);
            Add(own, Box("raid__space"));
            leaveButton = Add(own, MakeButton("", Leave, "raid-leave", "button--danger"));

            var scene = Add(ownNoteBelow = Add(columns, Box("raid-fight__middle")), Box("raid-fight__scene"));
            scene.Add(fightPicture);
            for (int i = 0; i < partyFigures.Length; i++)
            {
                partyFigures[i] = Add(scene, Picture("raid-fight__friend raid-fight__friend--" + (i + 1)));
                SetDisplay(partyFigures[i], false);
            }
            foreach (int place in new[] { 3, 4, 1, 2 }) // who stands in front is drawn last
            {
                scene.Add((partyFighters[place - 1] = new PartyFighter(place)).Root);
                SetDisplay(partyFighters[place - 1].Root, false);
            }
            float before = Time.realtimeSinceStartup;
            scene.schedule.Execute(() =>
            {
                float now = Time.realtimeSinceStartup, delta = Mathf.Min(.1f, now - before);
                before = now;
                if (onPhone || !LivelyTouches.IsShown(scene)) return;
                foreach (var one in partyFighters) if (one.Root.style.display != DisplayStyle.None) one.Move(now, delta, GameSettings.FightEffects);
            }).Every(33);
            scene.Add(fightWarning);
            effects = new FightEffects(scene, fightPicture)
            {
                OwnSide = 1f,
                FoeHealth = () => raids.Board.fight.maximum,
                FoeIsWeak = () => raids.Fighter is { } me && session.Combat.IsRight(me.Boss.Foe(raids.Board.fight.phase, raids.BestLevel), me.Style),
                OwnType = () => session.Combat.DamageTypeOf(raids.Style),
                FoeIsBoss = () => raids.Fighter is { } me && (!me.Boss.IsDungeon || me.Boss.Wave(raids.Board.fight.phase).Enemy.IsBoss)
            };

            effects.Moves = new BossMoveFx(scene, fightPicture, () => formChange?.IsBeforeSwap == true ? default : raids?.Fighter?.Warning ?? default,
                () => session?.Combat.StanceOf(raids.Style) == Stance.Attack);
            effects.Specials = new SpecialBar(() => SpecialsWanted?.Invoke());
            scene.Add(effects.Specials.Root);
            effects.Specials.Root[0].AddToClassList(PadNavigator.StartClass); // a press by mistake only opens a window there, and does not give up

            var others = Add(columns, Box("raid__column raid__column--last raid__column--group"));
            SoftShade.Behind(others);
            Caption(others, "Your party");
            others.Add(fightRoles);
            for (int i = 0; i < RaidCatalog.MaximumPlayers; i++)
            {
                var row = Add(others, MakePlayerRow(group));
                group[i].Fill = Add(Add(row, Box("raid-bar raid-bar--small")), Box("raid-bar__fill raid-bar__fill--own"));
            }
        }

        /// <summary>What the player has to know stands under the gear, or under the enemy when a computer's page is too small to say all of it in one column.</summary>
        internal static void PlaceNote(Label note, VisualElement column, VisualElement middle)
        {
            bool small = IsInside(middle, "computer") && new[] { "screen--low", "text-125", "text-140" }.Any(size => IsInside(middle, size));
            if (note.parent == (small ? middle : column)) return;
            if (small) middle.Add(note);
            else column.Insert(column.IndexOf(column.Q(className: "raid__space")), note);
        }

        /// <summary>The player wants to choose special attacks.</summary>
        public event Action SpecialsWanted;

        // There is no way back into a raid, so giving up takes a second click.
        private void Leave()
        {
            bool sure = raids.Fighter?.Boss.IsGiant == true || Time.realtimeSinceStartup < leaveUntil;
            leaveUntil = sure ? 0 : Time.realtimeSinceStartup + 4f;
            if (sure) raids.LeaveFight();
            Refresh();
        }

        private void RefreshFight(RaidFightLine fight)
        {
            effects.Watch(raids.Fighter);
            if (raids.Fighter is { } own) effects.ShowFighter(own.Style, session.Skills.GetLevel(own.Style));
            effects.WatchFriends(fight, raids.LocalKey);
            var boss = raids.FindBoss(fight.boss);
            if (boss == null) return;
            string weak = DamageWords.Kinds(boss.WeakIn(fight.phase));
            double elapsed = raids.FightElapsed;
            fightBoss.text = boss.IsGiant ? boss.Name : $"{boss.Name} · Level {boss.Level}";
            fightClock.text = elapsed < 0 ? $"Starts in {Math.Ceiling(-elapsed):0} s"
                : boss.IsGiant ? GiantPart() : $"Time left {Clock(boss.Minutes * 60 - elapsed)}";
            fightHealth.text = $"{fight.health:N0} / {fight.maximum:N0}";
            SetBar(fightFill, fight.maximum > 0 ? fight.health / fight.maximum : 0);
            if (!boss.IsDungeon && markedBoss != boss.Id)
            {
                // A line where the weakness changes.
                markedBoss = boss.Id;
                fightPicture.image = Resources.Load<Texture2D>(PicturePath + boss.Id);
                ShowPlace(boss.Dungeon?.Id);
                fightMarks.Clear();
                for (int i = 1; i < boss.Phases; i++) Add(fightMarks, Box("raid-fight__mark")).style.left = Length.Percent(100f * i / boss.Phases);
            }
            fightWeak.tooltip = DamageWords.ElementAndDodge(boss.SpotIn(fight.phase));
            fightWeak.text = weak.Length == 0 ? "No weakness" : $"Weak to {weak}{(boss.IsDungeon ? "" : " now")}";
            fightTemper.text = boss.IsGiant ? "" : RaidCatalog.TemperText(fight.Temper);
            if (boss.IsDungeon) RefreshWave(boss, fight);

            string warning = fight.recovering ? "It is recovering. At least 2 players have to keep hitting it."
                : boss.IsGiant && !fight.counting && elapsed >= 0 ? "Your hits only count while 2 or more players are hitting it." : "";
            fightWarning.text = warning;
            SetDisplay(fightWarning, warning.Length > 0);

            RefreshOwn(boss);

            var fighters = fight.fighters.Where(f => !boss.IsGiant || !f.gone).ToList();
            var roles = Raids.GroupOf(fight);
            SetDisplay(fightRoles, !roles.IsNone);
            fightRoles.text = $"Everyone gets: {roles.Text}";
            for (int i = 0; i < group.Count; i++)
            {
                ShowFigure(partyFigures[i], i < fighters.Count ? fighters[i] : null);
                ShowFighter(partyFighters[i], i < fighters.Count ? fighters[i] : null);
                SetDisplay(group[i].Root, i < fighters.Count);
                if (i >= fighters.Count) continue;
                var fighter = fighters[i];
                bool down = fighter.gone || (fighter.health <= 0 && fighter.maximum > 0);
                group[i].Name.text = Titled(fighter.name, fighter.player);
                string role = RoleName(fighter.role);
                group[i].State.text = $"{(down ? fighter.player == raids.LocalKey && raids.Fighter?.HasLeft == true ? "Gave up" : "Fallen" : StyleName(fighter.style))}{(role.Length > 0 ? " · " + role : "")} · {fighter.damage:N0} damage";
                SetBar(group[i].Fill, down ? 0 : fighter.maximum > 0 ? (double)fighter.health / fighter.maximum : 1);
                group[i].Root.EnableInClassList("raid-player--down", down);
            }
            MakeEven(group.Take(fighters.Count).Select(row => row.State).ToList());
        }

        /// <summary>Where the words of one player need a second line, all of them get the room, so that no one stands higher than the others.</summary>
        internal static void MakeEven(IReadOnlyList<Label> states)
        {
            if (states.Count == 0 || !(states[0].contentRect.width > 0f)) return;
            float most = states.Max(s => s.MeasureTextSize(s.text, s.contentRect.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined).y);
            foreach (var state in states) if (state.style.minHeight.value.value != most) state.style.minHeight = most;
        }

        // Class and level give the figure, as at the fire. Who has fallen turns dark and stays where they are.
        private void ShowFigure(Image figure, RaidFighterLine fighter)
        {
            SetDisplay(figure, fighter != null && onPhone);
            if (fighter == null || !onPhone) return;
            var picture = FigureOf(fighter.style, LevelOf(fighter));
            if (figure.image != picture) figure.image = picture;
            bool down = fighter.gone || (fighter.health <= 0 && fighter.maximum > 0);
            figure.tintColor = down ? new Color(.5f, .44f, .5f) : new Color(.96f, .91f, .88f);
        }

        private void ShowFighter(PartyFighter one, RaidFighterLine fighter)
        {
            SetDisplay(one.Root, fighter != null && !onPhone);
            if (fighter != null && !onPhone)
                one.Show(fighter.player, fighter.name, fighter.style, fighter.damage, fighter.gone || (fighter.health <= 0 && fighter.maximum > 0), fighter.player == raids.LocalKey);
        }

        // The header says when the weekend ends, so here it is how far the player is on the way to the reward.
        private string GiantPart()
        {
            var part = raids.Board.giant.parts.Find(p => p.player == raids.LocalKey);
            return part == null || part.pool <= 0 ? "" : $"{100 * part.damage / part.pool:0}% of your part done, {100 * RaidCatalog.FairPart:0}% needed";
        }

        private void RefreshOwn(RaidBoss boss)
        {
            var me = raids.Fighter;
            PlaceNote(ownNote, ownColumn, ownNoteBelow);
            ownName.text = me == null ? "You are watching" : session.ProfileName;
            foreach (var part in new VisualElement[] { ownBar, ownHits, ownPotions, ownType }) SetDisplay(part, me != null);
            ownBrews.text = session.BrewNote;
            SetDisplay(ownBrews, ownBrews.text.Length > 0);
            if (me == null)
            {
                SetDisplay(leaveButton, false);
                SetDisplay(ownNote, true);
                ownNote.text = "Your friends are fighting. You can join the next fight.";
                return;
            }
            barrierBar ??= new BarrierBar(ownFill, "raid-bar__fill");
            // The Warder's shield lies on top like a mage's barrier.
            barrierBar.Set(me.Health, me.MaximumHealth, me.Barrier + me.Shield, me.MaximumBarrier + me.MaximumShield);
            ownBar.tooltip = (BarrierBar.Text(me.Barrier, me.MaximumBarrier) + (me.MaximumShield > 0 ? $"The Warder's shield: {me.Shield:N0} of {me.MaximumShield:N0}." : "")).Trim();
            ownHealth.text = $"{me.Health:N0} / {me.MaximumHealth:N0}";
            ownHits.text = $"Your last hit: {me.LastHit:N0}\nIts last hit on you: {me.LastBlowText}";
            var potion = database.FindItem(session.Equipment.GetItemId("combat", Items.EquipmentSlot.Potion));
            long left = potion == null ? 0 : session.Inventory.Count(potion.Id);
            bool needsNone = !onPhone && potion == null && SupplyText.NeedsNoPotions(me.Supplies);
            string drinks = needsNone ? "" : potion == null ? "Your potion slot is empty." : $"{potion.DisplayName}: {left:N0} left, used below {session.Combat.AutoPotionPercent}% health";
            string ammo = session.Combat.AmmoLine(me.Style);
            ownPotions.Show(ammo.Length > 0 ? $"{drinks}\n{ammo}".TrimStart() : drinks, me.Supplies, session.Combat, me.Style, inGroup: true);
            ownPotions.EnableInClassList("raid__copy--bad", left == 0 && !needsNone || session.Combat.IsMakeshift(me.Style));
            var foe = boss.Foe(raids.Board.fight.phase, raids.BestLevel);
            var (spot, match) = (foe.Spot, session.Combat.MatchOf(foe, me.Style));
            string suits = spot.CanBeMissed ? $"\nHit chance {session.Combat.HitChance(foe, me.Style)}%"
                : match == TypeMatch.Right ? $"\nRight for this part: {session.Combat.WeakBonus(foe, me.Style)}% more damage." : "";
            ownType.text = $"{StyleName(me.Style)} · {session.Combat.HitText(me.Style)}{suits}";
            string advice = me.Rule is { } rule ? $"{rule.Name}: {rule.TextTogether} {rule.HelpLine(me.Style)}" : "";
            string note = me.IsDown ? boss.IsGiant ? $"You have fallen. You stand up again in {Math.Ceiling(me.PauseLeft):0} s." : me.HasLeft ? "You gave up. The others fight on." : "You have fallen. The others fight on."
                : boss.IsDungeon && raids.WaveRestLeft > 0 ? $"The next wave comes in {Math.Ceiling(raids.WaveRestLeft):0} s."
                : me.SwitchSecondsLeft > 0 ? $"Changing weapons: {Math.Ceiling(me.SwitchSecondsLeft):0} s"
                : advice;
            // First of all, and all the time: nobody is hit by a crushing blow without having read of it.
            string crushing = me.IsDown ? "" : session.Combat.CrushingNow(boss, me.Style);
            if (crushing.Length > 0) note = note.Length > 0 ? $"{crushing}\n\n{note}" : crushing;
            ownNote.text = note;
            SetDisplay(ownNote, note.Length > 0);
            leaveButton.text = boss.IsGiant ? "Stop fighting" : Time.realtimeSinceStartup < leaveUntil ? "Click again to give up" : "Give up";
            SetDisplay(leaveButton, boss.IsGiant || !me.IsDown);
        }

        private static string Clock(double seconds)
        {
            int whole = Math.Max(0, (int)Math.Ceiling(seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }

        private void BuildResult()
        {
            var panel = Add(resultPage, Box("raid-result"));
            SoftShade.Behind(panel);
            foreach (var part in new VisualElement[] { resultPicture, resultTitle, resultReason, resultPay, resultLoot, resultWaits, resultParty, resultGroup }) panel.Add(part);
            Add(panel, MakeButton("Close", () => { raids.CloseResult(); Refresh(); }, "raid-result-close", "button--primary"));
        }

        private void RefreshResult()
        {
            var result = raids.Result;
            // Also for a result that is shown already: the things come as soon as a slot is free.
            string waits = WaitingGoods.Text(session, database, item => result.Loot.Any(l => l.item == item));
            if (resultWaits.text != waits) resultWaits.text = waits;
            SetDisplay(resultWaits, waits.Length > 0);
            if (result == shownResult) return;
            shownResult = result;
            resultPicture.image = PictureOf(result.Boss, large: true);
            resultPicture.EnableInClassList("raid-result__picture--beaten", result.Won);
            resultTitle.text = result.CutShort ? "The fight has ended" : result.Boss.IsDungeon ? DungeonResultTitle(result) : result.Won ? $"{result.Boss.Name} is beaten" : result.Left ? "You left the raid" : "The raid is lost";
            resultTitle.EnableInClassList("raid-result__title--won", result.Won);
            string reason = result.Won && !result.Boss.IsGiant ? "" : result.Left ? "You gave up." : result.Reason;
            if (result.SmallPart) reason = $"You did less than {RaidCatalog.FairPart * 100:0}% of an even part, so you get a part of the reward.";
            else if (result.Boss.IsDungeon && !result.Won && !result.CutShort) reason = $"{reason} You lose nothing, and the waves you beat are paid.";
            else if (!result.Won && !result.CutShort) reason = (reason + " You lose nothing, and the damage you did still pays a part of the reward.").Trim();
            resultReason.text = reason;
            SetDisplay(resultReason, reason.Length > 0);
            var pay = new List<string>();
            if (result.Gold > 0) pay.Add($"{result.Gold:N0} gold");
            pay.AddRange(result.Xp.Select(x => $"{x.xp:N0} {StyleName(x.skillId)} XP"));
            if (result.NewTrophy) pay.Add($"A trophy for your camp: +{RaidCatalog.TrophyXpPercent}% gathering and crafting XP (not Farming)");
            if (result.FoundMap) pay.Add("The map to Starfall Summit");
            resultPay.text = string.Join("\n", pay);
            resultLoot.Clear();
            foreach (var (item, count) in result.Loot)
                Hover(ResultItem(item.Icon, $"{count} × {item.DisplayName}"), () => item.Id);
            if (result.NewTrophy) ResultItem(TrophyPicture(result.Boss.Id), $"{result.Boss.Name} trophy");
            resultGroup.text = string.Join("\n", result.Group.OrderByDescending(f => f.damage).Select(f => $"{f.name}: {f.damage:N0} damage{(result.Left && f.player == raids.LocalKey ? ", gave up" : f.gone || f.health <= 0 ? ", fallen" : "")}"));
            SetDisplay(resultGroup, result.Group.Count > 0 && onPhone);
            if (!onPhone) { ShowPlace(result.Boss.Dungeon?.Id); ShowResultParty(result); }
        }

        private VisualElement ResultItem(Texture2D picture, string text)
        {
            var chip = Add(resultLoot, Box("raid-result__item"));
            var icon = Add(chip, Picture("raid-result__icon"));
            GearPicture.ShowSmall(icon, picture);
            Add(chip, Text("raid__copy")).text = text;
            return icon;
        }
    }
}
