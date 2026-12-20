using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The stories tab of the journal: five stories on the left, the pages of the chosen one on the right.</summary>
    public partial class MainScreenController
    {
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
            ShowContentToast(JournalPicture("story_page"), whole ? "A story is whole" : "You found a story page",
                whole ? $"{page.Story.Name}. You may call yourself {page.Story.Title} now." : $"{page.Story.Name}, page {number} of {page.Story.Pages.Count}",
                () => { storyShown = page.Story.Id; ShowJournal(JournalTab.Stories); });
            SoundEffects.PlayCue(Cue.Page);
            OnJournalChanged();
        }

        private void DrawStoriesTab()
        {
            var stories = currentSession.Stories;
            var chosen = Stories.FindStory(storyShown) ?? Stories.All[0];
            var row = Div("stories");
            journalBody.Add(row);

            var list = Div("stories__list");
            row.Add(list);
            foreach (var entry in Stories.All)
            {
                var story = entry;
                var button = new Button(() => { if (storyShown != story.Id) { storyShown = story.Id; storyScroll = Vector2.zero; DrawJournal(); } }) { name = "story-" + story.Id };
                button.AddToClassList("records-row");
                button.AddToClassList("stories__story");
                button.EnableInClassList("stories__story--shown", story == chosen);
                button.Add(Words(story.Name, "stories__name"));
                bool fresh = story.Pages.Any(p => newPages.Contains(p.Id));
                button.Add(Words(stories.IsWhole(story) ? $"Title: {story.Title}" : $"{stories.CountOf(story)} of {story.Pages.Count} pages" + (fresh ? ", new" : ""),
                    fresh ? "stories__count stories__count--new" : "stories__count"));
                list.Add(button);
            }
            list.Add(Words("Pages turn up while you work and fight. All five pages of a story give you a title.", "journal__small"));

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "story-pages", focusable = true };
            scroll.AddToClassList("stories__pages");
            row.Add(scroll);
            var picture = new Image { image = StoryPicture(chosen), scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("stories__picture");
            picture.EnableInClassList("stories__picture--dark", stories.CountOf(chosen) == 0);
            scroll.Add(picture);
            for (int i = 0; i < chosen.Pages.Count; i++)
            {
                var page = chosen.Pages[i];
                bool known = stories.Has(page);
                var sheet = Div("stories__page");
                sheet.EnableInClassList("stories__page--missing", !known);
                sheet.Add(Words($"Page {i + 1}", "stories__number"));
                sheet.Add(Words(known ? page.Text : page.Hint, "stories__text"));
                scroll.Add(sheet);
                newPages.Remove(page.Id);
            }
            scroll.verticalScroller.valueChanged += _ => storyScroll = scroll.scrollOffset;
            var keep = storyScroll;
            scroll.schedule.Execute(() => scroll.scrollOffset = keep);
            // Keyboard and controller players read on with up and down.
            scroll.RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (e.target != scroll || e.direction is not (NavigationMoveEvent.Direction.Up or NavigationMoveEvent.Direction.Down)) return;
                float before = scroll.scrollOffset.y;
                scroll.scrollOffset += new Vector2(0, e.direction == NavigationMoveEvent.Direction.Down ? 120 : -120);
                if (Mathf.Approximately(before, scroll.scrollOffset.y)) return;
                scroll.focusController?.IgnoreEvent(e);
                e.StopPropagation();
            });
        }
    }
}
