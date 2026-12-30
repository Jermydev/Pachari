using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.RaidView;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The page of the Endless Tower, in the style of the raid page. Before a climb: the rules, the first floors and the
    /// best floors. During it: this floor, the player and the floor above. Afterwards: what it came to. Built once in
    /// code; <see cref="Refresh"/> only changes texts and bars.
    /// </summary>
    public sealed class TowerView
    {
        private sealed class FloorRow { public VisualElement Root; public Image Icon; public Label Name, Info, Edge; }

        private const int FloorsShown = 6;

        public VisualElement Element { get; } = Box("detail raid tower");

        private readonly SkillDatabase database;
        private readonly VisualElement gatePage = Box("raid__page"), climbPage = Box("raid__page"), resultPage = Box("raid__page raid__page--center");
        private readonly Label best = Text("raid__countdown");
        private readonly VisualElement rewards = Box("tower-rewards"), resultFirst = Box("tower-result__firsts");
        private string rewardsShown;
        private readonly Label records = Text("raid__copy"), why = Text("raid__why");
        private readonly List<FloorRow> firstFloors = new();
        private readonly List<Button> gateStyles = new(), climbStyles = new();
        private readonly Button enterButton, leaveButton;

        private readonly Label floorName = Text("raid-fight__name"), floorClock = Text("raid-fight__clock"), foeHealth = Text("raid-bar__value"), foeWeak = Text("raid-fight__weak"), foeKind = Text("raid-fight__temper");
        private readonly VisualElement foeFill = Box("raid-bar__fill"), ownFill = Box("raid-bar__fill raid-bar__fill--own");
        private readonly Image foePicture = Picture("raid-fight__picture");
        private readonly PicturesAhead foesAhead = new(); // of this floor and the next
        private readonly Label ownName = Text("raid-fight__name"), ownHealth = Text("raid-bar__value"), ownHits = Text("raid__copy"), ownBrews = Text("raid__copy"), ownNote = Text("raid__why");
        private readonly SupplyText ownPotions = new("raid__copy");
        private readonly FloorRow nextFloor;
        private readonly VisualElement ownColumn, ownNoteBelow;
        private readonly Label nextNote = Text("raid__copy"), soFar = Text("raid__copy");

        private readonly Label resultTitle = Text("raid-result__title"), resultText = Text("raid__copy raid-result__line"), resultPay = Text("raid-result__pay");
        private readonly Button againButton;

        private GameSession session;
        private EndlessTower tower;
        private FightEffects effects;
        private BarrierBar barrierBar;
        private int shownWeek = -1;

        public const string ClassStays = "You can change your class in the rest before the next floor.";

        public TowerView(SkillDatabase database, Action back)
        {
            this.database = database;
            Element.Add(ground);
            Element.name = "tower-view";
            Element.style.display = DisplayStyle.None;
            Element.Add(header);
            var title = Add(header, Box("raid__title"));
            Add(title, new Label("The Endless Tower")).AddToClassList("detail__name");
            title.Add(best);
            Add(header, MakeButton("Back to combat", back, "tower-back", "word-button"));
            foreach (var page in new[] { gatePage, climbPage, resultPage }) Element.Add(page);

            // At the gate.
            var columns = Add(gatePage, Box("raid__columns"));
            SoftShade.Behind(columns);
            var left = Add(columns, Box("raid__column raid__column--boss"));
            Caption(left, "How it works");
            Add(left, Text("raid__copy")).text = "Each floor is stronger than the one below, and every 10th is a boss.";
            Add(left, Text("raid__copy")).text = $"You get {TowerCatalog.RestHealing * 100:0}% of your health back after a floor, and before the next one you can change your class, weapon, points or element.";
            Add(left, Text("raid__copy")).text = "Every floor pays gold and XP at once, and falling costs nothing.";
            Add(left, Text("raid__copy")).text = "Your other work and your brews wait, and your own fight starts over. Closing the game ends the climb.";
            Caption(left, "Rewards");
            left.Add(rewards);
            var middle = Add(columns, Box("raid__column raid__column--supplies"));
            Caption(middle, "This week's first floors");
            var floors = Add(middle, Box("tower-floors"));
            for (int i = 0; i < FloorsShown; i++) firstFloors.Add(MakeFloorRow(floors));
            var right = Add(columns, Box("raid__column raid__column--last"));
            Caption(right, "Your climbs");
            right.Add(records);
            right.Add(figure);
            Caption(right, "Your class");
            right.Add(MakeStyles(gateStyles, "tower-style-"));
            right.Add(why);
            enterButton = Add(Add(right, Box("raid__buttons")), MakeButton("Climb the tower", () => { tower.Enter(); Refresh(); }, "tower-enter", "button--primary"));

            // On a floor.
            var top = Add(climbPage, Box("raid-fight__top"));
            var line = Add(top, Box("raid-fight__line"));
            line.Add(floorName);
            line.Add(floorClock);
            var bar = Add(top, Box("raid-bar raid-bar--boss"));
            bar.Add(foeFill);
            bar.Add(foeHealth);
            var mood = Add(top, Box("raid-fight__line"));
            mood.Add(foeWeak);
            mood.Add(foeKind);
            columns = Add(climbPage, Box("raid__columns"));
            var own = ownColumn = Add(columns, Box("raid__column raid__column--own"));
            SoftShade.Behind(own);
            own.Add(ownName);
            var ownBar = Add(own, Box("raid-bar raid-bar--own"));
            ownBar.Add(ownFill);
            ownBar.Add(ownHealth);
            ownHits.AddToClassList("raid__hits");
            own.Add(ownHits);
            own.Add(ownPotions);
            own.Add(ownBrews);
            Caption(own, "Your class");
            own.Add(MakeStyles(climbStyles, "tower-change-"));
            own.Add(ownNote);
            Add(own, Box("raid__space"));
            leaveButton = Add(own, MakeButton("Leave the tower", () => { tower.Leave(); Refresh(); }, "tower-leave", "button--danger"));
            var scene = Add(ownNoteBelow = Add(columns, Box("raid-fight__middle")), Box("raid-fight__scene"));
            scene.Add(foePicture);
            effects = new FightEffects(scene, foePicture)
            {
                OwnSide = 1f,
                FoeHealth = () => tower.Floor.Health, FoeIsBoss = () => tower.Floor.IsBoss, FoeIsWeak = () => session.Combat.IsRight(tower.Floor.Foe, tower.Style),
                OwnType = () => session.Combat.DamageTypeOf(tower.Style)
            };
            effects.Moves = new BossMoveFx(scene, foePicture, () => tower?.Fighter?.Warning ?? default, () => session?.Combat.StanceOf(tower.Style) == Stance.Attack);
            effects.Specials = new SpecialBar(() => SpecialsWanted?.Invoke());
            scene.Add(effects.Specials.Root);
            var next = Add(columns, Box("raid__column raid__column--last raid__column--group"));
            SoftShade.Behind(next);
            Caption(next, "The next floor");
            nextFloor = MakeFloorRow(next);
            next.Add(nextNote);
            next.Add(typePicker = new DamageTypePicker(Refresh) { Foe = () => tower?.Floor?.Foe?.Spot }); // in the rest before that floor it can be changed
            Caption(next, "This climb");
            next.Add(soFar);

            // Down again.
            var panel = Add(resultPage, Box("raid-result"));
            SoftShade.Behind(panel);
            foreach (var part in new VisualElement[] { resultTitle, resultText, resultPay, resultFirst }) panel.Add(part);
            var ways = Add(panel, Box("raid__buttons tower-result__ways"));
            againButton = Add(ways, MakeButton("Climb again", () => { tower.Enter(); Refresh(); }, "tower-again", "button--primary"));
            Add(ways, MakeButton("Close", () => { tower.CloseResult(); Refresh(); }, "tower-result-close"));
            ArrangeForPhone(false);
        }

        /// <summary>The player wants to choose special attacks.</summary>
        public event Action SpecialsWanted;
        private DamageTypePicker typePicker;

        /// <summary>A phone has little height: the button to leave goes into the corner of the enemy's picture, and what the tower is about can be pushed up.</summary>
        public void ArrangeForPhone(bool on)
        {
            onPhone = on;
            Element.EnableInClassList("tower--place", !on);
            foreach (var (label, words) in captions) label.text = on ? words.ToUpperInvariant() : words;
            SetDisplay(figure, !on);
            shownWeek = -1;
            (on ? foePicture.parent : ownColumn).Add(leaveButton);
            if (on == (aboutScroll != null)) return;
            var from = rewards.parent;
            var to = on ? aboutScroll = new ScrollView() : aboutScroll.parent;
            if (on) aboutScroll.AddToClassList("raid__scroll");
            foreach (var part in from.Children().ToList()) to.Add(part);
            if (on) from.Add(aboutScroll);
            else { aboutScroll.RemoveFromHierarchy(); aboutScroll = null; }
            Refresh();
        }
        private ScrollView aboutScroll;

        // On a computer the page is the tower itself, and no box is round any of it. A phone keeps its columns.
        private bool onPhone;
        private readonly VisualElement header = Box("raid__header tower-header"), ground = Box("raid-ground");
        private readonly Image figure = Picture("tower-figure");
        private readonly List<(Label label, string words)> captions = new();

        /// <summary>A small heading: plain on a computer, in capitals on a phone.</summary>
        private void Caption(VisualElement parent, string words)
        {
            var label = Add(parent, Text("raid__caption"));
            captions.Add((label, words));
        }

        /// <summary>Adds something beside the button that starts a climb.</summary>
        public void AddBesideEnter(VisualElement element) => enterButton.parent.Add(element);

        /// <summary>Puts the saved gear sets under each choice of style: at the gate and on a floor.</summary>
        public void AddGearSets(Func<VisualElement> strip)
        {
            foreach (var styles in new[] { gateStyles, climbStyles })
                styles[0].parent.parent.Insert(styles[0].parent.parent.IndexOf(styles[0].parent) + 1, strip());
        }

        public bool Visible
        {
            get => Element.style.display != DisplayStyle.None;
            set { SetDisplay(Element, value); ground.style.backgroundImage = value && !onPhone ? DungeonScenes.Style(DungeonScenes.Hall) : StyleKeyword.Null; if (value) Refresh(); else foesAhead.LetGo(); }
        }

        public void Bind(GameSession newSession)
        {
            session = newSession;
            tower = newSession?.Tower;
            shownWeek = -1;
            Refresh();
        }

        public void Refresh()
        {
            if (tower?.Fighter == null) effects?.Watch(null);
            if (tower == null || !Visible) return;
            best.text = tower.BestFloor > 0 ? $"Best floor: {tower.BestFloor}" : "";
            best.style.display = tower.BestFloor > 0 ? DisplayStyle.Flex : DisplayStyle.None; // no empty badge before the first climb
            bool climbing = tower.IsRunning, result = !climbing && tower.Result != null;
            SetDisplay(climbPage, climbing);
            SetDisplay(resultPage, result);
            SetDisplay(gatePage, !climbing && !result);
            SetDisplay(header, onPhone || !climbing);
            if (climbing) RefreshClimb();
            else if (result) RefreshResult();
            else RefreshGate();
        }

        private void RefreshGate()
        {
            int next = TowerCatalog.NextRewardAfter(tower.PaidFloor);
            int weekly = Math.Max(1, tower.WeekBest);
            string now = $"{next} {tower.WeekBest}";
            if (now != rewardsShown)
            {
                rewardsShown = now;
                rewards.Clear();
                void Line(string words) => Add(rewards, Text("raid__copy")).text = words;
                Line($"Every 5th floor pays a reward the first time. Floor {next}:");
                rewards.Add(RewardChip(TowerCatalog.FirstTimeReward(next)));
                if (tower.WeekBest > 0)
                {
                    Line($"At the end of this week, for floor {weekly}. A higher floor pays more:");
                    rewards.Add(RewardChip(TowerCatalog.WeeklyReward(weekly)));
                }
                else Line("On Monday your best floor of the week pays a little more, and the floors change.");
            }
            var left = tower.UntilNextWeek;
            records.text = $"Best floor ever: {FloorText(tower.BestFloor)}\nBest floor this week: {FloorText(tower.WeekBest)}\n" +
                $"The week ends in {(left.TotalDays >= 1 ? $"{(int)left.TotalDays} d {left.Hours} h" : $"{(int)left.TotalHours} h {left.Minutes} min")}";
            int week = TowerCatalog.WeekOf(tower.Clock.LocalNow);
            if (week != shownWeek)
            {
                shownWeek = week;
                var pool = TowerCatalog.Pool(database);
                for (int i = 0; i < firstFloors.Count; i++) Fill(firstFloors[i], TowerCatalog.Floor(pool, week, i + 1));
            }
            RefreshStyles(gateStyles, null, style => session.Combat.FirstCrushingFloor(style) is > 0 and <= FloorsShown);
            string reason = tower.WhyNot();
            why.text = reason.Length > 0 ? reason : session.Combat.TowerWarning(tower.Style);
            SetDisplay(why, why.text.Length > 0);
            enterButton.SetEnabled(reason.Length == 0);
            if (!onPhone) figure.image = MainScreenController.ClassPicture(tower.Style);
        }

        private void RefreshClimb()
        {
            effects.Watch(tower.Fighter);
            effects.ShowFighter(tower.Fighter.Style, session.Skills.GetLevel(tower.Fighter.Style));
            var floor = tower.Floor;
            var me = tower.Fighter;
            bool resting = tower.RestLeft > 0;
            PlaceNote(ownNote, ownColumn, ownNoteBelow);
            floorName.text = $"Floor {floor.Number}: {floor.Foe.DisplayName}";
            floorClock.text = resting ? $"Starts in {Math.Ceiling(tower.RestLeft):0} s" : "";
            foeHealth.text = $"{Math.Ceiling(tower.FloorHealth):N0} / {floor.Health:N0}";
            SetBar(foeFill, tower.FloorHealth / floor.Health);
            foeWeak.text = $"Weak to {DamageWords.Kinds(floor.WeakTo)}";
            foeWeak.tooltip = DamageWords.ElementAndDodge(floor.Foe.Spot);
            foeKind.text = floor.IsBoss ? "Boss floor" : "";
            foesAhead.Ask(floor, floor.Foe, tower.Next?.Foe);
            foePicture.image = floor.Foe.Picture;

            ownName.text = session.ProfileName;
            barrierBar ??= new BarrierBar(ownFill, "raid-bar__fill");
            barrierBar.Set(me.Health, me.MaximumHealth, me.Barrier, me.MaximumBarrier);
            ownFill.parent.tooltip = BarrierBar.Text(me.Barrier, me.MaximumBarrier).Trim();
            ownHealth.text = $"{me.Health:N0} / {me.MaximumHealth:N0}";
            ownHits.text = $"Your last hit: {me.LastHit:N0}\nIts last hit on you: {me.LastBlowText}";
            var potion = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
            long potions = potion == null ? 0 : session.Inventory.Count(potion.Id);
            bool needsNone = !onPhone && potion == null && SupplyText.NeedsNoPotions(me.Supplies);
            string drinks = needsNone ? "" : potion == null ? "Your potion slot is empty." : $"{potion.DisplayName}: {potions:N0} left, used below {session.Combat.AutoPotionPercent}% health";
            string ammo = session.Combat.AmmoLine(me.Style);
            ownPotions.Show(ammo.Length > 0 ? $"{drinks}\n{ammo}".TrimStart() : drinks, me.Supplies, session.Combat, me.Style, inGroup: true);
            ownPotions.EnableInClassList("raid__copy--bad", potions == 0 && !needsNone || session.Combat.IsMakeshift(me.Style));
            ownBrews.text = session.BrewNote;
            SetDisplay(ownBrews, ownBrews.text.Length > 0);
            RefreshStyles(climbStyles, floor, style => session.Combat.CanBeCrushed(floor.Foe, style));
            foreach (var button in climbStyles)
            {
                if (tower.IsFixed) button.SetEnabled(false);
                button.tooltip = tower.IsFixed ? ClassStays : "";
            }
            string note = me.SwitchSecondsLeft > 0 ? $"Changing weapons: {Math.Ceiling(me.SwitchSecondsLeft):0} s"
                : !tower.IsFixed && tower.AdvisedStyle(floor) is { } better ? $"Your {StyleName(better)} hits it harder." : "";
            typePicker.Refresh(session.Combat, me.Style);
            string crushing = risk.Asked != null ? RiskyStyle.Question(risk.Asked) : session.Combat.CrushingWarning(floor.Foe, me.Style);
            if (crushing.Length > 0) note = note.Length > 0 ? $"{crushing}\n\n{note}" : crushing;
            ownNote.text = note;
            SetDisplay(ownNote, note.Length > 0);

            Fill(nextFloor, tower.Next);
            nextNote.text = tower.NextAdvice;
            soFar.text = $"Floors beaten: {floor.Number - 1}\nNext first time reward: floor {TowerCatalog.NextRewardAfter(tower.PaidFloor)}\nPotions used: {me.PotionsUsed:N0}";
        }

        private void RefreshResult()
        {
            var result = tower.Result;
            resultTitle.text = result.Floors == 0 ? "No floor beaten" : $"You beat {result.Floors} {(result.Floors == 1 ? "floor" : "floors")}";
            resultTitle.EnableInClassList("raid-result__title--won", result.NewBest);
            resultText.text = (result.Fell ? $"{result.LastFoe} on floor {result.Floors + 1} was too strong. You lose nothing." : "You left the tower.") +
                (result.NewBest ? " That is your best climb so far!" : "");
            var pay = new List<string>();
            if (result.Gold > 0) pay.Add($"{result.Gold:N0} gold");
            pay.AddRange(result.Xp.Select(x => $"{x.Value:N0} {StyleName(x.Key)} XP"));
            resultPay.text = string.Join("\n", pay);
            resultFirst.Clear();
            for (int i = 0; i < result.FirstTime.Count; i++) resultFirst.Add(ItemChip.Of(database.FindItem(result.FirstTimeItems[i]), result.FirstTime[i], "raid__copy tower-result__first"));
            SetDisplay(resultFirst, result.FirstTime.Count > 0);
            string reason = tower.WhyNot();
            againButton.SetEnabled(reason.Length == 0);
            againButton.tooltip = reason;
        }

        private VisualElement RewardChip((long gold, string itemId, int count) reward) => ItemChip.Of(database.FindItem(reward.itemId),
            $"{reward.gold:N0} gold and {reward.count:N0} × {database.FindItem(reward.itemId)?.DisplayName ?? reward.itemId}", "raid__copy");

        private static string FloorText(int floor) => floor > 0 ? floor.ToString("N0") : "none yet";

        private string StyleName(string style) => database.Get(style)?.DisplayName ?? style;

        private static FloorRow MakeFloorRow(VisualElement parent)
        {
            var row = new FloorRow { Root = Box("raid-wave"), Icon = Picture("raid-wave__icon"), Name = Text("raid-supply__name"), Info = Text("raid-supply__own"), Edge = Text("tower-floor__edge") };
            row.Root.Add(row.Icon);
            row.Root.Add(row.Edge);
            var body = Add(row.Root, Box("raid-supply__body"));
            body.Add(row.Name);
            body.Add(row.Info);
            parent.Add(row.Root);
            return row;
        }

        private void Fill(FloorRow row, TowerFloor floor)
        {
            SetDisplay(row.Edge, !onPhone);
            row.Edge.text = $"Floor {floor.Number}";
            row.Icon.image = onPhone ? floor.Foe.Icon : floor.Foe.Picture;
            row.Name.text = (onPhone ? $"Floor {floor.Number}: " : "") + floor.Foe.DisplayName + (floor.IsBoss ? " (boss)" : "");
            row.Info.text = $"Weak to {DamageWords.Kinds(floor.WeakTo)}";
            row.Root.tooltip = $"{floor.Health:N0} health{(floor.Foe.Spot.CanBeMissed ? ". " + DamageWords.ElementAndDodge(floor.Foe.Spot) : "")}";
        }

        private VisualElement MakeStyles(List<Button> buttons, string name)
        {
            var row = Box("raid-styles");
            foreach (string style in RaidFighter.Styles)
                buttons.Add(Add(row, MakeButton(StyleName(style), () => ChooseStyle(style), name + style, "raid-styles__button")));
            return row;
        }

        private readonly RiskyStyle risk = new();

        /// <summary>Climbs on in this style. On a floor it asks first when one blow could take all health in it.</summary>
        public void ChooseStyle(string style)
        {
            if (!risk.Asks(style, tower.IsRiskyChange(style))) tower.UseStyle(style);
            Refresh();
        }

        private void RefreshStyles(List<Button> buttons, TowerFloor floor, Func<string, bool> isCrushed)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                string style = RaidFighter.Styles[i];
                bool able = tower.CanUse(style), risky = able && isCrushed(style);
                buttons[i].EnableInClassList("raid-styles__button--on", tower.Style == style);
                buttons[i].EnableInClassList("raid-styles__button--weak", floor != null && able && !risky && session.Combat.IsRight(floor.Foe, style));
                buttons[i].EnableInClassList("raid-styles__button--risky", risky);
                buttons[i].SetEnabled(able);
                buttons[i].text = StyleName(style) + (!able ? "\nno weapon" : risk.Asked == style ? "\nclick again" : risky ? "\nweak armor" : "");
            }
        }
    }
}
