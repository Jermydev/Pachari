using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The frame around the two waiting pages of the Party screen: the tabs at the top, and at the bottom the party of up to
    /// four with the player's own choices (style, gear set, ready, start). Raids and dungeons share this bottom part, so
    /// everything a player has to press is always in the same place.
    /// </summary>
    public sealed partial class RaidView
    {
        private sealed class Seat { public VisualElement Root; public Image Icon; public Label Name, Class, Role, State; public Button Invite; public ulong Id; public bool Taken; }

        private readonly VisualElement tabs = Box("party-tabs"), partyBar = Box("party-bar"), trophyShelf = Box("party-trophies");
        private readonly Label trophyBonus = Text("party-trophies__bonus");
        /// <summary>Style, gear set and potions: what a player chooses who goes along.</summary>
        private readonly VisualElement ownChoices = Box("party-own__choices");
        private readonly List<Seat> seats = new();
        private Button raidsTab, dungeonsTab;
        private bool showDungeons;

        /// <summary>The style and level a party member shows in the camp, by their id.</summary>
        public Func<ulong, (string style, int level)> ClassOf { get; set; } = _ => ("melee", 0);
        /// <summary>Where the column of rewards of the page that is shown is on the screen; empty while there is none.</summary>
        public Rect RewardsArea => tabs.resolvedStyle.display == DisplayStyle.None ? default
            : (showDungeons ? dungeonRewards : lobbyRewards)?.worldBound ?? default;

        /// <summary>Opens the window to invite friends.</summary>
        public Action InviteFriends { get; set; }
        /// <summary>For a player with nobody at the fire: opens the page where the camp is hosted.</summary>
        public Action BringFriend { get; set; }
        public bool ShowsDungeons => showDungeons;

        /// <summary>Opens the page at the dungeons, or at the weekend raids.</summary>
        public void ShowPage(bool dungeons)
        {
            showDungeons = dungeons;
            Refresh();
        }

        private void BuildTabs(VisualElement header)
        {
            raidsTab = MakeTab("Raids", "party-tab-raids", Resources.Load<Texture2D>(PicturePath + RaidCatalog.Bosses[RaidCatalog.Bosses.Count - 1].Id), false);
            dungeonsTab = MakeTab("Dungeons", "party-tab-dungeons", database.Dungeons.LastOrDefault(d => d != null && d.Chest != null)?.Chest.Icon, true);
            header.Add(tabs);
            var side = Add(header, Box("party-header__side"));
            side.Add(countdown);
            side.Add(trophyShelf);
            trophyShelf.tooltip = "Your raid trophies. Each one gives more gathering and crafting XP (not Farming).";

            Button MakeTab(string text, string name, Texture2D picture, bool dungeons)
            {
                var tab = Add(tabs, MakeButton("", () => ShowPage(dungeons), name, "party-tab"));
                var icon = Add(tab, Picture("party-tab__icon"));
                icon.image = picture;
                var label = Add(tab, Text("party-tab__text"));
                label.text = text;
                icon.pickingMode = label.pickingMode = PickingMode.Ignore;
                return tab;
            }
        }

        private void BuildPartyBar()
        {
            SoftShade.Behind(partyBar);
            var seatRow = Add(partyBar, Box("party-seats"));
            for (int i = 0; i < RaidCatalog.MaximumPlayers; i++)
            {
                var seat = new Seat { Root = Box("party-seat"), Icon = Picture("party-seat__icon"), Name = Text("party-seat__name"), Class = Text("party-seat__class"), Role = Text("party-seat__role"), State = Text("party-seat__state") };
                seat.Root.Add(seat.Icon);
                var words = Add(seat.Root, Box("party-seat__words"));
                foreach (var part in new[] { seat.Name, seat.Class, seat.Role, seat.State }) words.Add(part);
                seat.Invite = Add(seat.Root, MakeButton("Invite friends", () => InviteFriends?.Invoke(), "party-invite-" + i, "raid__small-button word-button"));
                var mine = seat;
                MainScreenController.MakeFriendLink(seat.Root, () => { if (mine.Taken) MemberClicked?.Invoke(mine.Id); });
                seats.Add(seat);
                seatRow.Add(seat.Root);
            }
            var own = Add(partyBar, Box("party-own"));
            own.Add(ownChoices);
            var style = Add(ownChoices, Box("party-own__style"));
            var line = Add(style, Box("raid-supply__line"));
            Caption(line, "Your class");
            line.Add(lobbyStyles.Hint);
            style.Add(lobbyStyles.Root);
            style.Add(typePicker);
            style.Add(typeRight);
            style.Add(potionNote);
            BuildRoles(ownChoices);
            Add(own, Box("raid__space"));
            var go = Add(own, Box("party-own__go"));
            go.Add(why);
            var buttons = Add(go, Box("raid__buttons"));
            foreach (var button in new[] { readyButton, startButton, joinButton, dungeonReady, dungeonStart }) buttons.Add(button);
            partyBar.RegisterCallback<GeometryChangedEvent>(_ => PlacePotionNote());
        }

        /// <summary>On a low page of a computer the note about potions stands above the start button: under the style there is no room for it.</summary>
        private void PlacePotionNote()
        {
            if (raids == null) return;
            var place = !OnlyLooks && IsLow ? why.parent : lobbyStyles.Root.parent;
            if (potionNote.parent == place) return;
            if (place == why.parent) place.Insert(0, potionNote);
            else place.Add(potionNote);
        }

        private bool IsLow => IsInside(Element, "screen--low") && IsInside(Element, "computer");
        /// <summary>A low page with larger text: what is said elsewhere as well is left out.</summary>
        private bool IsTight => IsLow && IsInside(Element, "larger-text");

        private static bool IsInside(VisualElement part, string style)
        {
            for (var e = part; e != null; e = e.parent) if (e.ClassListContains(style)) return true;
            return false;
        }


        /// <summary>With nobody at the fire the only button leads to the camp, and beside it stands why. True when that is so.</summary>
        private bool ShowOnlyLooks(Button ready, string reason)
        {
            SetDisplay(ownChoices, !OnlyLooks);
            PlacePotionNote();
            if (!OnlyLooks) return false;
            why.text = reason;
            SetDisplay(why, true);
            foreach (var button in new[] { startButton, joinButton, dungeonStart }) SetDisplay(button, false);
            SetDisplay(ready, true);
            ready.text = "Bring a friend";
            ready.SetEnabled(true);
            ready.AddToClassList("button--primary");
            return true;
        }

        private void RefreshFrame(bool waiting)
        {
            SetDisplay(tabs, waiting);
            SetDisplay(partyBar, waiting);
            SetDisplay(dungeonPage, waiting && showDungeons);
            bool dungeon = waiting ? showDungeons : (raids.Result?.Boss ?? raids.FindBoss(raids.Board.fight.boss))?.IsDungeon == true;
            SetDisplay(countdown, !dungeon);
            // In a fight the page is the fight: only the giant's says when the weekend ends.
            bool giant = !waiting && raids.Result == null && raids.Board.fight.boss == RaidCatalog.Giant.Id;
            SetDisplay(header, waiting || onPhone || giant);
            SetDisplay(ground, !waiting && !onPhone);
            if (waiting && markedBoss != null)
            {
                markedBoss = null;
                ground.style.backgroundImage = StyleKeyword.Null; // it is not kept in memory
            }
            pageTitle.EnableInClassList("party-header__title--page", waiting);
            SetDisplay(pageTitle, onPhone);
            pageTitle.text = waiting ? "Party" : dungeon ? "Group dungeon" : "Weekend raid";
            raidsTab.EnableInClassList("party-tab--on", !showDungeons);
            dungeonsTab.EnableInClassList("party-tab--on", showDungeons);
            if (waiting && showDungeons)
                foreach (var button in new[] { readyButton, startButton, joinButton }) SetDisplay(button, false);
            else if (waiting)
                foreach (var button in new[] { dungeonReady, dungeonStart }) SetDisplay(button, false);
            RefreshTrophies(waiting && !showDungeons);
        }

        private void RefreshTrophies(bool shown)
        {
            int count = raids.TrophyCount;
            SetDisplay(trophyShelf, shown && count > 0);
            if (trophyShelf.childCount == count + 1) return;
            trophyShelf.Clear();
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant).Where(b => raids.HasTrophy(b.Id)))
                Add(trophyShelf, Picture("party-trophies__icon")).image = TrophyPicture(boss.Id);
            trophyBonus.text = $"+{count * RaidCatalog.TrophyXpPercent}% XP";
            trophyShelf.Add(trophyBonus);
        }

        /// <summary>The four seats. <paramref name="stateOf"/> says for a player's id what stands under their name, and whether that is good.</summary>
        private void RefreshSeats(Func<string, (string text, bool good)> stateOf)
        {
            var members = raids.Members.ToList();
            bool alone = members.Count == 0;
            for (int i = 0; i < seats.Count; i++)
            {
                var seat = seats[i];
                bool taken = i < members.Count || (alone && i == 0);
                seat.Root.EnableInClassList("party-seat--free", !taken);
                seat.Taken = taken;
                seat.Id = i < members.Count ? members[i].Key : 0;
                seat.Root.focusable = taken;
                seat.Root.EnableInClassList("friend-link", taken);
                seat.Root.tooltip = taken ? "Click to look at this player" : "";
                foreach (var part in new VisualElement[] { seat.Class, seat.Role, seat.State }) SetDisplay(part, taken);
                SetDisplay(seat.Icon, taken || !onPhone);
                SetDisplay(seat.Invite, !taken && !alone && InviteFriends != null && i == Math.Max(1, members.Count)); // one button is enough
                if (!taken)
                {
                    seat.Name.text = "Free seat";
                    seat.Icon.image = ShadowFor(i);
                    seat.Root.RemoveFromClassList("party-seat--ready");
                    seat.Root.RemoveFromClassList("party-seat--own");
                    continue;
                }
                string id = alone ? raids.LocalKey : members[i].Key.ToString();
                if (OnlyLooks) SetDisplay(seat.State, false); // ready for what?
                bool own = id == raids.LocalKey;
                var (style, level) = own ? (raids.Style, session.Skills.GetLevel(raids.Style)) : ClassOf(members[i].Key);
                // The same figure that sits at the camp fire for this class and level.
                seat.Icon.image = FigureOf(style, level) ?? database.Get(style)?.Icon;
                seat.Name.text = alone ? session.ProfileName : Titled(members[i].Value, id);
                seat.Class.text = ItemDefinition.ClassName(style) + (level > 0 ? onPhone ? $" · Level {level}" : $" {level}" : "");
                SetDisplay(seat.Class, !IsTight);
                if (IsTight) seat.Root.tooltip = seat.Class.text + "\n" + seat.Root.tooltip;
                string role = roleBox.style.display == DisplayStyle.None ? "" : RoleName(raids.PickedRole(id));
                seat.Role.text = role;
                SetDisplay(seat.Role, role.Length > 0 && !OnlyLooks);
                var (text, good) = stateOf(id);
                seat.State.text = text;
                seat.State.EnableInClassList("party-seat__state--good", good);
                seat.Root.EnableInClassList("party-seat--ready", good);
                seat.Root.EnableInClassList("party-seat--own", own);
            }
        }
    }
}
