using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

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
            if (root.Q("camp-top") is not { } row) return;
            var button = new Button(() => ShowFriends()) { name = "camp-friends", text = "Friends", tooltip = "Look at the friends in your camp and those you met before" };
            button.AddToClassList("button");
            button.AddToClassList("camp__button");
            row.Add(button);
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
            header.Add(HelpMark("friends"));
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
                RecordLabel(friendBody, shown.name == null ? "This friend is not in the camp anymore." : $"Waiting for news from {shown.name}. This can take a minute, and needs the newest version of the game on both sides.", "empty");
            else
            {
                bool own = shown.id == 0 && shown.seen == null;
                DrawFriendFigure(shown.id, shown.name, shown.card, shown.seen, own);
                DrawFriendFacts(shown.card, own);
                if (friendBody.Q<ScrollView>("friend-list") is { } list) { list.userData = looked; OnceLaidOut(list, () => list.scrollOffset = scrolled); }
            }
            if (!string.IsNullOrEmpty(focused) && friendWindow.Q(focused) is { } again) again.Focus();
        }

        private void DrawFriendFigure(ulong id, string name, FriendCard card, DateTime? seen, bool own)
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
            RecordLabel(side, own ? card.Name : name, "title").AddToClassList("friend__name");
            if (own)
            {
                // On their own page the title is the way to where titles are put on.
                var choose = RecordButton(side, title?.Name ?? "Choose a title", () => { CloseFriend(); ShowRecords("titles"); });
                choose.name = "friend-title";
                choose.tooltip = "Choose the title after your name";
                choose.AddToClassList("friend__title-pick");
            }
            else if (title != null) side.Add(Words(title.Name, "friend__title"));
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

        private void DrawFriendFacts(FriendCard card, bool own)
        {
            var list = RecordElement(friendBody, new ScrollView(ScrollViewMode.Vertical) { name = "friend-list", horizontalScrollerVisibility = ScrollerVisibility.Hidden }, "list");
            list.AddToClassList("friend__list");
            var top = Div("friend__top");
            top.Add(FriendGear(card));
            top.Add(FriendSkills(card, own));
            list.Add(top);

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
        }

        // The levels as in the menu on the left: gathering, crafting and combat beside each other. On their own page the player
        // picks here the one skill whose gear the page shows.
        private VisualElement FriendSkills(FriendCard card, bool own)
        {
            string onShow = card.OnShow().skill;
            var part = Div("friend__skills");
            if (own) part.Add(Words("Click a skill to show its gear on your page. Your friends see the one you pick.", "friend__hint"));
            var groups = Div("friend__groups");
            foreach (SkillGroup group in Enum.GetValues(typeof(SkillGroup)))
            {
                var column = Div("friend__group");
                column.Add(Words(group.ToString(), "friend__group-name"));
                foreach (var skill in database.Skills)
                {
                    if (skill == null || skill.Group != group || !card.Levels.TryGetValue(skill.Id, out int level)) continue;
                    string id = skill.Id;
                    var cell = own ? new Button(() => PutOnShow(id)) { tooltip = id == onShow ? "Your page shows this skill" : $"Show your {skill.DisplayName} gear on your page" } : new VisualElement();
                    cell.name = "friend-skill-" + id;
                    cell.AddToClassList("friend__skill");
                    cell.EnableInClassList("friend__skill--pick", own);
                    cell.EnableInClassList("friend__skill--shown", id == onShow);
                    cell.Add(Picture(skill.Icon, "friend__skill-picture"));
                    cell.Add(Words(skill.DisplayName, "friend__skill-name"));
                    cell.Add(Words(level.ToString(), "friend__skill-level"));
                    foreach (var inside in cell.Children()) inside.pickingMode = PickingMode.Ignore;
                    column.Add(cell);
                }
                groups.Add(column);
            }
            part.Add(groups);
            return part;
        }

        private void PutOnShow(string skillId)
        {
            if (currentSession == null) return;
            currentSession.CardSkill = skillId; // the card says it, and so goes out to the camp by itself (see CardSync)
            DrawFriendWindow();
        }

        // What they wear for the skill on show, every piece at the place it has on the equipment screens. Only to look at.
        private VisualElement FriendGear(FriendCard card)
        {
            var (skillId, gear) = card.OnShow();
            var skill = database.Get(skillId);
            var box = Div("friend__gear");
            var head = Div("friend__gear-head");
            head.Add(Picture(skill?.Icon, "friend__skill-picture"));
            head.Add(Words($"{skill?.DisplayName} gear", "friend__gear-title"));
            box.Add(head);
            var doll = Div("equipment-doll");
            string style = skillId == "defence" ? "melee" : skillId;
            bool fights = skill?.Group == SkillGroup.Combat;
            // A mage's runes are not worn, so a friend's card does not know them: no cell for them.
            var cells = fights ? CombatPanel.CellsFor(style).Select(c => c.slot == EquipmentSlot.Ammo && style != "ranged" ? (null, false) : c).ToList() : (skillId == "fishing" ? FishingEquipmentLayout : EquipmentLayout).SelectMany(row => row).Select(slot => (slot, shield: false)).ToList();
            gear.TryGetValue(nameof(EquipmentSlot.Tool), out var weapon);
            for (int i = 0; i < cells.Count; i += 3)
            {
                var line = Div("equipment-doll__row");
                for (int k = i; k < i + 3; k++) line.Add(Cell(cells[k].slot, cells[k].shield, fights && style != "magic" && k % 3 == 2 && cells[k - 1].slot == EquipmentSlot.Chest && weapon.IsTwoHanded()));
                doll.Add(line);
            }
            box.Add(doll);
            if (gear.Count == 0) box.Add(Words("Nothing worn for this skill.", "friend__gear-none"));
            return box;

            VisualElement Cell(EquipmentSlot? slot, bool shield, bool taken)
            {
                if (taken) return Empty(Picture(ItemImage(weapon), "friend__slot-taken"), "The weapon needs both hands", "Both hands", true);
                if (slot == null && !shield) return Div("equipment-doll__gap");
                string place = shield ? FriendCard.ShieldPlace : slot.ToString();
                string name = shield ? "Shield" : slot == EquipmentSlot.Tool && fights ? "Weapon" : SlotName(slot.Value);
                if (!gear.TryGetValue(place, out var item))
                    return Empty(Picture(shield ? Resources.Load<Texture2D>("Pachari/EquipmentSlots/shield") : EquipmentSlotIcons.For(slot.Value, fights), "equipment-doll__icon"), name + ": empty", name.StartsWith("Ring") ? "Ring" : name);
                var button = new Button(() => ShowItemInfo(item)) { name = "friend-gear-" + place };
                button.AddToClassList("equipment-doll__slot");
                button.AddToClassList("equipment-doll__slot--filled");
                GearLook.Mark(button, item);
                var picture = Picture(ItemImage(item), "equipment-doll__icon");
                GearPicture.ShowSmall(picture, ItemImage(item), GearEffects.LivesWorn(item, gear.Values));
                button.Add(picture);
                new GearSlot(button, picture).Say(CombatPanel.SlotWord(item.DisplayName));
                RegisterItemTooltip(button, item);
                return button;
            }

            VisualElement Empty(Image picture, string says, string word, bool taken = false)
            {
                var cell = Div("equipment-doll__slot", "friend__slot--empty");
                cell.tooltip = says;
                cell.Add(picture);
                new GearSlot(cell, picture).Say(word, empty: !taken, taken: taken);
                return cell;
            }
        }
    }
}
