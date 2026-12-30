using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The Quest Board's extra tabs: daily bounties, companions and achievements. They draw into the same
    /// list as the story contracts, so the board looks and scrolls the same.
    /// </summary>
    public partial class MainScreenController
    {
        private enum BoardTab { Story, Bounties, Companions, Achievements }

        private BoardTab boardTab = BoardTab.Story;
        private Button bountiesTabButton, companionsTabButton, achievementsTabButton, questActRead;
        private VisualElement boardTabsRoot;
        private float boardTabsTimer;
        private bool boardTabsBound;

        private void SetUpBoardTabs(VisualElement root)
        {
            bountiesTabButton = root.Q<Button>("quest-tab-bounties");
            companionsTabButton = root.Q<Button>("quest-tab-companions");
            achievementsTabButton = root.Q<Button>("quest-tab-achievements");
            questActRead = root.Q<Button>("quest-act-read");
            SetUpMainStory(root);
            SetUpFireSign(root);
            if (boardTabsRoot == root) return;
            boardTabsRoot = root;
            WatchBoardPresses(root);
            if (bountiesTabButton != null) bountiesTabButton.clicked += () => SetBoardTab(BoardTab.Bounties);
            if (companionsTabButton != null) companionsTabButton.clicked += () => SetBoardTab(BoardTab.Companions);
            if (achievementsTabButton != null) achievementsTabButton.clicked += () => SetBoardTab(BoardTab.Achievements);
            if (questActRead != null) questActRead.clicked += ShowMainStory;
        }

        private void SetBoardTab(BoardTab tab)
        {
            boardTab = tab;
            RefreshQuestView();
        }

        private void BindContent(GameSession session)
        {
            if (session == null) return;
            session.Bounties.Changed += OnContentChanged;
            session.Bounties.Finished += OnBountyFinished;
            session.Bounties.AutoPaid += OnBountiesPaid;
            boardTabsBound = true;
            BindCompanions(session);
            BindAchievements(session);
            BindItemSets(session);
            BindTitles(session);
            BindTrophies(session);
            BindGoals(session);
            BindRandomEvents(session);
            BindNextSteps(session);
        }

        private void UnbindContent()
        {
            if (!boardTabsBound || currentSession == null) return;
            currentSession.Bounties.Changed -= OnContentChanged;
            currentSession.Bounties.Finished -= OnBountyFinished;
            currentSession.Bounties.AutoPaid -= OnBountiesPaid;
            UnbindCompanions();
            UnbindAchievements();
            UnbindItemSets();
            UnbindTitles();
            UnbindTrophies();
            UnbindGoals();
            UnbindRandomEvents();
            UnbindNextSteps();
            boardTabsBound = false;
        }

        private void OnContentChanged() => questsDirty = true;

        /// <summary>Redraws the open board now and then, so the countdown and progress stay true.</summary>
        private void TickContentUi(float deltaSeconds)
        {
            TickQuestGoods(deltaSeconds);
            boardTabsTimer += deltaSeconds;
            if (boardTabsTimer < 20f) return;
            boardTabsTimer = 0f;
            if (boardTab != BoardTab.Story && questView?.style.display == DisplayStyle.Flex) questsDirty = true;
        }

        private void OnBountiesPaid(int jobs, long gold)
        {
            string message = $"New day: {jobs} finished bount{(jobs == 1 ? "y was" : "ies were")} paid, {gold:N0} gold" +
                (currentSession?.Bounties.LastPaidItemsWait == true ? ". Your bank is full, so an item waits until there is room" : "");
            ShowNotice(message, listed: false);
            notifications.AddEvent(message, DateTime.Now);
        }

        private void OnBountyFinished(Bounty bounty)
        {
            string message = $"Daily bounty done: {BountyCalendar.Describe(bounty)}. Claim it on the Quest Board";
            ShowNotice(message, listed: false);
            notifications.AddEvent(message, DateTime.Now);
        }

        /// <summary>Draws an extra tab if one is chosen; false leaves the story contracts to the caller.</summary>
        private bool RefreshBoardTab()
        {
            questActiveButton?.EnableInClassList("quest-tab--selected", boardTab == BoardTab.Story && questViewMode == QuestJournalView.Active);
            questAllButton?.EnableInClassList("quest-tab--selected", boardTab == BoardTab.Story && questViewMode == QuestJournalView.All);
            questCompletedButton?.EnableInClassList("quest-tab--selected", boardTab == BoardTab.Story && questViewMode == QuestJournalView.Completed);
            bountiesTabButton?.EnableInClassList("quest-tab--selected", boardTab == BoardTab.Bounties);
            companionsTabButton?.EnableInClassList("quest-tab--selected", boardTab == BoardTab.Companions);
            achievementsTabButton?.EnableInClassList("quest-tab--selected", boardTab == BoardTab.Achievements);
            if (questActRead != null) SetDisplay(questActRead, StorySwitch.IsOn && boardTab == BoardTab.Story);
            PlaceQuestHead();
            SetDisplay(questActBanner, boardTab != BoardTab.Story == phoneLayout); // on the phone the main story has its own button above, on a computer the act stands here
            SetDisplay(achievementChoice, boardTab == BoardTab.Achievements);
            if (bountySign != null) SetDisplay(bountySign, boardTab == BoardTab.Bounties);
            foreach (var view in new[] { questActiveButton, questAllButton, questCompletedButton }) SetDisplay(view, boardTab == BoardTab.Story);
            RefreshFireSign();
            if (boardTab != BoardTab.Bounties) questList.RemoveFromClassList("quest-board-list--beside");
            if (boardTab == BoardTab.Story) return false;
            if (boardTab != BoardTab.Bounties) questList.Clear();
            switch (boardTab)
            {
                case BoardTab.Bounties: DrawBounties(); break;
                case BoardTab.Companions: DrawCompanions(); break;
                default: DrawAchievements(); break;
            }
            RefreshQuestNavigation();
            return true;
        }

        /// <summary>After the last act, a player whose Lantern was lost to a death can buy it again here.</summary>
        private VisualElement LanternOffer()
        {
            var card = Div("quest-card");
            var body = Div("quest-card__body");
            body.Add(Words("THE LAST LIGHT", "quest-card__eyebrow"));
            body.Add(Words("Ansel's Lamp", "quest-card__title"));
            body.Add(Words(StorySwitch.IsOn ? "Your lamp is gone. Marla makes another one for gold." : "Your lamp is gone. You can buy another one for gold.", "quest-card__description"));
            body.Add(Words($"PRICE   {GameSession.LanternPrice:N0} gold", "quest-card__rewards"));
            var button = new Button { text = "Buy again" };
            button.AddToClassList("button");
            button.AddToClassList("quest-card__action");
            if (currentSession.Gold >= GameSession.LanternPrice) button.AddToClassList("button--primary");
            else button.SetEnabled(false);
            button.clicked += () => { currentSession.TryBuyLantern(); RefreshQuestView(); };
            card.Add(body);
            card.Add(button);
            return card;
        }

        private static VisualElement Div(params string[] classes)
        {
            var element = new VisualElement();
            foreach (string name in classes) element.AddToClassList(name);
            return element;
        }

        private static Label Words(string text, params string[] classes)
        {
            var label = new Label(PhoneWords.For(text));
            foreach (string name in classes) label.AddToClassList(name);
            return label;
        }

        // Toasts -----------------------------------------------------------------------------------

        private VisualElement contentToastStack;

        // Beside the recipe panel and not over it: Make and Stop after are there.
        private void PlaceContentToasts()
        {
            bool beside = IsCraftingSkill(selected);
            itemToastStack?.EnableInClassList("item-toast-stack--beside", beside && !MessagesInBar);
            if (contentToastStack == null) return;
            contentToastStack.EnableInClassList("content-toast-stack--crafting", beside);
            contentToastStack.EnableInClassList("content-toast-stack--bar", MessagesInBar);
            var host = MessagesInBar ? itemToastStack : boardTabsRoot;
            if (host != null && contentToastStack.parent != host) host.Insert(host == itemToastStack ? 0 : host.childCount, contentToastStack);
        }

        /// <summary>A card that slides in at the right for a few seconds: a pet found, an achievement done.</summary>
        private VisualElement ShowContentToast(Texture2D picture, string title, string text, Action onClick)
        {
            if (boardTabsRoot == null) return null;
            if (contentToastStack?.panel == null)
            {
                contentToastStack = Div("content-toast-stack");
                contentToastStack.pickingMode = PickingMode.Ignore;
            }
            PlaceContentToasts();
            DropNotesOf(title, text); // never the same thing twice at once: the newer one stays
            var toast = Div("content-toast");
            toast.userData = (title, text);
            toast.EnableInClassList("content-toast--framed", !phoneLayout); // a click opens what it tells of, or closes it
            if (picture != null)
            {
                var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("content-toast__icon");
                toast.Add(icon);
            }
            var body = Div("content-toast__body");
            body.Add(Words(title, "content-toast__title"));
            // The bar at the bottom has room for one line under the title, and cuts it at its end. Elsewhere the words wrap by themselves.
            var line = Words(text?.Replace("\n", " "), "content-toast__text");
            line.tooltip = text;
            body.Add(line);
            toast.Add(body);
            toast.RegisterCallback<ClickEvent>(_ => { toast.RemoveFromHierarchy(); onClick?.Invoke(); });
            while (contentToastStack.childCount >= MostMessagesKept) contentToastStack[0].RemoveFromHierarchy();
            contentToastStack.Add(toast);
            toast.schedule.Execute(() => toast.AddToClassList("content-toast--shown")).StartingIn(30);
            toast.schedule.Execute(() => toast.RemoveFromHierarchy()).StartingIn(9000);
            return toast;
        }

        private void DropNotesOf(string title, string text)
        {
            for (int i = (contentToastStack?.childCount ?? 0) - 1; i >= 0; i--)
                if ((title, text).Equals(contentToastStack[i].userData)) contentToastStack.RemoveAt(i);
            heldNews.RemoveAll(card => (title, text).Equals(card.userData));
        }

        private void OpenBoardTab(BoardTab tab)
        {
            ShowQuests();
            SetBoardTab(tab);
        }

        // Daily bounties ---------------------------------------------------------------------------

        private void DrawBounties()
        {
            var bounties = currentSession.Bounties;
            questActBanner.text = "DAILY BOUNTIES";
            questCountLabel.text = $"{bounties.ReadyCount} ready";
            questBoardStatus.text = $"Three small jobs a day, about 20 to 40 minutes each. New ones in {FormatDuration(BountyCalendar.UntilNext(DateTime.Now))}." + (string.IsNullOrEmpty(bounties.LastMessage) ? "" : " " + bounties.LastMessage);
            questList.EnableInClassList("quest-board-list--beside", !phoneLayout);
            var rows = new List<KeptRows.Row>();
            for (int i = 0; i < DailyBounties.Count; i++)
            {
                var bounty = bounties.Today[i];
                int index = i;
                string shape = string.Join(" ", bounty.Claimed, bounty.Done, BountyCalendar.Describe(bounty), bounty.Gold, bounty.RewardItemId, currentSession.Pins.IsPinned(GoalKind.Bounty, index.ToString(), index), phoneLayout);
                rows.Add(new KeptRows.Row($"bounty {index}", shape, () => phoneLayout ? BountyCard(index) : BountyPlace(index)));
            }
            rows.Add(new KeptRows.Row("bonus", $"{bounties.AllClaimed} {bounties.BonusGold}", () => (BountyBonusCard(), null)));
            questCards.Show(questList, rows);
        }

        private (VisualElement, Action) BountyCard(int index)
        {
            var bounties = currentSession.Bounties;
            var bounty = bounties.Today[index];
            var card = Div("quest-card", "bounty-card");
            if (bounty.Claimed) card.AddToClassList("quest-card--complete");
            if (database?.Get(bounty.Kind == BountyKind.Fight ? "melee" : bounty.SkillId)?.Icon is { } picture)
            {
                var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("bounty-card__icon");
                card.Add(icon);
            }
            var body = Div("quest-card__body");
            string kind = bounty.Kind == BountyKind.Fight ? "FIGHT" : bounty.Kind == BountyKind.Gather ? "GATHER" : "CRAFT";
            body.Add(Words(kind, "quest-card__eyebrow"));
            body.Add(Words(BountyCalendar.Describe(bounty), "quest-card__title"));
            body.Add(Words(BountyCalendar.Rule(bounty, database), "quest-card__description"));
            var status = Words("", "quest-card__progress");
            if (bounty.Done) status.AddToClassList("quest-card__progress--complete");
            body.Add(status);
            var bar = Div("quest-card__bar");
            var fill = Div("quest-card__bar-fill");
            bar.Add(fill);
            body.Add(bar);
            body.Add(Words($"REWARD   {bounty.Gold:N0} gold", "quest-card__rewards"));
            if (!bounty.Done) body.Add(GoalPinButton(GoalKind.Bounty, index.ToString(), index));
            var item = string.IsNullOrEmpty(bounty.RewardItemId) ? null : database?.FindItem(bounty.RewardItemId);
            if (item != null)
            {
                var strip = Div("quest-reward-strip");
                var chip = Div("quest-reward-chip");
                if (item.Icon != null)
                {
                    var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("quest-reward-chip__icon");
                    chip.Add(icon);
                }
                chip.Add(Words($"{bounty.RewardItemCount:N0} × {item.DisplayName}", "quest-reward-chip__name"));
                RegisterItemTooltip(chip, item);
                MakeItemLink(chip, item);
                strip.Add(chip);
                body.Add(strip);
            }
            card.Add(body);
            // Claim it, or go where it is done; a claimed one has nothing left to press.
            if (!bounty.Claimed)
            {
                var button = new Button { text = bounty.Done ? "Claim reward" : "Go there" };
                button.AddToClassList("button");
                button.AddToClassList("button--primary");
                button.AddToClassList("quest-card__action");
                button.clicked += () => DoBounty(index);
                card.Add(button);
            }

            void Fill()
            {
                var now = bounties.Today[index];
                status.text = now.Claimed ? "Reward claimed" : now.Done ? "Done! Your reward is ready" : $"{now.Progress:N0} of {now.Goal:N0} done";
                fill.style.width = Length.Percent(100f * Mathf.Clamp01(now.Progress / (float)now.Goal));
            }
            return (card, Fill);
        }

        private void DoBounty(int index)
        {
            var bounty = currentSession.Bounties.Today[index];
            if (bounty.Done) currentSession.Bounties.TryClaim(index);
            else if (database?.Get(bounty.Kind == BountyKind.Fight ? currentSession.CampStyle : bounty.SkillId) is { } skill) Select(skill);
        }

        private VisualElement BountyBonusCard()
        {
            var bounties = currentSession.Bounties;
            var bonus = Div("quest-card", "bounty-bonus");
            if (bounties.AllClaimed) bonus.AddToClassList("quest-card--complete");
            var bonusBody = Div("quest-card__body");
            bonusBody.Add(Words("ALL THREE", "quest-card__eyebrow"));
            bonusBody.Add(Words($"Bonus: {bounties.BonusGold:N0} gold", "quest-card__title"));
            bonusBody.Add(Words(bounties.AllClaimed ? "Bonus paid. See you tomorrow." : "Claim all three bounties of the day to get it.", "quest-card__description"));
            bonus.Add(bonusBody);
            return bonus;
        }
    }
}
