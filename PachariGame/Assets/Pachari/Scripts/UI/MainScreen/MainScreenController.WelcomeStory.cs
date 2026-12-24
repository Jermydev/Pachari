using Pachari.Game;
using Pachari.Save;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The top of the welcome back window: the best thing that happened, large and with its picture, the gold, and the short story under it (see WelcomeStory).</summary>
    public partial class MainScreenController
    {
        private const float GoldCountSeconds = 1.4f;

        private bool welcomeJudged = true;

        private void DrawWelcomeStory(OfflineReport report)
        {
            var parent = welcomeBody.parent;
            var box = parent.Q("welcome-story");
            if (box == null)
            {
                box = new VisualElement { name = "welcome-story" };
                box.AddToClassList("welcome-story");
                parent.Insert(parent.IndexOf(welcomeBody), box);
                SetDisplay(welcomeBody, false); // the story says it now
            }
            box.Clear();

            // How the potions do in a dungeon may have to be tried out first: the window is there at once, that part a moment later.
            var back = currentSession.Combat;
            bool fell = report.Fight?.Stop == CombatAwayStop.Defeated;
            welcomeJudged = !fell || IsKnownOr("welcome", () => back.KnowsOnlyWeakPotion, () =>
            {
                if (currentSession?.Combat != back || welcomeModal.style.display == DisplayStyle.None) return;
                DrawWelcomeStory(report);
                FinishWelcome(report);
            });
            var summary = WelcomeSummary.For(report, currentSession.Skills, id => database.FindItem(id));
            var story = WelcomeStory.For(report, summary, new WelcomeStory.Facts
            {
                SkillName = SkillName, GoalText = GoalDoneText, ToolNeeded = report.Action != null ? ToolNeeded(report.Action) : "",
                NoPotions = FallAdvice.NoPotions(currentSession), WeakPotion = fell && welcomeJudged ? back.OnlyWeakPotion : null, KeepsOtherPotions = currentSession.Combat.KeepsOtherPotions, MapWhole = currentSession.Maps.HasMap,
            });
            var top = Div("welcome-headline");
            var picture = new Image { image = PictureOf(story), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("welcome-headline__picture");
            top.Add(picture);
            var words = Div("welcome-headline__words");
            if (story.Above.Length > 0) words.Add(Words(story.Above.ToUpperInvariant(), "welcome-headline__above"));
            var headline = Words(story.Headline, "welcome-headline__title");
            if (story.Item != null) GearLook.MarkName(headline, story.Item);
            words.Add(headline);
            if (summary.Gold > 0) words.Add(GoldThatCounts(summary.Gold));
            top.Add(words);
            box.Add(top);
            box.Add(Words(string.Join(" ", story.Sentences), "welcome-story__text"));
            if (report.Fight is { } fight && ChestButton(fight.Chest, fight.ChestsFound, CloseWelcome) is { } chests) box.Add(chests);

            if (!GameSettings.ScreenEffects) return;
            picture.AddToClassList("welcome-headline__picture--small");
            picture.schedule.Execute(() => picture.RemoveFromClassList("welcome-headline__picture--small")).StartingIn(120);
        }

        /// <summary>"Open 4 Briar Chests", for the chests that runs just brought. Null when none of them can be opened now.</summary>
        private Button ChestButton(Pachari.Items.ItemDefinition chest, long found, System.Action first)
        {
            if (chest == null || currentSession == null || !currentSession.CanOpen(chest.Id)) return null;
            int count = (int)System.Math.Min(found, inventory.Count(chest.Id));
            if (count <= 0) return null;
            var open = new Button { text = $"Open {(count == 1 ? $"the {chest.DisplayName}" : RareMomentWords.Several(chest.DisplayName, count))}", name = "open-run-chests" };
            open.AddToClassList("button");
            open.AddToClassList("open-run-chests");
            open.clicked += () =>
            {
                first?.Invoke();
                if (OpenFromBank(chest.Id, count) is { } opening) bank.TellOpened(opening);
                open.RemoveFromHierarchy();
            };
            return open;
        }

        private Texture2D PictureOf(WelcomeStory story) =>
            story.Item != null ? ItemImage(story.Item)
            : story.PetId != null ? CompanionArt.Icon(CompanionCatalog.Find(story.PetId))
            : story.Journal != null ? JournalPicture(story.Journal)
            : story.SkillId != null ? database.Get(story.SkillId)?.Icon
            : campIcon;

        private static Label GoldThatCounts(long gold)
        {
            var label = Words("", "welcome-headline__gold");
            var counter = new CountUp(label, now => label.text = $"+{now:N0} gold", GoldCountSeconds);
            counter.Set(0, false);
            label.schedule.Execute(() => counter.Set(gold, GameSettings.ScreenEffects)).StartingIn(150);
            return label;
        }
    }
}
