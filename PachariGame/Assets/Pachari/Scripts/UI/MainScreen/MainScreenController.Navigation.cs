using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The way from page to page: the buttons in the header with their counts, and what each of them opens.</summary>
    public partial class MainScreenController
    {
        private VisualElement CreateBankRow()
        {
            bankRow = CreateNavRow("B", "badge--bank", "Bank", bankIcon, out bankRowCount);
            bankRow.AddToClassList("nav-bank");
            bankRow.AddToClassList("nav-half");
            bankRow.RegisterCallback<ClickEvent>(_ => ShowBank());
            RefreshBankRow();
            return bankRow;
        }

        private VisualElement CreateQuestRow()
        {
            questRow = CreateNavRow("Q", "badge--quests", "Quests", questIcon, out questRowCount);
            questRow.AddToClassList("nav-half");
            questRow.AddToClassList("nav-half--left");
            questRow.RegisterCallback<ClickEvent>(_ => ShowQuests());
            RefreshQuestNavigation();
            return questRow;
        }

        private VisualElement CreateShopRow()
        {
            shopRow = CreateNavRow("S", "badge--shop", "Shop", shopIcon, out shopRowCount);
            shopRow.AddToClassList("nav-half");
            shopRow.RegisterCallback<ClickEvent>(_ => ShowShop());
            return shopRow;
        }

        private void RefreshQuestNavigation()
        {
            if (questRowCount == null || currentSession == null) return;
            var journal = currentSession.Quests;
            int ready = journal.GetReadyToClaim().Count() + journal.GetActiveOrAvailable().Count(journal.HasGoodsFor) + currentSession.Bounties.ReadyCount;
            // Only what can be turned in is worth a number, in gold.
            var waiting = currentSession.Fire.Waiting;
            bool night = waiting != null;
            SetNavCount(questRowCount, ready > 0 ? $"{ready}" : "", "Quests" + (ready > 0 ? $"\n{ready} ready to turn in" : "") + (night ? $"\n{waiting.Kind} waits for you" : journal.LastActWaits ? "\nThe last act waits for you" : ""), true);
            ShowNavDot(questRowCount, (night || journal.LastActWaits) && ready == 0);
            RefreshJournalButton(); // a finished set is claimed there
        }

        private void RefreshBankRow()
        {
            if (bankRowCount == null || inventory == null) return;
            // Only worth a number once it gets full.
            bool nearlyFull = inventory.UsedSlots * 10 >= inventory.Capacity * 8;
            SetNavCount(bankRowCount, nearlyFull ? $"{inventory.UsedSlots}/{inventory.Capacity}" : "", $"Bank\n{inventory.UsedSlots} of {inventory.Capacity} slots used");
            RefreshBankMoreButton();
            bankRowCount.EnableInClassList("nav-tile__count--full", inventory.IsFull);
        }

        private VisualElement CreateCampRow()
        {
            campRow = CreateNavRow("C", "badge--camp", "Camp", campIcon, out campRowCount);
            campRow.AddToClassList("nav-half");
            campRow.AddToClassList("nav-half--left");
            campRow.RegisterCallback<ClickEvent>(_ => ShowCamp());
            RefreshCamp();
            return campRow;
        }

        private VisualElement CreateTownRow()
        {
            townRow = CreateNavRow("T", "badge--town", "Town", townIcon, out townRowCount);
            townRow.AddToClassList("nav-half");
            townRow.AddToClassList("nav-half--left");
            townRow.RegisterCallback<ClickEvent>(_ => OpenTown());
            RefreshTownCount();
            return townRow;
        }

        /// <summary>The Town tile's hover text: every building's level added up, out of the most there can be.</summary>
        private void RefreshTownCount()
        {
            var state = currentSession?.Town;
            if (townRowCount == null || state == null) return;
            string ready = payable.Count == 0 ? "" : $"\nYou can pay for {(payable.Count == 1 ? TownCatalog.Find(payable[0]).Name : $"{payable.Count} buildings")} now";
            SetNavCount(townRowCount, "", $"Town\nTown level {state.TotalLevels} of {state.MaxTotalLevels}{ready}");
        }

        // The buildings whose next level can be paid for now, looked up now and then: gold and goods change with every action.
        private readonly List<string> payable = new();
        private VisualElement townDot;
        private float payableClock;

        private void TickPayableBuildings(float deltaSeconds)
        {
            payableClock -= deltaSeconds;
            if (payableClock > 0 || currentSession == null || townRow == null) return;
            payableClock = 1f;
            RefreshNoticeBoard(); // a new fighting level may open it
            RefreshTownConditions(true);
            var now = TownCatalog.Buildings.Where(b => currentSession.CanPayBuilding(b.Id)).Select(b => b.Id).ToList();
            if (shownHost == null) town?.MarkPayable(now);
            else RefreshHostTown();
            RefreshGiftsOnTheWay();
            if (townDot?.panel != null && now.SequenceEqual(payable)) return;
            payable.Clear();
            payable.AddRange(now);
            if (townDot?.panel == null)
            {
                townDot = new VisualElement { name = "town-dot", pickingMode = PickingMode.Ignore };
                townDot.AddToClassList("better-mark");
                townRow.Q(className: "nav-tile__badge").Add(townDot);
            }
            SetDisplay(townDot, payable.Count > 0);
            RefreshTownCount();
        }

        private void OnTownLevelChanged(string buildingId, int level)
        {
            RefreshTownCount();
            RefreshTownConditions(false);
            RefreshDebugTools();
        }

        /// <summary>A Camp / Bank button: its icon (or a letter if there is none), title and a count.</summary>
        private static VisualElement CreateNavRow(string letterText, string badgeClass, string title, Texture2D icon,
            out Label right)
        {
            // A tile in the top bar: a big icon, the name under it, and a small number in the corner when there is one to tell.
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            row.AddToClassList("nav-tile");
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(badgeClass);
            badge.AddToClassList("nav-tile__badge");
            if (icon != null)
            {
                badge.AddToClassList("badge--icon");
                var image = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.AddToClassList("badge__icon");
                image.AddToClassList("nav-tile__icon");
                AddNavMotion(row, image);
                badge.Add(image);
            }
            else
            {
                var letter = new Label(letterText);
                letter.AddToClassList("badge__letter");
                badge.Add(letter);
            }
            row.Add(badge);
            var name = new Label(title);
            name.AddToClassList("skill-row__name");
            name.AddToClassList("nav-tile__name");
            row.Add(name);
            right = new Label();
            right.AddToClassList("skill-row__level");
            right.AddToClassList("nav-tile__count");
            row.Add(right);
            name.pickingMode = PickingMode.Ignore;
            right.pickingMode = PickingMode.Ignore;
            right.style.display = DisplayStyle.None;
            row.tooltip = title;
            return row;
        }

        /// <summary>The small number in the corner of a top bar tile (none hides it); its hover text says what it counts.</summary>
        private static void SetNavCount(Label count, string number, string hover, bool ready = false)
        {
            if (count == null) return;
            count.text = number;
            count.style.display = number.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            count.EnableInClassList("nav-tile__count--ready", ready);
            if (count.parent != null) count.parent.tooltip = hover;
        }

        /// <summary>Who is at the fire: the lobby's members while in one, otherwise just you.</summary>
        private string lastCampStyle;
        private (string outfit, string dye, string title) lastCampLook;
        /// <summary>Alone there is no lobby to say that the outfit or title changed, so the camp looks itself.</summary>
        private bool IsLookNew() => currentSession != null &&
            lastCampLook != (currentSession.Wardrobe.OutfitId, currentSession.Wardrobe.DyeId, currentSession.Titles.Shown);
        private int lastCampLevel;
        private (string skill, int level) lastCampWork;
        private (string, int) CampWork => currentSession?.ActiveSkillId is { Length: > 0 } id ? (id, currentSession.Skills.GetLevel(id)) : ("", 0);
        private bool IsWorkNew() => lastCampWork != CampWork;
        private void RefreshCamp()
        {
            if (camp == null) return;
            lastCampStyle = LocalCampStyle;
            lastCampWork = CampWork;
            lastCampLevel = LocalCampLevel(lastCampStyle);
            lastCampLook = (currentSession?.Wardrobe.OutfitId, currentSession?.Wardrobe.DyeId, currentSession?.Titles.Shown);
            var members = LobbyCampMembers() ?? new List<CampMember> { LocalCampMember(localName, 0) };
            camp.SetMembers(members);
            camp.Props.SetTrophies(TrophiesAtTheFire, database);
            SetNavCount(campRowCount, camp.MemberCount > 1 ? $"{camp.MemberCount}/{CampView.SeatCount}" : "", $"Camp\n{camp.MemberCount} of {CampView.SeatCount} at the fire");
        }

        private readonly PictureMemory pictureMemory = new();

        private void ClearNavSelection()
        {
            hoverBox?.Hide(); // it explained something on the page that closes now
            SetSceneBare(false);
            if (libraryPanel != null) libraryPanel.style.display = DisplayStyle.None; // kept: to look for it in the whole screen took longer than all the rest here
            CloseSkillEquipmentPicker();
            if (selected != null && rows.TryGetValue(selected.Id, out var old))
                old.Root.RemoveFromClassList("skill-row--selected");
            selected = null;
            RefreshHeader();
            combatRow?.RemoveFromClassList("skill-row--selected");
            bankRow?.RemoveFromClassList("skill-row--selected");
            pictureMemory.PageChanged();
            campRow?.RemoveFromClassList("skill-row--selected");
            townRow?.RemoveFromClassList("skill-row--selected");
            questRow?.RemoveFromClassList("skill-row--selected");
            shopRow?.RemoveFromClassList("skill-row--selected");
            partyRow?.RemoveFromClassList("skill-row--selected");
            skillDetailHost.style.display = DisplayStyle.None;
            skillForecast.style.display = DisplayStyle.None;
            forecastSkillId = null;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            bank.Visible = false;
            if (camp != null) camp.Visible = false;
            if (raidView != null) raidView.Visible = false;
            if (towerView != null) towerView.Visible = false;
            if (town != null) town.Visible = false;
            itemToastStack?.RemoveFromClassList("item-toast-stack--top");
            itemToastStack?.RemoveFromClassList("item-toast-stack--header");
            itemToastStack?.RemoveFromClassList("item-toast-stack--party");
            itemToastStack?.RemoveFromClassList("item-toast-stack--combat");
            itemToastStack?.RemoveFromClassList("item-toast-stack--bar");
            PlaceContentToasts();
            SetDisplay(questView, false);
            SetDisplay(shopView, false);
            if (catalog != null) catalog.Visible = false;
            debugButton?.RemoveFromClassList("header__debug--open");
            MusicPlayer.AtCamp = false;
            combatPanel?.Hide();
            RefreshDebugTools();    // the town's debug buttons go when the town does
        }

        private void ShowCamp()
        {
            ClearNavSelection();
            campRow.AddToClassList("skill-row--selected");
            RefreshCamp();
            camp.Visible = true;
            MusicPlayer.AtCamp = true;      // the cave theme plays only by the fire
        }

        private void ShowTown()
        {
            ClearNavSelection();
            townRow.AddToClassList("skill-row--selected");
            town.Visible = true;
            RefreshTownConditions(true);
            TownNewsIsOld(); // the window of a building may still be open from the last visit
            RefreshTownMarks();
            RefreshNoticeBoard();
            MessagesOffThePage(); // the town's buildings fill the map, and the quests of whoever lives there have their buttons at the right
            RefreshDebugTools();
        }

        private void ShowBank()
        {
            ClearNavSelection();
            bankRow.AddToClassList("skill-row--selected");
            bank.Visible = true;
            MessagesOffThePage(); // not over the sell buttons
        }

        private void ShowCatalog()
        {
            ClearNavSelection();
            debugButton?.AddToClassList("header__debug--open");
            catalog.Visible = true;
        }

        private void ShowQuests()
        {
            ClearNavSelection();
            questRow.AddToClassList("skill-row--selected");
            SetDisplay(questView, true);
            MessagesOffThePage(); // a reward brings news, and the next Claim reward lies where the news would be
            RefreshQuestView();
        }

        private void SetQuestView(QuestJournalView view)
        {
            boardTab = BoardTab.Story;
            questViewMode = view;
            RefreshQuestView();
        }

        private void ShowShop() => ShowShopOn(ShopOrder.FirstTab(currentSession, database, selected?.Id, shopSelectedCategory));

        // A link opens its tab at once: a tab that was only passed on the way would count as looked at.
        private void ShowShopOn(string tab)
        {
            shopSelectedCategory = tab;
            ForgetShopVisit();
            _ = ShopLooked; // what is new is known before the next line makes it old
            shopStatus.text = ""; // what was bought on the last visit is no news
            currentSession.LookAtShop();
            RefreshNextStepNotes();
            ClearNavSelection();
            shopRow.AddToClassList("skill-row--selected");
            SetDisplay(shopView, true);
            MessagesOffThePage();
            RefreshShopView();
            RefreshMerchantView();
        }
    }
}
