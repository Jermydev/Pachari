using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The raid page. Before a fight: the bosses, the supplies and who is ready. In a fight: the boss, the player and the
    /// group (RaidView.Fight.cs). Afterwards: what it paid. Built once in code; <see cref="Refresh"/> only changes texts
    /// and bars, so buttons stay put under the mouse.
    /// </summary>
    public sealed partial class RaidView
    {
        private const string PicturePath = "Pachari/Raids/";

        private sealed class BossCard { public RaidBoss Boss; public VisualElement Root; public Label Mark; }
        private sealed class SupplyRow { public VisualElement Root, Fill; public Image Icon; public Label Name, Count, Own; public Button Give; public string ItemId; public int Amount; }
        private sealed class GearRow { public VisualElement Root; public Image Icon; public Label Name; public Button Make; public string ItemId; }
        private sealed class PlayerRow { public VisualElement Root, Fill; public Label Name, State; }

        public VisualElement Element { get; } = Box("detail raid");
        public event Action<ItemDefinition, VisualElement> ItemHovered;
        public event Action ItemHoverEnded;

        private readonly SkillDatabase database;
        private readonly VisualElement lobbyPage = Box("raid__page"), fightPage = Box("raid__page"), resultPage = Box("raid__page raid__page--center");
        private readonly Label countdown = Text("raid__countdown");
        private readonly List<BossCard> cards = new();

        private readonly Label bossName = Text("raid__heading"), bossText = Text("raid__copy"), bossRules = Text("raid__copy"), bossPay = Text("raid__copy");
        private readonly VisualElement shardLine = Box("raid-shards");
        private readonly Image shardIcon = Picture("raid-shards__icon");
        private readonly Label shardCount = Text("raid-shards__count");
        private readonly List<GearRow> gear = new();

        private readonly Label supplyNote = Text("raid__copy"), giftList = Text("raid__copy raid-gifts");
        private readonly List<SupplyRow> supplies = new();

        private readonly Label playersHeading = Text("raid__caption"), why = Text("raid__why"), potionNote = Text("raid__copy raid__potions"), giantHealth = Text("raid-bar__value");
        private readonly VisualElement giantBar = Box("raid-bar"), giantFill = Box("raid-bar__fill");
        private readonly List<PlayerRow> players = new();
        private readonly StylePicker lobbyStyles;
        private readonly Button readyButton, startButton, joinButton;

        private Raids raids;
        private GameSession session;
        private string viewed, hostChoice;

        public RaidView(SkillDatabase database, Action back)
        {
            this.database = database;
            Element.name = "raid-view";
            Element.style.display = DisplayStyle.None;

            var header = Add(Element, Box("raid__header"));
            var title = Add(header, Box("raid__title"));
            Add(title, pageTitle).AddToClassList("detail__name");
            title.Add(countdown);
            header.Add(pageSwitch);
            Add(header, MakeButton("Back to camp", back, "raid-back"));

            Element.Add(lobbyPage);
            Element.Add(fightPage);
            Element.Add(resultPage);
            Element.Add(dungeonPage);
            lobbyStyles = new StylePicker(this);

            var row = Add(lobbyPage, Box("raid-cards"));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant)) row.Add(MakeCard(boss));
            cards[cards.Count - 1].Root.AddToClassList("raid-card--last");
            var columns = Add(lobbyPage, Box("raid__columns"));

            // The boss: what it does and what it gives.
            var left = Add(columns, Box("raid__column raid__column--boss"));
            foreach (var label in new[] { bossName, bossText, bossRules, bossPay }) left.Add(label);
            shardLine.Add(shardIcon);
            shardLine.Add(shardCount);
            Hover(shardIcon, () => Viewed.ShardId);
            left.Add(shardLine);
            for (int i = 0; i < 4; i++) left.Add(MakeGearRow());

            // Supplies, and who gave them.
            var middle = Add(columns, Box("raid__column raid__column--supplies"));
            Add(middle, Text("raid__caption")).text = "SUPPLIES";
            middle.Add(supplyNote);
            for (int i = 0; i < 4; i++) middle.Add(MakeSupplyRow());
            Add(middle, Text("raid__caption")).text = "WHO GAVE WHAT";
            var gifts = Add(middle, new ScrollView());
            gifts.AddToClassList("raid-gifts__scroll");
            gifts.Add(giftList);

            // The group.
            var right = Add(columns, Box("raid__column raid__column--last"));
            right.Add(playersHeading);
            giantBar.Add(giantFill);
            giantBar.Add(giantHealth);
            right.Add(giantBar);
            for (int i = 0; i < RaidCatalog.MaximumPlayers; i++) right.Add(MakePlayerRow(players));
            Add(right, Text("raid__caption raid__caption--next")).text = "YOUR STYLE";
            right.Add(lobbyStyles.Root);
            right.Add(potionNote);
            right.Add(why);
            var buttons = Add(right, Box("raid__buttons"));
            readyButton = Add(buttons, MakeButton("", () => raids.SetReady(!raids.IsReady), "raid-ready"));
            startButton = Add(buttons, MakeButton("Start the raid", () => raids.StartRaid(), "raid-start", "button--primary"));
            joinButton = Add(buttons, MakeButton("Fight the giant", () => raids.JoinGiant(), "raid-join", "button--primary"));

            BuildFight();
            BuildResult();
            BuildDungeons();
        }

        /// <summary>Gives ", Master Miner" for a player's id (0 is this player), or nothing.</summary>
        public Func<ulong, string> TitleAfterName { get; set; } = _ => "";
        private string Titled(string name, string playerId) => ulong.TryParse(playerId, out ulong id) ? name + TitleAfterName(id) : name;

        /// <summary>Puts the saved gear sets under each choice of style: before a raid, before a dungeon and in the fight.</summary>
        public void AddGearSets(Func<VisualElement> strip)
        {
            foreach (var styles in new[] { lobbyStyles, dungeonStyles, fightStyles })
                styles.Root.parent.Insert(styles.Root.parent.IndexOf(styles.Root) + 1, strip());
        }

        public bool Visible
        {
            get => Element.style.display != DisplayStyle.None;
            set { Show(Element, value); if (value) Refresh(); }
        }

        public void Bind(GameSession newSession)
        {
            session = newSession;
            raids = newSession?.Raids;
            viewed = hostChoice = null;
            BindDungeons();
            Refresh();
        }

        private RaidBoss Viewed => RaidCatalog.Find(viewed) ?? RaidCatalog.Bosses[0];

        public void Refresh()
        {
            if (raids?.Fighter == null) effects?.Watch(null);
            if (raids == null || !Visible) return;
            countdown.text = Countdown(raids);
            var fight = raids.Board.fight;
            bool result = raids.Result != null;
            // Everyone watches a raid; at the giant those who are not in it can still join.
            bool fighting = !result && (raids.IsFighting || (raids.IsFightOn && fight.boss != RaidCatalog.Giant.Id));
            Show(resultPage, result);
            Show(fightPage, fighting);
            Show(lobbyPage, !result && !fighting && !showDungeons);
            RefreshPages(!result && !fighting);
            if (result) RefreshResult();
            else if (fighting) RefreshFight(fight);
            else if (showDungeons) RefreshDungeons();
            else RefreshLobby();
        }

        /// <summary>"Raids open in 2 d 4 h" or "Raids close in 9 h 5 min".</summary>
        public static string Countdown(Raids raids)
        {
            var left = raids.UntilChange;
            string time = left.TotalDays >= 1 ? $"{(int)left.TotalDays} d {left.Hours} h"
                : left.TotalHours >= 1 ? $"{(int)left.TotalHours} h {left.Minutes} min" : $"{Math.Max(1, (int)Math.Ceiling(left.TotalMinutes))} min";
            return raids.OpenForTesting && (raids.IsHost || !raids.InCamp) ? "Raids are open for testing" : raids.IsOpen ? $"Raids close in {time}" : $"Raids open in {time}";
        }

        public static Texture2D TrophyPicture(string bossId) => Resources.Load<Texture2D>(PicturePath + "trophy_" + bossId);

        // Before the fight ------------------------------------------------------------------------

        private void RefreshLobby()
        {
            if (hostChoice != raids.Board.boss)
            {
                // Follow the host, unless the player is looking at the giant.
                hostChoice = raids.Board.boss;
                if (viewed != RaidCatalog.Giant.Id) viewed = hostChoice;
            }
            var boss = Viewed;
            foreach (var card in cards)
            {
                card.Root.EnableInClassList("raid-card--viewed", card.Boss == boss);
                card.Mark.text = card.Boss.IsGiant ? raids.Board.giant.down ? "Fallen" : "All weekend"
                    : card.Boss.Id == raids.Board.boss && raids.InCamp ? "Chosen" : "";
                card.Root.EnableInClassList("raid-card--won", raids.HasTrophy(card.Boss.Id));
            }

            bossName.text = boss.Name;
            bossText.text = boss.Description;
            string order = string.Join(", then ", Enumerable.Range(0, Math.Min(3, boss.Phases)).Select(p => StyleName(RaidCatalog.StyleOf(boss.WeaknessIn(p)))));
            bossRules.text = boss.IsGiant
                ? $"Weak to {order}, then round again. It stays hurt until Sunday ends, and every new player adds about {RaidCatalog.GiantHours:0} hours of work. Fight it whenever 2 or more of you are here. If you fall, you stand up again after a minute. Change your fighting style to the one it is weak to: it matters."
                : $"Level {boss.Level}. Weak to {order}: it changes when its health drops to two thirds and one third. You have {RaidCatalog.TimeLimitSeconds / 60:0} minutes. If you fall, you are out, but you lose nothing. Change your fighting style to the one it is weak to: it matters.";
            bossPay.text = boss.IsGiant
                ? $"When it falls, everyone who did a fair part gets {boss.Gold:N0} gold for each of their levels, {RaidCatalog.GiantShards} shards and a trophy, also if they are away."
                : $"A win pays about {boss.Gold:N0} gold, {Short(boss.Xp)} combat XP and {RaidCatalog.MinimumShards} to {RaidCatalog.MaximumShards} shards, with a {RaidCatalog.GearDropPercent}% chance of a piece of gear. "
                  + (raids.HasTrophy(boss.Id) ? "You have its trophy." : $"The first win gives a trophy: +{RaidCatalog.TrophyXpPercent}% gathering and crafting XP.");
            RefreshGear(boss);
            RefreshSupplies(boss);
            RefreshPlayers(boss);
        }

        private void RefreshGear(RaidBoss boss)
        {
            Show(shardLine, !boss.IsGiant);
            for (int i = 0; i < gear.Count; i++)
            {
                var row = gear[i];
                var item = i < boss.GearIds.Count ? database.FindItem(boss.GearIds[i]) : null;
                Show(row.Root, item != null);
                if (item == null) continue;
                row.ItemId = item.Id;
                row.Icon.image = item.Icon;
                row.Name.text = item.DisplayName;
                row.Make.SetEnabled(raids.CanMake(item.Id));
            }
            if (boss.IsGiant) return;
            shardIcon.image = database.FindItem(boss.ShardId)?.Icon;
            shardCount.text = $"You have {session.Inventory.Count(boss.ShardId):N0} shards. {RaidCatalog.ShardsForGear} make a piece of your choice.";
        }

        /// <summary>What to bring to the fight itself: the potions are drunk during it, from the player's own bank.</summary>
        private string PotionLine()
        {
            string id = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            var potion = id == null ? null : database.FindItem(id);
            string carried = potion == null ? "You have no potion chosen, so you carry none." : $"You carry {session.Inventory.Count(potion.Id):N0} {potion.DisplayName}.";
            return $"Each player brings their own {RaidCatalog.PotionsLow} to {RaidCatalog.PotionsHigh} potions for the fight. {carried}";
        }

        private void RefreshSupplies(RaidBoss boss)
        {
            bool done = boss.IsGiant && raids.Board.giant.supplied;
            int group = raids.Needed(boss, boss.Supplies[0]) / boss.Supplies[0].PerPlayer;
            supplyNote.text = done ? "The camp has brought everything for this weekend."
                : boss.IsGiant ? $"Needed once for the whole weekend, for {group} players."
                : $"This much for {group} players, more for each one who gets ready. Used up when the raid starts.";
            for (int i = 0; i < supplies.Count; i++)
            {
                var row = supplies[i];
                var supply = boss.Supplies[i];
                var item = database.FindItem(supply.ItemId);
                row.ItemId = supply.ItemId;
                row.Icon.image = item?.Icon;
                row.Name.text = item?.DisplayName ?? supply.ItemId;
                int needed = raids.Needed(boss, supply), stocked = raids.Stocked(boss, supply.ItemId);
                long own = session.Inventory.Count(supply.ItemId);
                row.Count.text = done ? "Done" : $"{stocked:N0} / {needed:N0}";
                row.Count.EnableInClassList("raid-supply__count--done", done || stocked >= needed);
                SetBar(row.Fill, done ? 1 : (double)stocked / needed);
                row.Own.text = $"You have {own:N0}";
                int room = raids.RoomFor(boss, supply.ItemId);
                // First what this group still needs, then some for a bigger one.
                row.Amount = (int)Math.Min(own, stocked < needed ? Math.Min(room, needed - stocked) : room);
                // Pressing it still says why a locked item stays where it is.
                row.Give.text = row.Amount <= 0 ? "Give" : session.IsLocked(supply.ItemId) ? "Locked" : stocked >= needed ? $"{row.Amount:N0} extra" : $"Give {row.Amount:N0}";
                row.Give.SetEnabled(row.Amount > 0 && !raids.IsGiving);
            }
            var given = raids.Board.gifts.Where(g => g.boss == boss.Id).ToList();
            giftList.text = given.Count == 0 ? "Nobody has given anything yet."
                : string.Join("\n", given.Select(g => $"{g.name}: {g.count:N0} {database.FindItem(g.item)?.DisplayName ?? g.item}"));
        }

        private void RefreshPlayers(RaidBoss boss)
        {
            var giant = raids.Board.giant;
            playersHeading.text = boss.IsGiant ? "THE GIANT'S HEALTH" : "WHO IS READY";
            Show(giantBar, boss.IsGiant);
            List<(string name, string text, bool good)> lines;
            if (boss.IsGiant)
            {
                SetBar(giantFill, giant.maximum > 0 ? giant.health / giant.maximum : 1);
                giantHealth.text = giant.down ? "Fallen" : giant.maximum > 0 ? $"{giant.health:N0} / {giant.maximum:N0}" : "Nobody has fought it yet";
                lines = giant.parts.Select(p =>
                {
                    bool fair = p.damage >= p.pool * RaidCatalog.FairPart;
                    return (Titled(p.name, p.player), $"{100 * p.damage / p.pool:0}% done, " + (fair ? "earns the reward" : $"{100 * RaidCatalog.FairPart:0}% needed"), fair);
                }).ToList();
            }
            else
                lines = raids.Members.Select(m =>
                {
                    bool ready = raids.Board.ready.Contains(m.Key.ToString());
                    return (Titled(m.Value, m.Key.ToString()), ready ? "Ready" : "Not ready", ready);
                }).ToList();
            if (!boss.IsGiant && lines.Count == 0) lines.Add((Titled(session.ProfileName, "0"), "Alone in the camp", false));
            for (int i = 0; i < players.Count; i++)
            {
                Show(players[i].Root, i < lines.Count);
                if (i >= lines.Count) continue;
                players[i].Name.text = lines[i].name;
                players[i].State.text = lines[i].text;
                players[i].State.EnableInClassList("raid-player__state--good", lines[i].good);
            }
            // The style it is weak to first stands out, as it does in the fight.
            lobbyStyles.Refresh(boss.WeakStyle(boss.IsGiant && giant.maximum > 0 ? boss.PhaseAt(giant.health / giant.maximum) : 0));
            potionNote.text = PotionLine();

            string reason = boss.IsGiant ? raids.WhyNotGiant() : raids.WhyNotReady(boss);
            // The boss that is looked at is not the one the host chose.
            if (reason.Length == 0 && !boss.IsGiant && boss.Id != raids.Board.boss) reason = "The host has chosen another boss.";
            bool free = reason.Length == 0;
            if (free && !boss.IsGiant)
                reason = raids.IsHost ? raids.WhyNotStart() : raids.IsReady ? "Waiting for the host to start." : "";
            why.text = reason;
            Show(why, reason.Length > 0);
            Show(readyButton, !boss.IsGiant);
            readyButton.text = raids.IsReady ? "Not ready after all" : "I am ready";
            readyButton.SetEnabled(free);
            readyButton.EnableInClassList("button--primary", !raids.IsReady);
            Show(startButton, !boss.IsGiant && (raids.IsHost || !raids.InCamp));
            startButton.SetEnabled(raids.IsHost && raids.WhyNotStart().Length == 0);
            Show(joinButton, boss.IsGiant);
            joinButton.SetEnabled(free);
        }

        private VisualElement MakeCard(RaidBoss boss)
        {
            var card = new BossCard { Boss = boss, Root = Box("raid-card"), Mark = Text("raid-card__mark") };
            card.Root.name = "raid-card-" + boss.Id;
            Add(card.Root, Picture("raid-card__picture")).image = Resources.Load<Texture2D>(PicturePath + boss.Id);
            var body = Add(card.Root, Box("raid-card__body"));
            Add(body, Text("raid-card__name")).text = boss.Name;
            Add(body, Text("raid-card__level")).text = boss.IsGiant ? "Weekend giant" : $"Level {boss.Level}";
            body.Add(card.Mark);
            card.Root.RegisterCallback<ClickEvent>(_ =>
            {
                viewed = boss.Id;
                raids?.Choose(boss.Id); // only counts for the host
                Refresh();
            });
            cards.Add(card);
            return card.Root;
        }

        private VisualElement MakeGearRow()
        {
            var row = new GearRow { Root = Box("raid-gear"), Icon = Picture("raid-gear__icon"), Name = Text("raid-gear__name") };
            row.Make = MakeButton("Make", () => { if (raids.Make(row.ItemId)) Refresh(); }, null, "raid__small-button");
            foreach (var part in new VisualElement[] { row.Icon, row.Name, row.Make }) row.Root.Add(part);
            Hover(row.Icon, () => row.ItemId);
            gear.Add(row);
            return row.Root;
        }

        private VisualElement MakeSupplyRow()
        {
            var row = new SupplyRow
            {
                Root = Box("raid-supply"), Fill = Box("raid-supply__fill"), Icon = Picture("raid-supply__icon"),
                Name = Text("raid-supply__name"), Count = Text("raid-supply__count"), Own = Text("raid-supply__own")
            };
            row.Give = MakeButton("Give", () => { raids.Give(Viewed, row.ItemId, row.Amount); Refresh(); }, null, "raid__small-button");
            row.Root.Add(row.Icon);
            var body = Add(row.Root, Box("raid-supply__body"));
            var line = Add(body, Box("raid-supply__line"));
            line.Add(row.Name);
            line.Add(row.Count);
            Add(body, Box("raid-supply__track")).Add(row.Fill);
            body.Add(row.Own);
            row.Root.Add(row.Give);
            Hover(row.Icon, () => row.ItemId);
            supplies.Add(row);
            return row.Root;
        }

        private static VisualElement MakePlayerRow(List<PlayerRow> list)
        {
            var row = new PlayerRow { Root = Box("raid-player"), Name = Text("raid-player__name"), State = Text("raid-player__state") };
            row.Root.Add(row.Name);
            row.Root.Add(row.State);
            list.Add(row);
            return row.Root;
        }

        // The three styles as buttons: for the start of a raid, and to change in the fight.
        private sealed class StylePicker
        {
            public readonly VisualElement Root = Box("raid-styles");
            private readonly RaidView view;
            private readonly List<Button> buttons = new();

            public StylePicker(RaidView view)
            {
                this.view = view;
                foreach (string style in RaidFighter.Styles)
                {
                    var button = MakeButton(view.StyleName(style), () => { view.raids.UseStyle(style); view.Refresh(); }, "raid-style-" + style, "raid-styles__button");
                    buttons.Add(button);
                    Root.Add(button);
                }
            }

            /// <summary><paramref name="weakness"/>: the style the boss is weak to now, or null.</summary>
            public void Refresh(string weakness)
            {
                for (int i = 0; i < buttons.Count; i++)
                {
                    string style = RaidFighter.Styles[i];
                    bool able = view.raids.CanUse(style);
                    buttons[i].EnableInClassList("raid-styles__button--on", view.raids.Style == style);
                    buttons[i].EnableInClassList("raid-styles__button--weak", style == weakness);
                    buttons[i].SetEnabled(able && !(view.raids.Fighter?.IsDown ?? false));
                    buttons[i].text = view.StyleName(style) + (able ? "" : "\nno weapon");
                }
            }
        }

        // Helpers ---------------------------------------------------------------------------------

        private string StyleName(string style) => database.Get(style)?.DisplayName ?? style;
        private static string Short(double number) => number >= 1e6 ? $"{number / 1e6:0.##} million" : $"{number:N0}";

        private void Hover(VisualElement element, Func<string> itemId)
        {
            element.RegisterCallback<PointerEnterEvent>(_ => { if (database.FindItem(itemId()) is { } item) ItemHovered?.Invoke(item, element); }, TrickleDown.TrickleDown);
            element.RegisterCallback<PointerLeaveEvent>(_ => ItemHoverEnded?.Invoke());
        }

        internal static T Add<T>(VisualElement parent, T child) where T : VisualElement { parent.Add(child); return child; }

        internal static T Styled<T>(T element, string classes) where T : VisualElement
        {
            foreach (string name in classes.Split(' ')) element.AddToClassList(name);
            return element;
        }

        internal static VisualElement Box(string classes) => Styled(new VisualElement(), classes);
        // Names come from other players: no rich text.
        internal static Label Text(string classes) => Styled(new Label { enableRichText = false }, classes);
        internal static Image Picture(string classes) => Styled(new Image { scaleMode = ScaleMode.ScaleToFit }, classes);

        internal static Button MakeButton(string text, Action clicked, string name, string classes = null)
        {
            var button = Styled(new Button(clicked) { text = text, name = name }, "button raid__button");
            return classes == null ? button : Styled(button, classes);
        }

        internal static void SetBar(VisualElement fill, double share) => fill.style.width = Length.Percent(100f * Mathf.Clamp01((float)share));

        internal static void Show(VisualElement element, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != display) element.style.display = display;
        }
    }
}
