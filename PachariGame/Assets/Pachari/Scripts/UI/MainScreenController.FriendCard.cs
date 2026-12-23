using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Looking at a friend: a window with everything their card says (see FriendCard). It opens with a click on a player at the
    /// fire, on a name in the camp chat and on a seat of the party, and from the Friends button. Friends who are away are shown
    /// as they were last seen.
    /// </summary>
    public partial class MainScreenController
    {
        private CardSync cardLink;
        private VisualElement friendWindow, friendTabs, friendBody;
        private FireLitFigure friendFigure;
        private string friendShown = "", friendDrawn;   // the profile looked at, and what was drawn
        private ulong friendAwaited;                    // clicked, but their card is not here yet
        private bool IsFriendOpen => friendWindow != null;

        private void SetupFriendCards(VisualElement root)
        {
            cardLink = game != null ? game.Cards : null;
            if (cardLink != null) cardLink.Changed += RefreshFriendWindow;
            if (raidView != null) raidView.MemberClicked = ShowFriend;
            root.Q("camp-friends")?.RemoveFromHierarchy();
            if (campInviteButton?.parent is not { } row) return;
            var button = new Button(() => ShowFriends()) { name = "camp-friends", text = "Friends", tooltip = "Look at the friends in your camp and those you met before" };
            button.AddToClassList("button");
            button.AddToClassList("camp__button");
            row.Insert(row.IndexOf(campInviteButton) + 1, button);
        }

        /// <summary>A player here can be clicked, or chosen with the keyboard or controller, to look at them. The class tells the controller and the sounds that it can be pressed (see UiFeel).</summary>
        internal static void MakeFriendLink(VisualElement element, Action look)
        {
            element.pickingMode = PickingMode.Position;
            element.focusable = true;
            element.AddToClassList("friend-link");
            element.RegisterCallback<ClickEvent>(e => { if (e.target is not Button) look(); });
        }

        private void UnbindFriendCards()
        {
            CloseFriend();
            if (cardLink != null) cardLink.Changed -= RefreshFriendWindow;
            cardLink = null;
        }

        private void CloseFriend()
        {
            friendWindow?.RemoveFromHierarchy();
            friendWindow = friendTabs = friendBody = null;
            friendFigure?.Dispose();
            friendFigure = null;
            friendAwaited = 0;
        }

        /// <summary>Opens the card of somebody in the camp, or the player's own.</summary>
        private void ShowFriend(ulong id)
        {
            if (currentSession == null) return;
            bool own = id == 0 || boundLobby == null || boundLobby.State != LobbyState.InLobby || boundLobby.Members.Any(m => m.Id == id && m.IsLocal);
            string profile = own ? currentSession.ProfileId : cardLink?.Of(id)?.Profile ?? "";
            OpenFriendWindow(profile);
            if (profile.Length == 0) { friendAwaited = id; DrawFriendWindow(); }
        }

        /// <summary>Opens the window on the first friend there is.</summary>
        private void ShowFriends()
        {
            if (currentSession == null) return;
            var people = FriendPeople();
            OpenFriendWindow(people.FirstOrDefault(p => p.card != null && p.card.Profile != currentSession.ProfileId).card?.Profile ?? currentSession.ProfileId);
        }

        private void OpenFriendWindow(string profile)
        {
            CloseFriend();
            if (uiRoot == null || database == null) return;
            HideEquipmentTooltip();
            CloseWelcome();
            friendShown = profile;
            var shade = friendWindow = RecordElement(uiRoot, new VisualElement { name = "friend-window", focusable = true }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseFriend(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("friend-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "Friends", "title");
            RecordButton(header, "?", () => ShowHelp("friends")).tooltip = "What can I do here?";
            RecordButton(header, "Close", CloseFriend).name = "friend-close";
            friendTabs = RecordElement(panel, new VisualElement(), "tabs");
            friendBody = Div("friend");
            panel.Add(friendBody);
            DrawFriendWindow();
            shade.Focus();
        }

        // The campmates, then the player, then friends from before. A campmate whose card has not come has none.
        private List<(ulong id, string name, FriendCard card, DateTime? seen)> FriendPeople()
        {
            var people = new List<(ulong, string, FriendCard, DateTime?)>();
            var here = new HashSet<string>();
            if (boundLobby != null && boundLobby.State == LobbyState.InLobby)
                foreach (var member in boundLobby.Members)
                {
                    if (member.IsLocal) continue;
                    var card = cardLink?.Of(member.Id);
                    if (card != null) here.Add(card.Profile);
                    people.Add((member.Id, member.Name, card, null));
                }
            people.Add((0, "You", FriendCard.Of(currentSession, database), null));
            foreach (var (card, seen) in currentSession.Friends.Cards)
                if (!here.Contains(card.Profile) && card.Profile != currentSession.ProfileId) people.Add((0, card.Name, card, seen));
            return people;
        }

        private void RefreshFriendWindow()
        {
            if (!IsFriendOpen || currentSession == null) return;
            if (friendAwaited != 0 && cardLink?.Of(friendAwaited) is { } come) { friendShown = come.Profile; friendAwaited = 0; }
            DrawFriendWindow();
        }

        private void DrawFriendWindow()
        {
            if (!IsFriendOpen) return;
            var people = FriendPeople();
            var shown = people.FirstOrDefault(p => friendAwaited != 0 ? p.id == friendAwaited : p.card?.Profile == friendShown);
            string now = string.Join("\n", people.Select(p => p.id + p.name + p.seen)) + "\n" + friendAwaited + shown.card?.Write();
            if (now == friendDrawn && friendBody.childCount > 0) return;
            friendDrawn = now;
            string focused = (friendWindow.focusController?.focusedElement as VisualElement)?.name;
            var oldList = friendBody.Q<ScrollView>("friend-list");
            // New numbers leave the place in the list; another friend starts at the top.
            string looked = shown.card?.Profile ?? "";
            var scrolled = oldList != null && oldList.userData as string == looked ? oldList.scrollOffset : Vector2.zero;
            friendTabs.Clear();
            foreach (var person in people)
            {
                var chosen = person;
                var tab = RecordButton(friendTabs, person.seen != null ? person.name + " (away)" : person.name, () =>
                {
                    friendAwaited = chosen.card == null ? chosen.id : 0;
                    friendShown = chosen.card?.Profile ?? "";
                    DrawFriendWindow();
                });
                tab.enableRichText = false; // names come from other players
                tab.name = "friend-tab-" + (person.card?.Profile ?? person.id.ToString());
                tab.EnableInClassList("records-selected", person.Equals(shown));
                tab.EnableInClassList("friend-tab--away", person.seen != null);
            }
            friendBody.Clear();
            if (shown.card == null)
                RecordLabel(friendBody, shown.name == null ? "This friend is not in the camp any more." : $"Waiting for news from {shown.name}. This can take a minute, and needs the newest version of the game on both sides.", "empty");
            else
            {
                DrawFriendFigure(shown.id, shown.name, shown.card, shown.seen);
                DrawFriendFacts(shown.card);
                if (friendBody.Q<ScrollView>("friend-list") is { } list) { list.userData = looked; list.schedule.Execute(() => list.scrollOffset = scrolled).StartingIn(30); }
            }
            if (!string.IsNullOrEmpty(focused) && friendWindow.Q(focused) is { } again) again.Focus();
        }

        private void DrawFriendFigure(ulong id, string name, FriendCard card, DateTime? seen)
        {
            var side = Div("friend__side");
            friendBody.Add(side);
            int character = CampView.CharacterFor(card.Style, card.StyleLevel);
            friendFigure ??= new FireLitFigure();
            friendFigure.AddToClassList("friend__figure");
            if (Resources.Load<Texture2D>($"Pachari/CampSeats/near_{character}") is { } sprite && friendFigure.userData as Texture2D != sprite)
            {
                friendFigure.SetSprite(sprite, new Vector2(60, 10), true);
                friendFigure.userData = sprite;
            }
            friendFigure.SetLook(card.Look, Color.white, character, false);
            friendFigure.ApplyLight(.5f);
            side.Add(friendFigure);
            var (title, badges) = TitleCatalog.For(database).Read(card.Title);
            RecordLabel(side, name == "You" && id == 0 ? card.Name : name, "title").AddToClassList("friend__name");
            if (title != null) side.Add(Words(title.Name, "friend__title"));
            if (badges.Count > 0)
            {
                var row = Div("friend__badges");
                foreach (var badge in badges) row.Add(Badge(badge, database));
                side.Add(row);
            }
            side.Add(Words($"{ItemDefinition.ClassName(card.Style)}, level {card.StyleLevel}", "friend__line"));
            side.Add(Words($"Total level {card.TotalLevel:N0}", "friend__line"));
            if (seen is { } when) side.Add(Words($"Last seen {FriendBook.Ago(when, DateTime.UtcNow)}", "friend__line", "friend__line--away"));
            string doing = card.DoingText(database, boss => currentSession.Raids.FindBoss(boss)?.Name);
            if (doing.Length > 0) side.Add(Words((seen == null ? "Now: " : "Then: ") + doing, "friend__line"));
            if (id == 0) return;
            var trade = RecordButton(side, "Trade", () => { CloseFriend(); ShowCamp(); tradeLink?.Ask(id); });
            trade.name = "friend-trade";
            trade.SetEnabled(tradeLink != null && string.IsNullOrEmpty(game != null ? game.WhyCampClosed() : ""));
        }

        private void DrawFriendFacts(FriendCard card)
        {
            var list = RecordElement(friendBody, new ScrollView(ScrollViewMode.Vertical) { name = "friend-list", horizontalScrollerVisibility = ScrollerVisibility.Hidden }, "list");
            list.AddToClassList("friend__list");
            AddGear("Fighting gear", card.FightGear, "Nothing worn for a fight.");
            if (card.WorkSkill.Length > 0) AddGear($"Gear for {SkillName(card.WorkSkill)}", card.WorkGear, "Nothing worn for this.");

            RecordLabel(list, "Skill levels", "section");
            var skills = Div("friend__grid");
            foreach (var skill in database.Skills)
            {
                if (skill == null || !card.Levels.TryGetValue(skill.Id, out int level)) continue;
                var cell = Div("friend__skill");
                cell.Add(Picture(skill.Icon, "friend__skill-picture"));
                cell.Add(Words(skill.DisplayName, "friend__skill-name"));
                cell.Add(Words(level.ToString(), "friend__skill-level"));
                skills.Add(cell);
            }
            list.Add(skills);

            RecordLabel(list, $"Companions ({card.Pets.Count} of {CompanionCatalog.All.Count})", "section");
            if (card.Pets.Count == 0) RecordLabel(list, "None found yet.", "empty");
            var pets = Div("friend__grid");
            foreach (string id in card.Pets)
            {
                var pet = CompanionCatalog.Find(id);
                var picture = Picture(CompanionArt.Icon(pet, card.StageOf(id)), "friend__pet");
                picture.pickingMode = PickingMode.Position;
                picture.EnableInClassList("friend__pet--with", id == card.ActivePet);
                picture.tooltip = $"{pet.Name} the {CompanionGrowth.KindAt(pet, card.StageOf(id))}" + (id == card.ActivePet ? ", helps them now" : "");
                pets.Add(picture);
            }
            list.Add(pets);

            RecordLabel(list, $"Achievements ({card.Achievements.Count} of {AchievementCatalog.All.Count(a => AchievementCatalog.ShownTo(currentSession.Achievements).Contains(a) || card.Achievements.Contains(a.Id))})", "section");
            if (card.Achievements.Count == 0) RecordLabel(list, "None yet.", "empty");
            var done = Div("friend__grid");
            foreach (var achievement in AchievementCatalog.All)
            {
                if (!card.Achievements.Contains(achievement.Id)) continue;
                var chip = Words(achievement.NameFor(currentSession), "friend__achievement"); // a friend can be acts ahead
                chip.tooltip = achievement.Text;
                done.Add(chip);
            }
            list.Add(done);

            void AddGear(string title, List<ItemDefinition> gear, string none)
            {
                RecordLabel(list, title, "section");
                if (gear.Count == 0) { RecordLabel(list, none, "empty"); return; }
                var grid = Div("friend__grid");
                foreach (var item in gear)
                {
                    var worn = item;
                    var button = new Button(() => ShowItemInfo(worn));
                    button.AddToClassList("friend__item");
                    GearLook.Mark(button, item);
                    button.Add(Picture(ItemImage(item), "friend__item-picture"));
                    var name = Words(item.DisplayName, "friend__item-name");
                    GearLook.MarkName(name, item);
                    button.Add(name);
                    RegisterItemTooltip(button, item);
                    grid.Add(button);
                }
                list.Add(grid);
            }
        }
    }
}
