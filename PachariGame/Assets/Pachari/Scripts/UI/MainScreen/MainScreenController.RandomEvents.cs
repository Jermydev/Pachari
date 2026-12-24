using System;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The card of a random event: one quiet line at the bottom of the screen. A click opens it and shows the answers
    /// with what each one gives. It never opens by itself and never stops the work.
    /// </summary>
    public partial class MainScreenController
    {
        private const string EventPictures = "Pachari/Events/";
        private const long EventResultMs = 9000, KeepsakeMs = 20000;

        private VisualElement eventCard, eventCardBody, eventCardChoices, eventCardHead;
        private Image eventCardPicture;
        private Label eventCardTitle, eventCardHint, eventCardStory;
        private Button eventCardClose;
        private RandomEvents boundEvents;
        private bool eventCardOpen, eventCardOnTop;
        private IVisualElementScheduledItem eventResultHide;

        private void SetupRandomEvents(VisualElement root)
        {
            eventCard?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            eventCard = EventBox("event-card");
            eventCard.name = "event-card";
            eventCard.pickingMode = PickingMode.Ignore; // its parts take the clicks; it is not a window that opened
            eventCardHead = EventBox("event-card__head");
            eventCardHead.AddToClassList("clickable");
            eventCardHead.name = "event-card-head";
            eventCardHead.RegisterCallback<ClickEvent>(_ => OpenEventCard(!eventCardOpen));
            eventCardPicture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            eventCardPicture.AddToClassList("event-card__picture");
            var text = EventBox("event-card__text");
            text.pickingMode = PickingMode.Ignore;
            text.Add(eventCardTitle = EventLabel("event-card__title"));
            text.Add(eventCardHint = EventLabel("event-card__hint"));
            eventCardHead.Add(eventCardPicture);
            eventCardHead.Add(text);
            eventCardBody = EventBox("event-card__body");
            eventCardBody.Add(eventCardStory = EventLabel("event-card__story"));
            eventCardBody.Add(eventCardChoices = EventBox("event-card__choices"));
            eventCardClose = new Button(CloseEventCard) { name = "event-card-close", text = "×" };
            eventCardClose.AddToClassList("event-card__close");
            eventCardClose.AddToClassList(UiFeel.TakesAway);
            eventCard.Add(eventCardHead);
            eventCard.Add(eventCardBody);
            eventCard.Add(eventCardClose);
            SetDisplay(eventCard, false);
            mainScreen?.Add(eventCard);

            static VisualElement EventBox(string style) { var box = new VisualElement(); box.AddToClassList(style); return box; }
        }

        private static Label EventLabel(string style)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        private void BindRandomEvents(GameSession session)
        {
            UnbindRandomEvents();
            boundEvents = session.Events;
            boundEvents.Changed += OnRandomEventChanged;
            OnRandomEventChanged();
        }

        private void UnbindRandomEvents()
        {
            if (boundEvents == null) return;
            boundEvents.Changed -= OnRandomEventChanged;
            boundEvents = null;
            HideEventCard();
        }

        private void HideEventCard()
        {
            eventResultHide?.Pause();
            eventResultHide = null;
            eventCardOpen = false;
            eventCard.RemoveFromClassList("event-card--in");
            SetDisplay(eventCard, false);
        }

        private void OnRandomEventChanged()
        {
            var what = boundEvents?.Waiting;
            if (what == null || boundEvents.IsHeld)
            {
                // An answer stays on the card for a moment (ShowEventResult); anything else takes the card away.
                if (eventResultHide == null) HideEventCard();
                return;
            }
            eventResultHide?.Pause();
            eventResultHide = null;
            bool special = boundEvents.HasKeepsake;
            eventCardPicture.image = Resources.Load<Texture2D>(EventPictures + what.Id);
            eventCardPicture.style.backgroundColor = StyleKeyword.Null;
            eventCardTitle.text = what.Title;
            eventCardStory.text = special ? $"{what.Story}\nSomething to keep lies here too. You get it with any answer." : what.Story;
            eventCardClose.tooltip = special ? "Leave it, with what lies here" : "Leave it. You lose nothing.";
            eventCard.EnableInClassList("event-card--special", special);
            SetDisplay(eventCardChoices, true);
            eventCardChoices.Clear();
            for (int i = 0; i < what.Choices.Length; i++)
            {
                int index = i;
                var choice = new Button(() => AnswerEvent(index)) { name = "event-choice-" + i };
                choice.AddToClassList("button");
                choice.AddToClassList("event-card__choice");
                var name = EventLabel("event-card__choice-name");
                name.text = what.Choices[i].Text;
                var gives = EventLabel("event-card__choice-gives");
                gives.text = what.Choices[i].IsRisky
                    ? $"1 time in {100 / RandomEvents.RiskyPercent}: {boundEvents.Prize(i)}. Otherwise nothing"
                    : $"Gives {boundEvents.Prize(i)}";
                gives.EnableInClassList("event-card__choice-gives--risky", what.Choices[i].IsRisky);
                choice.Add(name);
                choice.Add(gives);
                eventCardChoices.Add(choice);
            }
            bool isNew = eventCard.style.display != DisplayStyle.Flex;
            OpenEventCard(false);
            SetDisplay(eventCard, true);
            if (isNew) eventCard.schedule.Execute(() => eventCard.AddToClassList("event-card--in"));
        }

        // Beside a skill there is room at the bottom left. Other screens have buttons there (selling in the bank, the camp chat, leaving the tower),
        // so the card hangs under the header, next to the item pop-ups.
        private void TickRandomEvents()
        {
            if (eventCard == null || eventCard.style.display != DisplayStyle.Flex) return;
            // A window that needs an answer goes over the card, so the card must not peek out above it.
            bool covered = IsShortcutBlocked() || IsShown(merchantModal) || IsShown(skillEquipmentModal) || IsShown(skillMasteryModal)
                || IsRecordsOpen || IsRequestsOpen || IsFriendOpen || IsSearchOpen || IsGearWindowOpen || IsFightWindowOpen || shortcutWindow != null;
            eventCard.style.visibility = covered ? Visibility.Hidden : StyleKeyword.Null;
            bool onTop = (camp != null && camp.Visible) || (towerView != null && towerView.Visible) || town?.Visible == true || bank?.Visible == true
                || questView?.style.display == DisplayStyle.Flex || shopView?.style.display == DisplayStyle.Flex || (itemToastStack != null && itemToastStack.ClassListContains("item-toast-stack--header"));
            // On a fighting page the gear is in that corner.
            eventCard.EnableInClassList("event-card--fight", !onTop && selected != null && IsCombatSkill(selected.Id));
            if (onTop == eventCardOnTop) return;
            eventCardOnTop = onTop;
            eventCard.EnableInClassList("event-card--top", onTop);
        }

        private void OpenEventCard(bool open)
        {
            if (eventResultHide != null) return; // the answer is showing
            eventCardOpen = open;
            SetDisplay(eventCardBody, open);
            eventCard.EnableInClassList("event-card--wide", open);
            eventCardHint.text = open ? "Click here to decide later" : boundEvents?.HasKeepsake == true ? "There is something special here" : "Click to see what it is";
        }

        private void AnswerEvent(int choice)
        {
            var events = boundEvents;
            if (events?.Waiting == null) return;
            string title = events.Waiting.Title;
            // Set first, so the card stays when the event ends.
            eventResultHide = eventCard.schedule.Execute(HideEventCard);
            eventResultHide.ExecuteLater(EventResultMs);
            string result = events.Choose(choice);
            if (result == null) { eventResultHide.Pause(); eventResultHide = null; OnRandomEventChanged(); return; }
            if (events.LastKeepsake is { } keepsake)
            {
                result = $"{result}\n{keepsake.Text}";
                ShowKeepsake(keepsake);
                eventResultHide.ExecuteLater(KeepsakeMs);
            }
            else WantCue(Cue.Claim);
            eventCardStory.text = result;
            eventCardHint.text = "";
            eventCardClose.tooltip = "Close";
            SetDisplay(eventCardChoices, false);
            notifications.AddEvent($"{title}: {result.Replace('\n', ' ')}", DateTime.Now);
        }

        // The find itself takes the place of the event's picture.
        private void ShowKeepsake(Keepsake keepsake)
        {
            eventCardTitle.text = keepsake.Kind switch { KeepsakeKind.StoryPage => "An old story page!", KeepsakeKind.Dye => $"A dye: {keepsake.Dye.Name}!", _ => "A piece of a map!" };
            eventCardPicture.image = keepsake.Kind switch { KeepsakeKind.StoryPage => JournalPicture("story_page"), KeepsakeKind.Dye => null, _ => JournalPicture("map_piece") };
            if (keepsake.Kind == KeepsakeKind.Dye) eventCardPicture.style.backgroundColor = LookArt.Tint(keepsake.Dye); // dyes are shown as their color, as in the Shop
            WantCue(Cue.RareDrop);
        }

        private void CloseEventCard()
        {
            if (eventResultHide != null) HideEventCard();
            else boundEvents?.Leave();
        }
    }
}
