using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>the stories tab of the journal: the main story and five others on the left, the pages of the chosen one on the right.</summary>
    public partial class MainScreenController
    {
        private const string MainStory = "main-story";
        private string storyShown = Stories.All[0].Id;
        private readonly HashSet<string> newPages = new(StringComparer.Ordinal);
        private Vector2 storyScroll;
        private int storyAct; // the act on show; 0 for the one of now

        private static Texture2D StoryPicture(Story story) => Resources.Load<Texture2D>("Pachari/Stories/" + story.Id);

        private void OnStoryPage(StoryPage page)
        {
            var stories = currentSession.Stories;
            int number = page.Story.Pages.ToList().IndexOf(page) + 1;
            bool whole = stories.IsWhole(page.Story);
            newPages.Add(page.Id);
            notifications.AddEvent($"Found a story page: {page.Story.Name}, page {number}", DateTime.Now);
            if (diggingTreasure && !whole) { OnJournalChanged(); return; } // the chest window says it
            Action open = () => { storyShown = page.Story.Id; ShowJournal(JournalTab.Stories); };
            if (!RareMomentWords.IsLarge(whole || stories.FoundCount == 1, IsFightPage || phoneLayout))
            {
                SoundEffects.PlayCue(Cue.Page);
                ShowGoldNote(JournalPicture("story_page"), "You found a story page", $"{page.Story.Name}, page {number} of {page.Story.Pages.Count}", open);
                OnJournalChanged();
                return;
            }
            TellRareMoment(new RareMoment
            {
                Picture = JournalPicture("story_page"), Above = whole ? "A story is whole" : "Your journal", Title = whole ? page.Story.Name : "You found a story page",
                Text = whole ? $"You may call yourself {page.Story.Title} now." : $"{page.Story.Name}, page {number} of {page.Story.Pages.Count}",
                Sound = Cue.Page, Seconds = whole ? 5f : 3.5f, Open = open,
            });
            OnJournalChanged();
        }

        private void DrawStoriesTab()
        {
            var stories = currentSession.Stories;
            bool main = StorySwitch.IsOn && storyShown == MainStory;
            var chosen = main ? null : Stories.FindStory(storyShown) ?? Stories.All[0];
            var row = Div("stories");
            journalBody.Add(row);

            var list = Div("stories__list");
            row.Add(list);
            if (StorySwitch.IsOn) list.Add(StoryButton(MainStory, main, "The Main Story", $"Act {currentSession.Quests.CurrentActNumber}, {QuestBoardWords.CountText(currentSession.Quests, currentSession.Quests.CurrentActNumber)}", false));
            foreach (var entry in Stories.All)
            {
                var story = entry;
                bool fresh = story.Pages.Any(p => newPages.Contains(p.Id));
                list.Add(StoryButton(story.Id, story == chosen, story.Name, stories.IsWhole(story) ? $"Title: {story.Title}" : $"{stories.CountOf(story)} of {story.Pages.Count} pages" + (fresh ? ", new" : ""), fresh));
            }
            list.Add(Words("Pages turn up while you work and fight. All five pages of a story give you a title.", "journal__small"));

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "story-pages" };
            scroll.AddToClassList("stories__pages");
            row.Add(scroll);
            if (main)
            {
                AddMainStory(scroll);
                scroll.verticalScroller.valueChanged += _ => ReadPagesInView(scroll);
                scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => ReadPagesInView(scroll));
            }
            else AddPages(scroll, chosen);
            KeepScroll(scroll, storyScroll, at => storyScroll = at);
        }

        private Button StoryButton(string id, bool shown, string name, string text, bool fresh)
        {
            var button = new Button(() => { if (storyShown != id) { storyShown = id; storyScroll = Vector2.zero; DrawJournal(); } }) { name = "story-" + id };
            button.AddToClassList("records-row");
            button.AddToClassList("stories__story");
            button.EnableInClassList("stories__story--shown", shown);
            button.Add(Words(name, "stories__name"));
            var count = Words(text, "stories__count");
            count.EnableInClassList("stories__count--new", fresh);
            button.Add(count);
            return button;
        }

        // All that was told so far, to read again, one act at a time: the whole story is as long as a short book.
        private void AddMainStory(ScrollView scroll)
        {
            var quests = currentSession.Quests;
            int newest = quests.CurrentActNumber, shown = storyAct is > 0 && storyAct <= newest ? storyAct : newest;
            var acts = Div("stories__acts");
            for (int act = 1; act <= newest; act++) acts.Add(ActButton(act, $"{act}", act == shown));
            scroll.Add(acts);
            scroll.Add(ActSheet(shown));
            if (shown == newest) return;
            var next = ActButton(shown + 1, $"On to act {shown + 1}", false);
            next.name = "story-next-act";
            next.AddToClassList("stories__next-act");
            scroll.Add(next);
        }

        private Button ActButton(int act, string text, bool shown)
        {
            var button = new Button(() => { storyAct = act; storyScroll = Vector2.zero; DrawJournal(); }) { text = text, name = "story-act-" + act, tooltip = $"Read act {act} again" };
            button.AddToClassList("button");
            button.EnableInClassList("stories__act-shown", shown);
            return button;
        }

        private static void AddPrologue(VisualElement sheet)
        {
            var prologue = Div("stories__prologue");
            prologue.name = "prologue";
            prologue.Add(Words($"Prologue: {StoryTexts.PrologueTitle}", "stories__act"));
            foreach (var (title, text) in StoryTexts.Prologue)
            {
                prologue.Add(Words(title, "stories__number"));
                prologue.Add(BookText.Page(text, "stories__text"));
            }
            prologue.Add(Words(StoryTexts.PrologueEnd, "stories__text"));
            sheet.Add(prologue);
        }

        // How the act began, the quests that are done, the pages between them, and how it ended.
        private VisualElement ActSheet(int act)
        {
            var quests = currentSession.Quests;
            var fire = currentSession.Fire;
            var all = quests.Definitions.Where(q => q.ActNumber == act).ToList();
            var pages = fire.All.Where(s => s.Act == act && fire.HasCome(s)).ToList();
            var sheet = Div("stories__page");
            sheet.name = "act-" + act;
            void Add(IEnumerable<FireScene> some) { foreach (var page in some.ToList()) { AddFire(sheet, page); pages.Remove(page); } }

            if (act == 1) AddPrologue(sheet);
            sheet.Add(Words(QuestBoardWords.ActName(quests, act), "stories__act"));
            sheet.Add(ActProgress(act));
            sheet.Add(StoryWords(all[0].ActOpening, StoryFace(StoryFaces.OfOpening(act), true, StoryFaces.LookAtOpening(act)), "stories__text"));
            Add(pages.Where(p => p.IsAtBeginning));
            foreach (var quest in all.Where(q => quests.GetProgress(q.Id)?.claimed == true))
            {
                sheet.Add(Words(quest.Title, "stories__number"));
                sheet.Add(StoryWords(quest.Description, QuestFace(quest, small: true), "stories__text"));
                Add(pages.Where(p => p.AfterQuestId == quest.Id && !p.IsAtEnd));
            }
            Add(pages.Where(p => !p.IsAtEnd)); // an older save has gone past its quest
            if (!quests.IsActFinished(act)) return sheet;
            sheet.Add(Words($"How act {act} ended", "stories__number"));
            sheet.Add(EndingWords(all[^1], "stories__text"));
            Add(pages);
            return sheet;
        }

        private const string PageRests = "You found this page. Its text is being rewritten and comes back later.";

        private void AddPages(ScrollView scroll, Story chosen)
        {
            var stories = currentSession.Stories;
            var picture = new Image { image = StoryPicture(chosen), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("stories__picture");
            picture.EnableInClassList("stories__picture--dark", stories.CountOf(chosen) == 0);
            if (StorySwitch.IsOn) scroll.Add(picture);
            for (int i = 0; i < chosen.Pages.Count; i++)
            {
                var page = chosen.Pages[i];
                bool known = stories.Has(page);
                // A button, so that the arrow keys and a controller can go from page to page. A missing one leads to where it lies.
                var sheet = new Button(() => { if (known) return; CloseFightWindow(); OpenFound(Stories.PlaceOf(page)); }) { name = "page-" + page.Id };
                sheet.AddToClassList("stories__page");
                sheet.EnableInClassList("stories__page--missing", !known);
                if (!known) sheet.tooltip = "Go there";
                sheet.Add(Words($"Page {i + 1}", "stories__number"));
                sheet.Add(Words(!known ? page.Hint : StorySwitch.IsOn ? page.Text : PageRests, "stories__text"));
                if (known && SecretRecipes.All.FirstOrDefault(r => r.Source == SecretSource.Story && r.Target == page.Id) is { } recipe && database.FindAction(recipe.Id) is { } action)
                    sheet.Add(Words($"On the back: how to make {action.Item.DisplayName} ({action.Skill.DisplayName} level {action.RequiredLevel}).", "stories__recipe"));
                scroll.Add(sheet);
                newPages.Remove(page.Id);
            }
        }
    }
}
