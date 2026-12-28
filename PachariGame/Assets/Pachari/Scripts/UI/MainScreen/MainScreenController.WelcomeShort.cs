using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>The top of the welcome back window: best finds, levels and gold. The full lists sit behind one button, and a second button goes on with what you did.</summary>
    public partial class MainScreenController
    {
        private VisualElement welcomeRest;
        private Button welcomeMore, welcomeGoOn;

        /// <summary>Adds the short part and gives back the box the long lists go in.</summary>
        private VisualElement AddWelcomeSummary(VisualElement details, OfflineReport report)
        {
            var summary = WelcomeSummary.For(report, currentSession.Skills, id => database.FindItem(id));
            if (summary.Finds.Count > 0 || report.PetsFound.Count > 0)
            {
                details.Add(WelcomeLine(summary.Product == null && (summary.HasGold || report.PetsFound.Count > 0) ? "BEST FINDS" : "WHAT YOU GOT", "welcome__heading"));
                var finds = new VisualElement();
                finds.AddToClassList("welcome-finds");
                details.Add(finds);
                foreach (var find in summary.Finds)
                    finds.Add(WelcomeFind(find.Item, find.Item.DisplayName, find.Golden ? $"{find.Item.Rarity}  +{find.Count:N0}" : $"+{find.Count:N0}", find.Golden));
                int friends = summary.Product != null ? 1 : 0; // after what the work was for, before all other finds
                foreach (string id in report.PetsFound)
                    if (CompanionCatalog.Find(id) is { } pet) finds.Insert(friends++, WelcomeFind(null, $"{pet.Name} the {pet.Kind}", "New friend", true, CompanionArt.Icon(pet)));
            }
            // Some of it is not in the bank yet.
            if (WaitingGoods.Text(currentSession, database) is { Length: > 0 } waits)
            {
                var line = WelcomeLine(waits, "welcome__note");
                line.AddToClassList("waiting-goods");
                details.Add(line);
            }
            if (summary.Gains.Count > 0 || summary.Gold > 0)
            {
                var gains = new VisualElement();
                gains.AddToClassList("welcome-gains");
                details.Add(gains);
                foreach (var gain in summary.Gains)
                {
                    var skill = database.Get(gain.SkillId);
                    string name = skill != null ? skill.DisplayName : gain.SkillId;
                    bool up = gain.To > gain.From;
                    gains.Add(WelcomeGain(up ? $"{name} level {gain.From} to {gain.To}" : $"{name} level {gain.To}", $"+{gain.Xp:N0} XP", up));
                    foreach (var building in TownConditions.OpenedBy(currentSession, gain.SkillId, gain.From, gain.To)) gains.Add(WelcomeGain($"You can rebuild the {building.Name}", "Town", true));
                }
                if (summary.Gold > 0) gains.Add(WelcomeGain("Gold", $"+{summary.Gold:N0}", true));
                if (report.ContractsFinished.Count > 0) gains.Add(WelcomeGain("Contract finished", "Paid", true));
                foreach (string grew in report.PetsGrown) gains.Add(WelcomeGain(grew, "", true));
                if (report.StoryPages.Count > 0) gains.Add(WelcomeGain(report.StoryPages.Count == 1 ? "Story page: " + Stories.FindPage(report.StoryPages[0]).Story.Name : "Story pages", $"+{report.StoryPages.Count}", true));
                if (report.MapPieces > 0) gains.Add(WelcomeGain(currentSession.Maps.HasMap ? "Treasure map pieces, a map is whole" : "Treasure map pieces", $"+{report.MapPieces:N0}", true));
                if (report.Fight?.Golden > 0) gains.Add(WelcomeGain("★ Golden enemies beaten", report.Fight.Golden.ToString("N0"), true));
            }

            welcomeMore = new Button(() => ShowWelcomeRest(welcomeRest.style.display == DisplayStyle.None)) { name = "welcome-more" };
            welcomeMore.AddToClassList("button");
            welcomeMore.AddToClassList("welcome-more");
            details.Add(welcomeMore);
            welcomeRest = new VisualElement { name = "welcome-rest" };
            welcomeRest.AddToClassList("welcome-rest");
            details.Add(welcomeRest);
            ShowWelcomeRest(false);
            return welcomeRest;
        }

        private void ShowWelcomeRest(bool shown)
        {
            welcomeRest.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            welcomeMore.text = shown ? "Show less" : "Show the whole list";
            if (!shown) return;
            // The lists open below the button, maybe out of view: bring the button up to the top.
            var (list, button) = (welcomeMore.GetFirstAncestorOfType<ScrollView>(), welcomeMore);
            OnceLaidOut(list, () => list.scrollOffset = new Vector2(0, button.layout.y - 6), 40);
        }

        private VisualElement WelcomeFind(ItemDefinition item, string name, string count, bool golden, Texture2D picture = null)
        {
            var card = new VisualElement();
            card.AddToClassList("welcome-find");
            card.EnableInClassList("welcome-find--gold", golden);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("welcome-find__icon");
            picture ??= item?.Icon;
            if (picture != null) icon.style.backgroundImage = new StyleBackground(picture);
            else icon.style.display = DisplayStyle.None;
            card.Add(icon);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("welcome-find__words");
            words.Add(WelcomeLine(name, "welcome-find__name"));
            words.Add(WelcomeLine(count, "welcome-find__count"));
            card.Add(words);
            if (item != null) RegisterItemTooltip(card, item);
            GearLook.Mark(card, item);
            return card;
        }

        private static VisualElement WelcomeGain(string name, string amount, bool bright)
        {
            var row = new VisualElement();
            row.AddToClassList("welcome-gain");
            row.EnableInClassList("welcome-gain--up", bright);
            row.Add(WelcomeLine(name, "welcome-gain__name"));
            row.Add(WelcomeLine(amount, "welcome-gain__amount"));
            return row;
        }

        // Called when the lists are filled: nothing to unfold means no button, and the second button gets its name.
        private void FinishWelcome(OfflineReport report)
        {
            welcomeMore.style.display = welcomeRest.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var close = welcomeModal.Q<Button>("welcome-close");
            if (welcomeGoOn == null)
            {
                var row = new VisualElement();
                row.AddToClassList("welcome-buttons");
                close.parent.Add(row);
                row.Add(close);
                welcomeGoOn = new Button(() => welcomeGoesOn?.Invoke()) { name = "welcome-go-on" };
                welcomeGoOn.AddToClassList("button");
                welcomeGoOn.AddToClassList("button--primary");
                row.Add(welcomeGoOn);
                close.RemoveFromClassList("button--primary");
                // The window closes on any click outside: not on one inside it.
                welcomeModal.Q(className: "modal__panel").AddToClassList("welcome-panel");
                welcomeModal.Q(className: "modal__panel").RegisterCallback<ClickEvent>(e => e.StopPropagation());
            }
            close.text = "Close";
            var (text, go) = WayOn(report);
            welcomeGoOn.text = text;
            welcomeGoesOn = () => { CloseWelcome(); go(); };
        }

        private System.Action welcomeGoesOn;

        /// <summary>The best fight the player can hold now, started with one click; the fight page alone when there is none.</summary>
        private (string text, System.Action go) InsteadOf(string style)
        {
            var (area, enemy) = combat.BestHeldFight(style);
            if (enemy == null) return ("Choose a fight", () => ShowFightingPage(style));
            return ($"Fight {ItemCatalog.InText(enemy.DisplayName)}", () => { combat.StartAreaCombat(area, enemy, style); ShowFightingPage(style); });
        }

        /// <summary>What the second button does: back to the same work, or to what stopped it.</summary>
        private (string text, System.Action go) WayOn(OfflineReport report)
        {
            bool full = report.StopReason == OfflineStopReason.BankFull || report.Fight?.Stop == CombatAwayStop.BankFull;
            if (full) return ("Make room in the bank", ShowBank);
            if (report.StoppedFight is { } stopped) return InsteadOf(stopped.Style);
            if (report.Fight?.Stop == CombatAwayStop.Defeated && combat.CanBeCrushedInLastFight) return InsteadOf(report.Fight.Style);
            if ((report.StopReason == OfflineStopReason.GoalReached || report.Fight?.Stop == CombatAwayStop.GoalReached) && NextSteps.For(currentSession, database) is { Count: > 0 } ideas)
                return ($"Next: {ideas[0].Title}", () => OpenFound(ideas[0].Link));
            if (report.Fight?.Stop == CombatAwayStop.Defeated && combat.KeepsOtherPotions) return ("Choose a fight", () => ShowFightingPage(report.Fight.Style)); // the potion slot is there
            // Straight back into the same fight without a potion, or with one that is too weak, would end the same way.
            if (report.Fight?.Stop == CombatAwayStop.Defeated && FallAdvice.NeedsPotions(currentSession, welcomeJudged)) return ("Get potions", OpenPotionShop);
            if (report.Fight?.Stop == CombatAwayStop.Defeated) return ("Fight on", () => { TakeStrongPotions(); ShowFightingPage(); });
            if (report.Fight != null) return (report.Fight.Stop == CombatAwayStop.StillFighting ? "Watch the fight" : "Fight on", ShowFightingPage);
            if (report.Action != null)
            {
                var action = report.Action;
                if (report.StopReason == OfflineStopReason.OutOfMaterials && report.MissingItem != null)
                    return ($"Get more {report.MissingItem.DisplayName}", () => { if (!GatherFor(report.MissingItem, action)) ShowItemInfo(report.MissingItem); });
                return ($"Go on with {action.Skill.DisplayName}", () => OpenRecipe(new SearchEntry { Group = SearchGroup.Recipes, Id = action.Id, Name = action.DisplayName, Extra = action.Skill.Id }));
            }
            var next = NextSteps.For(currentSession, database)[0];
            return (next.Title, () => FollowNextStep(next));
        }
    }
}
