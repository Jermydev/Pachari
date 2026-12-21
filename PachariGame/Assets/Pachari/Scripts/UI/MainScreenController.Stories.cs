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
            bool main = storyShown == MainStory;
            var chosen = main ? null : Stories.FindStory(storyShown) ?? Stories.All[0];
            var row = Div("stories");
            journalBody.Add(row);

            var list = Div("stories__list");
            row.Add(list);
            list.Add(StoryButton(MainStory, main, "The Main Story", $"Act {currentSession.Quests.CurrentActNumber}", false));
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
            if (main) AddMainStory(scroll);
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

        // All that was told so far, to read again: how each act began, the quests that are done, its night at the fire and how it ended.
        private void AddMainStory(ScrollView scroll)
        {
            var quests = currentSession.Quests;
            foreach (var act in quests.Definitions.GroupBy(q => q.ActNumber).Where(a => a.Key <= quests.CurrentActNumber))
            {
                var sheet = Div("stories__page");
                sheet.name = "act-" + act.Key;
                sheet.Add(Words($"Act {act.Key}: {act.First().ActTitle}", "stories__act"));
                sheet.Add(StoryWords(act.First().ActOpening, StoryFaces.OfOpening(act.Key), "stories__text"));
                var nights = currentSession.Fire.All.Where(s => s.Act == act.Key && currentSession.Fire.HasCome(s)).ToList();
                foreach (var quest in act.Where(q => quests.GetProgress(q.Id)?.claimed == true))
                {
                    sheet.Add(Words(quest.Title, "stories__number"));
                    sheet.Add(StoryWords(quest.Description, StoryFaces.Of(quest.Id), "stories__text", StoryFaces.WearsHelmet(quest)));
                    foreach (var scene in nights.Where(s => s.AfterQuestId == quest.Id).ToList()) { AddFire(sheet, scene); nights.Remove(scene); }
                }
                foreach (var scene in nights) AddFire(sheet, scene); // an older save has gone past its quest
                if (quests.IsActFinished(act.Key))
                {
                    sheet.Add(Words($"How Act {act.Key} ended", "stories__number"));
                    sheet.Add(EndingWords(act.Last(), "stories__text"));
                }
                scroll.Add(sheet);
            }
        }

        private void AddPages(ScrollView scroll, Story chosen)
        {
            var stories = currentSession.Stories;
            var picture = new Image { image = StoryPicture(chosen), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("stories__picture");
            picture.EnableInClassList("stories__picture--dark", stories.CountOf(chosen) == 0);
            scroll.Add(picture);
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
                sheet.Add(Words(known ? page.Text : page.Hint, "stories__text"));
                if (known && SecretRecipes.All.FirstOrDefault(r => r.Source == SecretSource.Story && r.Target == page.Id) is { } recipe && database.FindAction(recipe.Id) is { } action)
                    sheet.Add(Words($"On the back: how to make {action.Item.DisplayName} ({action.Skill.DisplayName} level {action.RequiredLevel}).", "stories__recipe"));
                scroll.Add(sheet);
                newPages.Remove(page.Id);
            }
        }
    }
}
