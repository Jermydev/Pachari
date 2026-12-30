using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The Party screen. Before a fight: the weekend raids (here) or the dungeons (RaidView.Dungeons.cs), with the party
    /// along the bottom (RaidView.Party.cs). In a fight: the boss, the player and the group (RaidView.Fight.cs).
    /// Afterwards: what it paid. Built once in code; <see cref="Refresh"/> only changes texts and bars, so buttons stay
    /// put under the mouse. A player with no friend at the fire sees all of it, but there is nothing to press except
    /// "Bring a friend".
    /// </summary>
    public sealed partial class RaidView
    {
        private const string PicturePath = "Pachari/Raids/";

        private sealed class BossCard { public RaidBoss Boss; public VisualElement Root; public Label Mark; }
        private sealed class SupplyRow { public VisualElement Root, Fill; public Image Icon; public Label Name, Count, Own; public Button Give; public string ItemId; public int Amount; }
        private sealed class PlayerRow { public VisualElement Root, Fill; public Label Name, State; }

        public VisualElement Element { get; } = Box("detail raid party");

        private readonly SkillDatabase database;
        private VisualElement lobbyRewards, dungeonRewards; // where a call from friends lies, over nothing to be pressed
        private readonly VisualElement lobbyPage = Box("raid__page"), fightPage = Box("raid__page"), resultPage = Box("raid__page raid__page--center");
        private readonly Label countdown = Text("raid__countdown");
        private readonly List<BossCard> cards = new();

        private readonly Label bossName = Text("raid__heading"), bossText = Text("raid__copy"), bossRules = Text("raid__copy"), bossPay = Text("raid__copy");
        private readonly VisualElement shardLine = Box("raid-shards");
        private readonly Image shardIcon = Picture("raid-shards__icon");
        private readonly Label shardCount = Text("raid-shards__count");
        private readonly RaidGearList gear;

        private readonly Label supplyNote = Text("raid__copy");
        private readonly VisualElement giftList = Box("raid-gifts");
        private string giftsShown;
        private readonly List<SupplyRow> supplies = new();

        private readonly Label rewardHeading = Text("raid__caption"), why = Text("raid__why"), giantHealth = Text("raid-bar__value"), giantParts = Text("raid__copy");
        private readonly VisualElement giantBar = Box("raid-bar"), giantFill = Box("raid-bar__fill");
        private readonly StylePicker lobbyStyles;
        private readonly Button readyButton, startButton, joinButton;

        private Raids raids;
        private GameSession session;
        private string viewed, hostChoice;

        public RaidView(SkillDatabase database)
        {
            this.database = database;
            Element.name = "raid-view";
            Element.style.display = DisplayStyle.None;

            Element.Add(ground);
            Element.Add(header);
            Styled(Add(header, pageTitle), "detail__name party-header__title");
            BuildTabs(header);

            foreach (var page in new[] { lobbyPage, dungeonPage, partyBar, fightPage, resultPage }) Element.Add(page);
            lobbyStyles = new StylePicker(this);
            typePicker = new DamageTypePicker(Refresh);

            var row = Add(lobbyPage, Box("raid-cards"));
            // Seven bosses beside each other: with little room the pictures shrink, so no name is cut in the middle of a word.
            row.RegisterCallback<GeometryChangedEvent>(e => row.EnableInClassList("raid-cards--narrow", e.newRect.width < 1500f));
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant)) row.Add(MakeCard(boss));
            cards[cards.Count - 1].Root.AddToClassList("raid-card--last");
            var columns = Add(lobbyPage, Box("raid__columns"));
            SoftShade.Behind(columns);

            // The boss: what it does.
            bossScroll = Add(bossColumn = Add(columns, Box("raid__column raid__column--boss")), Scroll());

            // Supplies, and who gave them.
            var middle = supplyScroll = Add(Add(columns, Box("raid__column raid__column--supplies")), Scroll());
            supplyHeading = Caption(middle, "Supplies");
            middle.Add(supplyNote);
            middle.Add(supplyShelf);
            for (int i = 0; i < 4; i++) supplyShelf.Add(MakeSupplyRow());
            giftHeading = Caption(middle, "Who gave what", "raid__caption raid__caption--next");
            middle.Add(giftList);

            // What it gives; for the giant also how far it is.
            var right = rewardScroll = Add(lobbyRewards = Add(columns, Box("raid__column raid__column--last")), Scroll());
            giantBar.Add(giantFill);
            giantBar.Add(giantHealth);
            shardLine.Add(shardIcon);
            shardLine.Add(shardCount);
            Hover(shardIcon, () => Viewed.ShardId);
            foreach (var part in new VisualElement[] { rewardHeading, giantBar, giantParts, winShelf, bossPay, shardLine }) right.Add(part);
            right.Add(gear = new RaidGearList(Refresh));

            readyButton = MakeButton("", () => { if (OnlyLooks) BringFriend?.Invoke(); else raids.SetReady(!raids.IsReady); }, "raid-ready");
            startButton = MakeButton("Start the raid", () => raids.StartRaid(), "raid-start", "button--primary");
            joinButton = MakeButton("Fight the giant", () => raids.JoinGiant(), "raid-join", "button--primary");

            BuildDungeons();
            BuildPartyBar();
            BuildFight();
            BuildResult();
            ArrangeForPhone(false);
        }

        // Long texts scroll when the player has chosen larger letters.
        private static ScrollView Scroll() => Styled(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }, "raid__scroll");

        /// <summary>Gives ", Master Miner" for a player's id (0 is this player), or nothing.</summary>
        /// <summary>A seat with a player in it was clicked.</summary>
        public Action<ulong> MemberClicked { get; set; }
        public Func<ulong, string> TitleAfterName { get; set; } = _ => "";
        private string Titled(string name, string playerId) => ulong.TryParse(playerId, out ulong id) ? name + TitleAfterName(id) : name;

        /// <summary>Puts the saved gear sets under the choice of class. In the fight there is no choice any more.</summary>
        public void AddGearSets(Func<VisualElement> strip) => lobbyStyles.Root.parent.Insert(lobbyStyles.Root.parent.IndexOf(lobbyStyles.Root) + 1, strip());

        public bool Visible
        {
            get => Element.style.display != DisplayStyle.None;
            set { SetDisplay(Element, value); if (value) Refresh(); else wavesAhead.LetGo(); }
        }

        public void Bind(GameSession newSession)
        {
            session = newSession;
            raids = newSession?.Raids;
            viewed = hostChoice = null;
            trophyShelf.Clear(); // it is only filled again when their number changes, and another profile may have as many
            BindDungeons();
            Refresh();
        }

        /// <summary>Shows this boss on the raids page, without choosing it for the party.</summary>
        public void LookAt(string bossId)
        {
            if (raids?.FindBoss(bossId)?.IsDungeon == true) viewedDungeon = bossId; else viewed = bossId;
            Refresh();
        }

        /// <summary>No friend is at the fire: the page is only for looking.</summary>
        private bool OnlyLooks => !raids.InCamp;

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
            SetDisplay(resultPage, result);
            SetDisplay(fightPage, fighting);
            SetDisplay(lobbyPage, !result && !fighting && !showDungeons);
            RefreshFrame(!result && !fighting);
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
                    : MarkOf(card.Root, card.Boss, card.Boss.Id == raids.Board.boss);
                card.Root.EnableInClassList("raid-card--won", raids.HasTrophy(card.Boss.Id));
            }

            bossName.text = boss.Name;
            bossText.text = LaterTexts.Or(boss.Id, boss.Description, session?.Quests);
            var weak = Enumerable.Range(0, boss.IsGiant ? 3 : boss.Phases).Select(p => DamageWords.Kinds(boss.WeakIn(p))).ToList();
            string order = $"First it is weak to {weak[0]}" + string.Concat(weak.Skip(1).Select(word => ", then to " + word));
            string use = "Class, weapon, points and element stay the same until it is over, so choose before you start."
                + (RaidFighter.Styles.Any(style => raids.CanUse(style) && session.Combat.CanBeCrushed(boss, style)) ? " Take a class with good armor." : "");
            string dodges = boss.SpotIn(0).CanBeMissed ? $" It dodges {boss.SpotIn(0).Dodge}% of your hits." : "";
            string giantRules = $"At least {RaidCatalog.MinimumPlayers} of you have to hit it at the same time. Its wounds stay until Sunday ends, so you can come back as often as you like. If you fall, you stand up again after a minute. Every new player adds about {RaidCatalog.GiantHours:0} hours of work.";
            if (!onPhone)
            {
                bossMeta.text = boss.IsGiant ? "All weekend" : $"Level {boss.MinimumLevel}, {boss.Minutes} minutes";
                bossStand.image = PictureOf(boss);
                ShowWeak(weak, boss.IsGiant ? "Weak to, one after the other, and then again" : "Weak to, while its health goes down");
            }
            bossRules.text = !onPhone ? boss.IsGiant ? $"{giantRules}{dodges} {use}" : $"{dodges} {use} If you fall, you are out, but you lose nothing.".TrimStart() : boss.IsGiant
                ? $"{order}, and then it starts again.{dodges} {use}\n\n{giantRules}"
                : $"{order}. {WhenItChanges(boss.Phases)}{dodges} {use}\n\nYou have {boss.Minutes} minutes. If you fall, you are out, but you lose nothing.";
            if (!onPhone) ShowPay(boss); else bossPay.text = boss.IsGiant
                ? $"When it falls, you get {RaidCatalog.GiantGold(raids.BestLevel):N0} gold (more with a higher level), {RaidCatalog.GiantShards} shards and a trophy, even if you are away then. For that you have to do a fair part."
                : $"{WinText(boss, session.Combat.StanceOf(raids.Style), session.Combat.XpBonusElsewhere(raids.Style, raids.Style, false), session.Combat.XpBonusElsewhere("defence", raids.Style, false))}"
                  + "\n\n"
                  + (raids.HasTrophy(boss.Id) ? "You have its trophy." : $"The first win gives a trophy: +{RaidCatalog.TrophyXpPercent}% gathering and crafting XP (not Farming).");
            RefreshGear(boss);
            RefreshSupplies(boss);
            RefreshPlayers(boss);
        }

        /// <summary>"Locked" on a raid or dungeon that somebody in the camp is too low for, or "Chosen" by the host. Pointing at a locked one says who.</summary>
        private string MarkOf(VisualElement card, RaidBoss boss, bool isChosen)
        {
            string why = raids.WhyTooHigh(boss);
            card.EnableInClassList("raid-card--locked", why.Length > 0);
            if (card.tooltip != why) card.tooltip = why;
            return why.Length > 0 ? "Locked" : isChosen && raids.InCamp ? "Chosen" : "";
        }

        /// <summary>At how much health the weakness of a boss with this many parts changes.</summary>
        internal static string WhenItChanges(int parts) => parts switch
        {
            3 => "This changes at two thirds and at one third of its health.",
            4 => "This changes at three quarters, at half and at a quarter of its health.",
            _ => $"This changes {parts - 1} times, after each equal part of its health."
        };

        /// <summary>What a win pays.</summary>
        /// <param name="stance">How the player stands: the XP is shared by it.</param>
        /// <param name="weaponBonus">What adds to the combat XP, in percent, without a meal: that can be over before the raid is.</param>
        internal static string WinText(RaidBoss boss, Stance stance = Stance.Attack, int weaponBonus = 0, int guardBonus = 0)
        {
            var (weapon, defence) = WinXp(boss, stance, weaponBonus, guardBonus);
            return $"A win pays you {boss.Gold:N0} gold, {Short(Math.Round(weapon))} combat XP, {Short(Math.Round(defence))} Defense XP and {RaidCatalog.MinimumShards} to {RaidCatalog.MaximumShards} shards. In {boss.GearDropPercent:0.##}% of all wins you also get a piece of gear."
                + $"\n\nFor all of that you have to do {100 * RaidCatalog.FairPart:0}% of an even part of the damage. With less you get less gold and XP, and no shards.";
        }

        private static (double weapon, double defence) WinXp(RaidBoss boss, Stance stance, int weaponBonus, int guardBonus)
        {
            var (weapon, defence) = GuardRules.Shared(stance, boss.Xp);
            return (weapon * (1 + weaponBonus / 100.0), defence * (1 + guardBonus / 100.0));
        }

        /// <summary>On a computer the pay stands on a shelf, and only what a picture can not say is written.</summary>
        private void ShowPay(RaidBoss boss)
        {
            string trophy = raids.HasTrophy(boss.Id) ? "" : $" The trophy gives +{RaidCatalog.TrophyXpPercent}% gathering and crafting XP (not Farming).";
            if (boss.IsGiant)
            {
                ShowWin($"{RaidCatalog.GiantGold(raids.BestLevel):N0}", $"{RaidCatalog.GiantShards}", null, null, boss);
                bossPay.text = "You get this when it falls, even if you are away then. For that you have to do a fair part. A higher level gets more gold." + trophy;
                return;
            }
            var (weapon, defence) = WinXp(boss, session.Combat.StanceOf(raids.Style), session.Combat.XpBonusElsewhere(raids.Style, raids.Style, false), session.Combat.XpBonusElsewhere("defence", raids.Style, false));
            ShowWin($"{boss.Gold:N0}", $"{RaidCatalog.MinimumShards} to {RaidCatalog.MaximumShards}", Short(Math.Round(weapon)), Short(Math.Round(defence)), boss);
            bossPay.text = $"Do at least {100 * RaidCatalog.FairPart:0}% of an even part of the damage, or you get less gold and XP, and no shards.{trophy}";
        }

        private void RefreshGear(RaidBoss boss)
        {
            SetDisplay(shardLine, !boss.IsGiant);
            gear.Refresh(raids, database, boss, !OnlyLooks);
            if (boss.IsGiant) return;
            shardIcon.image = database.FindItem(boss.ShardId)?.Icon;
            shardCount.text = !onPhone ? $"One of these comes with {boss.GearDropPercent:0.##}% of all wins. {RaidCatalog.ShardsForGear} shards make one of your choice{(OnlyLooks ? ", in your bank" : "")}. You have {session.Inventory.Count(boss.ShardId):N0}."
                : $"You have {session.Inventory.Count(boss.ShardId):N0} shards. {RaidCatalog.ShardsForGear} make a piece of your choice{(OnlyLooks ? ", in your bank" : "")}.";
        }

        /// <summary>What to bring to the fight itself: the potions are drunk during it, from the player's own bank.</summary>
        private void ShowPotionNote(RaidBoss boss)
        {
            var lasting = session.Combat.CanBeCrushed(boss, raids.Style) ? null : session.Combat.SuppliesFor(boss, raids.Style, Math.Max(raids.PlayersInCamp, RaidCatalog.MinimumPlayers));
            potionNote.Show(BringLine(boss, !onPhone && SupplyText.NeedsNoPotions(lasting)), lasting, session.Combat, raids.Style, inGroup: true);
        }
        private readonly SupplyText potionNote = new("raid__copy raid__potions");

        // Where nobody needs a potion, nothing is said about an empty slot: the line below says that none are needed.
        private string BringLine(RaidBoss boss, bool needsNone)
        {
            bool raid = !boss.IsDungeon;
            string id = session.Equipment.GetItemId("combat", EquipmentSlot.Potion);
            var potion = id == null ? null : database.FindItem(id);
            string carried = potion == null ? needsNone ? "" : "Your potion slot is empty." : $"You carry {session.Inventory.Count(potion.Id):N0} × {potion.DisplayName}.";
            string warning = session.Combat.CrushingWarning(boss, raids.Style);
            if (session.Combat.CanBeCrushed(boss, raids.Style)) return warning;
            if (warning.Length > 0) warning = "\n" + warning;
            if (potion != null && !session.Combat.IsStrongEnoughInGroup(potion, boss, raids.Style, Math.Max(raids.PlayersInCamp, RaidCatalog.MinimumPlayers)))
                return $"{potion.DisplayName}s may be too weak {(raid ? "for " + ItemCatalog.InText(boss.Name) : "here")}: you can fall. You carry {session.Inventory.Count(potion.Id):N0}.{warning}";
            // Everyone has an own share of its health to do. So whoever can not do that in time is told, and "That should do." is only said when no luck can lose the raid.
            if (!session.Combat.CanDoAShare(boss, raids.Style)) return $"{carried} Your hits may be too weak for {ItemCatalog.InText(boss.Name)}: the time can run out first. {(CombatManager.UsesAmmo(raids.Style) && session.Combat.IsLowOnAmmo(raids.Style, session.Combat.AmmoHeld(raids.Style)) ? $"Bring more {session.Combat.AmmoWord(raids.Style)}: without them you do half the damage." : "A better weapon helps most.")}{warning}".TrimStart();
            long held = potion == null ? 0 : session.Inventory.Count(potion.Id);
            string enough = needsNone && potion == null ? "" : !raid ? BringText(boss.Dungeon, held) : held >= RaidCatalog.PotionsHigh ? " That should do." : held >= RaidCatalog.PotionsLow ? " A raid is long: a few more would be safer." : " A raid is long, and that is not much.";
            return (carried + enough + warning).TrimStart();
        }

        /// <summary>What one run alone costs with the worst luck. A group shares the health of the enemies, but everybody is hit as alone, so it is enough here too.</summary>
        private string BringText(DungeonDefinition dungeon, long held) =>
            session.Combat.NeedOf(dungeon, raids.Style) is { CanFinish: true } need && held < need.Potions ? $" Bring {need.Potions:N0} to be safe." : "";

        private void RefreshSupplies(RaidBoss boss)
        {
            bool done = boss.IsGiant && raids.Board.giant.supplied;
            int group = raids.SuppliesFor(boss), camp = Math.Min(raids.PlayersInCamp, RaidCatalog.MaximumPlayers);
            // The numbers follow who is ready, not who sits at the fire: so it says that, and what comes on top.
            bool more = !done && !boss.IsGiant && camp > group;
            if (!onPhone) supplyHeading.text = done ? "Supplies" : $"Supplies for {group} players, {(boss.IsGiant ? "once for the whole weekend" : "used up when the raid starts")}";
            SetDisplay(supplyNote, onPhone || done);
            supplyHeading.tooltip = boss.IsGiant ? "" : $"For everyone who is ready, and for at least {RaidCatalog.MinimumPlayers}";
            supplyNote.text = done ? "The camp has brought everything for this weekend."
                : boss.IsGiant ? $"Needed once for the whole weekend, for {group} players."
                : (more ? $"The numbers are for {group} players. When all {camp} of you are ready, it takes more." : $"The numbers are for {group} players: everyone who is ready, and at least {RaidCatalog.MinimumPlayers}.")
                  + " The supplies are used up when the raid starts.";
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
                row.Own.text = onPhone ? $"You have {own:N0}" + (more ? $" · {supply.PerPlayer * camp:N0} for all {camp} of you" : "")
                    : (own > 0 ? $"you have {own:N0}" : "you have none") + (more ? $"\n{supply.PerPlayer * camp:N0} for all {camp}" : "");
                row.Root.EnableInClassList("raid-supply--none", own == 0 && !done && stocked < needed);
                int room = raids.RoomFor(boss, supply.ItemId);
                // First what this group still needs, then some for a bigger one.
                row.Amount = (int)Math.Min(own, stocked < needed ? Math.Min(room, needed - stocked) : room);
                // Pressing it still says why a locked item stays where it is.
                row.Give.text = row.Amount <= 0 ? "Give" : session.IsLocked(supply.ItemId) ? "Locked" : session.IsInUse(supply.ItemId) ? "Give these too" : stocked >= needed ? $"{row.Amount:N0} extra" : $"Give {row.Amount:N0}";
                row.Give.SetEnabled(row.Amount > 0 && !raids.IsGiving);
                SetDisplay(row.Give, !OnlyLooks);
                row.Give.style.visibility = onPhone || row.Amount > 0 ? StyleKeyword.Null : Visibility.Hidden; // nothing to give, nothing to press
            }
            var given = raids.Board.gifts.Where(g => g.boss == boss.Id).ToList();
            foreach (var part in new VisualElement[] { giftHeading, giftList }) SetDisplay(part, onPhone || given.Count > 0);
            string now = string.Join("\n", given.Select(g => $"{g.name}: {g.count:N0} {g.item}"));
            if (now == giftsShown) return;
            giftsShown = now;
            giftList.Clear();
            if (given.Count == 0) Add(giftList, Text("raid__copy")).text = "Nobody has given anything yet.";
            foreach (var g in given)
                if (database.FindItem(g.item) is { } item) giftList.Add(ItemChip.Of(item, $"{g.name}: {g.count:N0} {item.DisplayName}", "raid__copy"));
                else Add(giftList, Text("raid__copy")).text = $"{g.name}: {g.count:N0} {g.item}";
        }

        private void RefreshPlayers(RaidBoss boss)
        {
            var giant = raids.Board.giant;
            RefreshRoles(!boss.IsGiant);
            rewardHeading.text = onPhone ? boss.IsGiant ? "THE GIANT'S HEALTH" : "REWARDS" : boss.IsGiant ? "The giant's health" : "A win gives";
            SetDisplay(giantBar, boss.IsGiant);
            SetDisplay(giantParts, boss.IsGiant);
            if (boss.IsGiant)
            {
                SetBar(giantFill, giant.maximum > 0 ? giant.health / giant.maximum : 1);
                giantHealth.text = giant.down ? "Fallen" : giant.maximum > 0 ? $"{giant.health:N0} / {giant.maximum:N0}" : "Nobody has fought it yet";
                // Everyone's part, also of players who are not here now.
                giantParts.text = $"Do at least {100 * RaidCatalog.FairPart:0}% of your part to earn the reward."
                    + string.Concat(giant.parts.Select(p => $"\n{Titled(p.name, p.player)}: {100 * p.damage / p.pool:0}% done"));
                RefreshSeats(id =>
                {
                    var part = giant.parts.Find(p => p.player == id);
                    if (part == null) return ("Not fought yet", false);
                    bool fair = part.damage >= part.pool * RaidCatalog.FairPart;
                    return (fair ? "Earns the reward" : $"{100 * part.damage / part.pool:0}% done", fair);
                });
            }
            else RefreshSeats(id => raids.Board.ready.Contains(id) ? ("Ready", true) : ("Not ready", false));
            // The style it is weak to first stands out, as it does in the fight.
            lobbyStyles.Refresh(boss);
            RefreshTypes(boss);
            ShowPotionNote(boss);

            string reason = boss.IsGiant ? raids.WhyNotGiant() : raids.WhyNotReady(boss);
            if (ShowOnlyLooks(readyButton, reason)) return;
            // The boss that is looked at is not the one the host chose.
            if (reason.Length == 0 && !boss.IsGiant && boss.Id != raids.Board.boss) reason = $"{raids.HostName} hosts the camp and has chosen {ItemCatalog.InText(raids.Chosen.Name)}.";
            bool free = reason.Length == 0;
            if (free && !boss.IsGiant)
                reason = raids.IsHost ? raids.WhyNotStart() : raids.IsReady ? $"Waiting for {raids.HostName} to start." : "";
            why.text = reason;
            SetDisplay(why, reason.Length > 0);
            SetDisplay(readyButton, !boss.IsGiant);
            readyButton.text = raids.IsReady ? "I am not ready" : "I am ready";
            readyButton.SetEnabled(free || raids.IsReady);
            readyButton.EnableInClassList("button--primary", !raids.IsReady);
            SetDisplay(startButton, !boss.IsGiant && raids.IsHost);
            startButton.SetEnabled(raids.IsHost && raids.WhyNotStart().Length == 0);
            SetDisplay(joinButton, boss.IsGiant);
            joinButton.SetEnabled(free);
        }

        private VisualElement MakeCard(RaidBoss boss)
        {
            var card = new BossCard { Boss = boss, Root = Box("raid-card"), Mark = Text("raid-card__mark") };
            card.Root.name = "raid-card-" + boss.Id;
            Add(card.Root, Picture("raid-card__picture")).image = PictureOf(boss);
            var body = Add(card.Root, Box("raid-card__body"));
            Add(body, Text("raid-card__name")).text = boss.Name;
            Add(body, Text("raid-card__level")).text = boss.IsGiant ? "Weekend giant" : $"Level {boss.MinimumLevel}";
            body.Add(card.Mark);
            card.Root.RegisterCallback<ClickEvent>(_ =>
            {
                if (!OnlyLooks) raids.Choose(boss.Id); // only counts for the host
                LookAt(boss.Id);
            });
            cards.Add(card);
            return card.Root;
        }

        private VisualElement MakeSupplyRow()
        {
            var row = new SupplyRow
            {
                Root = Box("raid-supply"), Fill = Box("raid-supply__fill"), Icon = Picture("raid-supply__icon"),
                Name = Text("raid-supply__name"), Count = Text("raid-supply__count"), Own = Text("raid-supply__own")
            };
            row.Give = MakeButton("Give", () => Give(Viewed, row.ItemId, row.Amount), null, "raid__small-button word-button");
            row.Root.Add(row.Icon);
            var body = Add(row.Root, Box("raid-supply__body"));
            var line = Add(body, Box("raid-supply__line"));
            line.Add(row.Name);
            line.Add(row.Count);
            Add(body, Box("raid-supply__track")).Add(row.Fill);
            body.Add(row.Own);
            row.Root.Add(row.Give);
            ItemHover.MarkRow(row.Root, () => database.FindItem(row.ItemId), row.Icon, row.Name);
            supplies.Add(row);
            return row.Root;
        }

        /// <summary>Asks the player for the potions or arrows in their slot, and goes on after a yes.</summary>
        public Action<string, long, Action> AskToGiveInUse { get; set; }

        private void Give(RaidBoss boss, string itemId, int amount)
        {
            if (session.IsInUse(itemId) && !session.IsLocked(itemId)) AskToGiveInUse?.Invoke(itemId, amount, () => { raids?.Give(boss, itemId, amount, alsoInUse: true); Refresh(); });
            else raids.Give(boss, itemId, amount);
            Refresh();
        }

        private static VisualElement MakePlayerRow(List<PlayerRow> list)
        {
            var row = new PlayerRow { Root = Box("raid-player"), Name = Text("raid-player__name"), State = Text("raid-player__state") };
            row.Root.Add(row.Name);
            row.Root.Add(row.State);
            list.Add(row);
            return row.Root;
        }

        // The three styles as buttons, for the start of a raid or a dungeon together. In the fight there is no other.
        private sealed class StylePicker
        {
            public readonly VisualElement Root = Box("raid-styles");
            /// <summary>What the green button means; hidden while none is green.</summary>
            public readonly Label Hint = Text("party-own__hint");
            private readonly RaidView view;
            private readonly List<Button> buttons = new();

            public StylePicker(RaidView view)
            {
                this.view = view;
                Hint.text = "Green: right most often here";
                foreach (string style in RaidFighter.Styles)
                {
                    var button = MakeButton(view.StyleName(style), () => view.ChooseStyle(style), "raid-style-" + style, "raid-styles__button");
                    buttons.Add(button);
                    Root.Add(button);
                }
            }

            /// <summary>
            /// Green is the class whose type is right for more of the enemies than that of another one, but only with armour that can stand them. In a raid all
            /// are right equally often, so there none is green.
            /// </summary>
            public void Refresh(RaidBoss boss)
            {
                var combat = view.session.Combat;
                int Right(string style) => !view.raids.CanUse(style) || combat.CanBeCrushed(boss, style) ? -1
                    : Enumerable.Range(0, boss.Phases).Count(p => combat.IsRight(boss.Foe(p, view.raids.BestLevel), style));
                int most = RaidFighter.Styles.Max(Right), least = RaidFighter.Styles.Min(Right);
                bool anyGreen = false;
                for (int i = 0; i < buttons.Count; i++)
                {
                    string style = RaidFighter.Styles[i];
                    bool able = view.raids.CanUse(style), risky = able && combat.CanBeCrushed(boss, style);
                    buttons[i].EnableInClassList("raid-styles__button--on", view.raids.Style == style);
                    bool green = most > 0 && most > least && Right(style) == most;
                    anyGreen |= green;
                    buttons[i].EnableInClassList("raid-styles__button--weak", green);
                    buttons[i].EnableInClassList("raid-styles__button--risky", risky);
                    buttons[i].SetEnabled(able);
                    buttons[i].text = view.StyleName(style) + (!able ? "\nno weapon" : risky ? "\nweak armor" : "");
                }
                SetDisplay(Hint, anyGreen && !view.IsTight);
            }
        }

        /// <summary>Goes in as this class.</summary>
        public void ChooseStyle(string style)
        {
            raids.UseStyle(style);
            Refresh();
        }

        // What the class hits with, chosen here too, and in which parts it is right.
        private readonly DamageTypePicker typePicker;
        private readonly Label typeRight = Text("raid__copy party-own__right");

        private void RefreshTypes(RaidBoss boss)
        {
            typePicker.Refresh(session.Combat, raids.Style);
            typeRight.text = boss.IsDungeon ? session.Combat.BestTypeText(boss.Dungeon, raids.Style) : session.Combat.RightPartsText(boss, raids.Style);
            SetDisplay(typeRight, typeRight.text.Length > 0);
        }

        // Helpers ---------------------------------------------------------------------------------

        private string StyleName(string style) => database.Get(style)?.DisplayName ?? style;
        private static string Short(double number) => number >= 1e6 ? $"{number / 1e6:0.##} million" : $"{number:N0}";

        private void Hover(VisualElement element, Func<string> itemId) => ItemHover.Mark(element, () => database.FindItem(itemId()));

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
    }
}
