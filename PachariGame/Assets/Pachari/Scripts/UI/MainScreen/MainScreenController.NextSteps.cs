using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Small pointers to the next thing worth doing: the next piece of fighting gear, what to do after falling, the skill
    /// level the next quest waits for, and good uses for the gold a player has. Each one opens the page it talks about.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement nextGearBox;
        private Label nextGearTitle, nextGearText, deathAdvice;
        private Button nextGearButton, nextGearPotions, deathShow;
        private GearPiece nextGear, fallGear;
        private int nextGearCount, fallGearCount; // so many better pieces lie in the bank
        private Label shopRowCount;

        private void SetUpNextSteps(VisualElement root)
        {
            // Under the slots of the worn gear.
            if (root.Q("combat-equipment-slots") is { } slots)
            {
                nextGearBox?.RemoveFromHierarchy();
                nextGearBox = Div("next-gear");
                nextGearTitle = Words("", "next-gear__title");
                nextGearText = Words("", "next-gear__text");
                var buttons = Div("next-gear__buttons");
                nextGearButton = SmallButton("", () => FollowGear(nextGear, nextGearCount));
                nextGearPotions = SmallButton("Buy potions", OpenPotionShop);
                buttons.Add(nextGearButton);
                buttons.Add(nextGearPotions);
                nextGearPicture = ItemChip.Picture(null);
                nextGearBox.Add(NextGearHead(nextGearPicture, nextGearTitle, () => nextGearCount > 1 ? null : nextGear?.Next));
                nextGearBox.Add(nextGearText);
                nextGearBox.Add(buttons);
                slots.parent.Insert(slots.parent.IndexOf(slots) + 1, nextGearBox);
                nextGearBox.schedule.Execute(RefreshNextGear).Every(1000);
            }
            if (root.Q("death-close") is { } close)
            {
                deathAdvice?.RemoveFromHierarchy();
                deathShow?.RemoveFromHierarchy();
                deathAdvice = Words("", "modal__body", "death-advice");
                deathShow = new Button(FollowFallAdvice);
                deathShow.AddToClassList("button");
                deathShow.AddToClassList("modal__button");
                deathShow.AddToClassList("death-show");
                // The screen can be set up again on the same root: the row of buttons is there then.
                var buttons = close.parent.ClassListContains("death-buttons") ? close.parent : Div("death-buttons");
                if (buttons.parent == null) close.parent.Add(buttons);
                buttons.parent.Insert(buttons.parent.IndexOf(buttons), deathAdvice);
                buttons.Add(deathShow);
                buttons.Add(close);
            }
            root.schedule.Execute(RefreshNextStepNotes).Every(3000);
        }

        // The better piece with its picture, in the fighting gear and in the gear for work.
        private Image nextGearPicture;
        private static VisualElement NextGearHead(Image picture, Label title, Func<ItemDefinition> piece)
        {
            var head = Div("next-gear__head");
            picture.RemoveFromClassList("item-chip__picture--gold");
            head.Add(picture);
            head.Add(title);
            ItemHover.MarkRow(head, piece, picture, title);
            return head;
        }

        private static Button SmallButton(string text, Action click)
        {
            var button = new Button(click) { text = text };
            button.AddToClassList("button");
            button.AddToClassList("next-gear__button");
            return button;
        }

        private void BindNextSteps(GameSession session)
        {
            session.Quests.Began += OnQuestBegan;
            session.Combat.Died += ShowFallAdvice;
            RefreshNextGear();
            RefreshNextStepNotes();
        }

        private void UnbindNextSteps()
        {
            if (currentSession == null) return;
            currentSession.Quests.Began -= OnQuestBegan;
            currentSession.Combat.Died -= ShowFallAdvice;
        }

        private void OnQuestBegan(IReadOnlyList<QuestDefinition> quests) =>
            ShowNotice(quests.Count == 1 ? $"New quest: {quests[0].Title}. Look on the Quest Board." : $"{quests.Count} new quests. Look on the Quest Board.");

        // ---- Fighting gear ----

        private string ShownStyle => selected != null && RaidFighter.Styles.Contains(selected.Id) ? selected.Id : "melee";

        private void RefreshNextGear()
        {
            if (nextGearBox == null || currentSession == null || selected == null || !IsCombatSkill(selected.Id)) return;
            nextGear = NextGearFor(ShownStyle, out nextGearCount);
            bool potions = FallAdvice.NoPotions(currentSession), kept = potions && currentSession.Combat.KeepsOtherPotions;
            bool shown = nextGear != null || potions;
            // On a computer the empty slot itself says "No potion". The box only comes when it has something to do.
            SetDisplay(nextGearBox, shown && (phoneLayout || nextGear != null || !kept));
            if (nextGearBox.parent.Q(className: "combat-panel-caption") is { } caption) SetDisplay(caption, !shown);
            if (!shown) return;
            // One button: the slots under the box need the room, and pieces of one set belong on together.
            nextGearTitle.text = nextGear == null ? kept ? "No health potion ready" : "No health potions left" : nextGearCount > 1 ? $"Better: {nextGearCount} pieces in your bank" : $"Better: {nextGear.Next.DisplayName}";
            nextGearPicture.image = ItemImage(nextGearCount > 1 ? null : nextGear?.Next);
            nextGearPicture.EnableInClassList("item-chip__picture--none", nextGearPicture.image == null);
            nextGearText.text = nextGear == null ? "Whenever your health gets low, you drink the potion in its slot." : nextGearCount > 1 ? "They are better than what you wear." : nextGear.Text;
            nextGearBox.tooltip = nextGearText.resolvedStyle.display == DisplayStyle.None ? nextGearText.text : ""; // a low window has no room for the words
            SetDisplay(nextGearButton, nextGear != null);
            if (nextGear != null) nextGearButton.text = ButtonFor(nextGear, nextGearCount);
            SetDisplay(nextGearPotions, potions && !kept); // with some in the bank the slot above this box helps, and not the Shop
        }

        private GearPiece NextGearFor(string style, out int inBank)
        {
            var path = GearPath.For(currentSession, database, style);
            inBank = path.Count(p => p.Step == GearStep.Wear);
            return GearPath.Next(path);
        }

        private string ButtonFor(GearPiece piece, int inBank) => piece.Step == GearStep.Wear ? inBank > 1 ? "Put on all better gear" : "Put it on"
            : PlaceOfMissing(piece) != null ? $"Get {piece.Missing.DisplayName}" : $"Go to {piece.Recipe.Skill.DisplayName}";

        // Where the material that is missing comes from, when the player can go there now.
        private ItemPlace PlaceOfMissing(GearPiece piece) =>
            piece.Missing != null && ItemPlaces.Find(currentSession, database, piece.Missing.Id) is { Open: true } place ? place : null;

        private void FollowGear(GearPiece piece, int inBank)
        {
            if (piece == null || currentSession == null) return;
            HideEquipmentTooltip();
            if (piece.Step == GearStep.Wear && inBank > 1) ShowBetterGear(database.Get(ShownStyle));
            else if (piece.Step == GearStep.Wear)
            {
                if (!currentSession.Combat.TryEquipItem(ShownStyle, piece.Slot, piece.Next)) ShowNotice(currentSession.Combat.LastMessage);
                RefreshNextGear();
            }
            else if (piece.Step == GearStep.Level) Select(piece.Recipe.Skill);
            else if (PlaceOfMissing(piece) is { } place) OpenFound(place.Link);
            else OpenFound(new SearchEntry { Group = SearchGroup.Recipes, Id = piece.Recipe.Id, Extra = piece.Recipe.Skill.Id, Name = piece.Recipe.DisplayName });
        }

        private void OpenPotionShop() => OpenFound(new SearchEntry { Group = SearchGroup.Shop, Extra = ShopCatalog.PotionsCategory, Name = "" });

        // ---- After a fall ----

        private void ShowFallAdvice(long lost, string style)
        {
            if (deathAdvice == null || currentSession == null) return;
            // After a dungeon the potions may have to be tried out first: that line comes a moment later.
            var fallen = currentSession.Combat;
            bool judged = IsKnownOr("fall", () => !fallen.IsDead || fallen.KnowsOnlyWeakPotion && fallen.KnowsLastFightsArmour, () => { if (currentSession?.Combat == fallen && fallen.IsDead) ShowFallAdvice(lost, style); });
            var lines = FallAdvice.For(currentSession, database, style, fallen.CurrentEnemy, judged);
            deathAdvice.text = string.Join("\n", lines);
            SetDisplay(deathAdvice, lines.Count > 0);
            var path = GearPath.For(currentSession, database, style);
            fallGearCount = path.Count(p => p.Step == GearStep.Wear);
            fallGear = lines.Count == 0 ? null : FallAdvice.Gear(path, currentSession, judged);
            bool potions = fallGear == null && lines.Count > 0 && FallAdvice.NeedsPotions(currentSession, judged) && !fallen.KeepsOtherPotions;
            SetDisplay(deathShow, fallGear != null || potions);
            deathShow.text = fallGear != null ? ButtonFor(fallGear, fallGearCount) : "Buy potions";
        }

        private void FollowFallAdvice()
        {
            if (currentSession == null) return;
            var piece = fallGear;
            currentSession.Combat.Respawn();
            SetDisplay(uiRoot.Q("death-modal"), false);
            if (piece != null) FollowGear(piece, fallGearCount); else OpenPotionShop();
        }

        // ---- The next quest ----

        /// <summary>"Go to Cooking" on a quest that only waits for a level, "Go there" when fights bring it; null for any other quest.</summary>
        private (string text, string tip, Action act)? QuestLevelStep(QuestDefinition quest)
        {
            if (currentSession.Quests.WaitingFor(quest) is not { } need || database.Get(need.skillId) is not { } skill) return null;
            var fight = NextSteps.WayToFight(currentSession, database, need.skillId, need.level);
            if (fight is { } way) return ("Go there", $"{way.text} for {skill.DisplayName} level {need.level}", () => OpenFound(way.link));
            return ($"Go to {skill.DisplayName}", "", () => Select(skill));
        }

        private string QuestLockText(QuestDefinition quest)
        {
            string reason = $"LOCKED  ·  {currentSession.Quests.UnlockReason(quest)}";
            return currentSession.Quests.WaitingFor(quest) is { } need ? $"{reason}. You are level {currentSession.Skills.GetLevel(need.skillId)}" : reason;
        }

        /// <summary>
        /// "About 10 minutes in Goblin Forest, and this quest begins." A fighting level looks like a wall to somebody who only
        /// gathers and makes things, so the card says how little it is. Null for any other quest.
        /// </summary>
        private string QuestWayLine(QuestDefinition quest) =>
            currentSession.Quests.WaitingFor(quest) is { } need && NextSteps.WayToFight(currentSession, database, need.skillId, need.level) is { } way
                ? $"{way.text}, and this quest begins." : null;

        /// <summary>The line in the goal box for the quest chain while it waits for a level; null when it does not.</summary>
        private VisualElement NextQuestRow()
        {
            var quests = currentSession.Quests;
            if (quests.WaitingForLevel is not { } quest || quests.WaitingFor(quest) is not { } need || database.Get(need.skillId) is not { } skill) return null;
            var row = Div("goal-box__row", "goal-box__row--quest");
            row.Add(Words($"Next quest: {skill.DisplayName} {need.level}", "goal-box__title"));
            row.Add(Words($"level {currentSession.Skills.GetLevel(skill.Id)}", "goal-box__eta"));
            var fight = NextSteps.WayToFight(currentSession, database, need.skillId, need.level);
            row.tooltip = $"{quest.Title}\nNeeds {skill.DisplayName} level {need.level}. {(fight is { } way ? way.text + ". " : "")}Click to go there.";
            row.RegisterCallback<ClickEvent>(_ => { if (fight != null) OpenFound(fight.Value.link); else Select(skill); });
            return row;
        }

        private string NextQuestKey() => currentSession?.Quests.WaitingForLevel is { } quest && currentSession.Quests.WaitingFor(quest) is { } need
            ? $"{quest.Id} {currentSession.Skills.GetLevel(need.skillId)}" : "";

        // ---- Gold ----

        private void RefreshNextStepNotes()
        {
            if (currentSession == null) return;
            if (shopRowCount != null)
            {
                if (IsShown(shopView)) currentSession.LookAtShop();
                int news = currentSession.ShopNews;
                string count = news > 9 ? "9+" : news > 0 ? $"{news}" : "";
                SetNavCount(shopRowCount, count, news > 0 ? $"Shop\n{count} new {(news == 1 ? "upgrade" : "upgrades")} you can buy for skills you train" : "Shop", true);
            }
            RefreshQuestNavigation();
        }

        private static string GoldUsesKey(IEnumerable<GoldUse> uses) => string.Join("|", uses.Select(u => u.Title));

        private void AddGoldUses()
        {
            var uses = GoldUses.For(currentSession, database);
            if (uses.Count == 0) return;
            var box = Div("gold-uses");
            box.Add(Words("GOOD USES FOR YOUR GOLD", "gold-uses__heading"));
            foreach (var use in uses)
            {
                var row = Div("gold-uses__row");
                var body = Div("gold-uses__body");
                body.Add(Words(use.Title, "gold-uses__title"));
                body.Add(Words(use.Detail, "gold-uses__detail"));
                row.Add(body);
                var button = new Button(() => { if (use.Buy != null) BuyToolUpgrade(use.Buy); else OpenFound(use.Link); }) { text = use.Button };
                button.AddToClassList("button");
                if (use.Buy != null) button.AddToClassList("button--primary");
                button.AddToClassList("gold-uses__button");
                row.Add(button);
                box.Add(row);
            }
            shopList.Add(box);
        }

        /// <summary>Where a missing material comes from, as a small button that goes there; null when nothing is known.</summary>
        private Button PlaceButton(string itemId)
        {
            if (ItemPlaces.Find(currentSession, database, itemId) is not { } place) return null;
            var button = new Button(() => OpenFound(place.Link)) { text = $"Find it: {place.Text}" };
            button.AddToClassList("button");
            button.AddToClassList("upgrade-row__place");
            return button;
        }
    }
}
