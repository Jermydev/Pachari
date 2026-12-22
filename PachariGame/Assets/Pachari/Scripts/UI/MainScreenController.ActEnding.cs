using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The window for the texts of the story. It shows one leaf at a time, and its button turns to the next one: at the end of an act how it
    /// ended, the pages that belong to that, how the next act begins and the pages after that. What was not read yet comes first, so that the
    /// story never runs backwards. After the last act the last leaf is the end of the whole story, with the Lantern. By the rules of the companion's
    /// window: never over another window, a raid or the tower, and it waits, also until the next start (see QuestJournal.ActNews). After act 1 the
    /// companion's window comes too, one after the other. The Quest Board opens the same window to read how the act of now began, at the first look
    /// by itself, and for a night at the fire or a page about somebody (MainScreenController.FireNight).
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly Color EndingColour = new(1f, .84f, .43f);
        private const float ActLine = 90f, ActScreen = 330f; // how far an arrow and a Page key move the text
        private const string TurnTheLeaf = "Read on";

        /// <summary>One leaf: draws itself with the words for its button, and notes that it was read when it is turned.</summary>
        private sealed class ActLeaf
        {
            public string Close = "Close";
            public Action<string> Draw;
            public Action Turned;
        }

        private readonly Queue<ActLeaf> leaves = new();
        private ActLeaf leaf;
        private VisualElement actEnding;

        private bool IsActEndingOpen => actEnding != null;

        private void SetupActEnding(VisualElement root) => root.schedule.Execute(() => { ShowPrologue(); ShowActEnding(); ShowBeginning(); }).Every(500);

        // The first moment of a new game, before the first tip of the guide.
        private void ShowPrologue()
        {
            if (IsActEndingOpen || currentSession?.Fire is not { PrologueWaits: true } fire || IsPetGiftOpen || MustPetGiftWait) return;
            var scenes = StoryTexts.Prologue.Select((scene, i) => new ActLeaf
            {
                Close = "Begin",
                Draw = button =>
                {
                    var texts = OpenActWindow($"PROLOGUE: {StoryTexts.PrologueTitle.ToUpperInvariant()}", scene.title, null, button);
                    actEnding.AddToClassList("prologue");
                    texts.Add(BookText.Page(scene.text, "act-ending__text"));
                    bool last = i == StoryTexts.Prologue.Length - 1;
                    if (last) texts.Add(Words(StoryTexts.PrologueEnd, "act-ending__text", "prologue__end"));
                    if (last) return; // nothing is left to skip
                    var skip = new Button(SkipPrologue) { text = "Skip", name = "prologue-skip", tooltip = "You can read it later in your journal, under The Main Story" };
                    skip.AddToClassList("prologue__skip");
                    actEnding.Q(className: "act-ending__card").Add(skip);
                },
            }).ToList();
            scenes[^1].Turned = fire.SawPrologue;
            Read(scenes);
        }

        private void SkipPrologue()
        {
            currentSession?.Fire.SawPrologue();
            RemoveActEnding();
        }

        private void ShowActEnding()
        {
            if (IsActEndingOpen || currentSession?.Quests is not { ActNews: > 0 } quests || IsPetGiftOpen || MustPetGiftWait) return;
            if (quests.ActNews == 1 && !currentSession.Companions.FreeGiven) return; // it comes in a moment
            Read(LeavesOfNews(quests));
        }

        // The first look at the Quest Board of a new game.
        private void ShowBeginning()
        {
            if (IsActEndingOpen || !IsAtQuestBoard || currentSession?.Fire is not { BeginningWaits: true } fire || IsPetGiftOpen || MustPetGiftWait) return;
            var beginning = BeginningLeaf(1, "Close");
            beginning.Turned = fire.SawBeginning;
            Read(new[] { beginning });
        }

        private List<ActLeaf> LeavesOfNews(QuestJournal quests)
        {
            var fire = currentSession.Fire;
            int act = quests.ActNews;
            var quest = quests.Definitions.First(q => q.ActNumber == act && q.IsActFinal);
            bool last = quests.Definitions.All(q => q.ActNumber <= act);
            var story = fire.UnreadBeforeEndOf(act).Select(FireLeaf).ToList();
            story.Add(EndLeaf(quest));
            story.AddRange(fire.AtEndOf(act).Where(p => !fire.IsBehind(p)).Select(FireLeaf));
            if (last) story.Add(LastLeaf());
            else
            {
                story.Add(BeginningLeaf(act + 1, "On to the next act"));
                story.AddRange(fire.AtBeginningOf(act + 1).Where(p => !fire.IsBehind(p)).Select(FireLeaf));
            }
            var end = story[^1];
            var turned = end.Turned;
            end.Turned = () => { turned?.Invoke(); currentSession?.Quests.ActSeen(); };
            return story;
        }

        private ActLeaf EndLeaf(QuestDefinition quest) => new()
        {
            Draw = button =>
            {
                var texts = OpenActWindow($"ACT {quest.ActNumber} FINISHED", quest.ActTitle, PictureOfActEnd(quest), button);
                texts.Add(EndingWords(quest, "act-ending__text"));
            },
        };

        private ActLeaf BeginningLeaf(int act, string close) => new()
        {
            Close = close,
            Draw = button =>
            {
                var quest = currentSession.Quests.Definitions.First(q => q.ActNumber == act);
                AddStoryPage(OpenActWindow($"ACT {act}", quest.ActTitle, null, button), "start:" + act, quest.ActOpening, !currentSession.Fire.BeginningWaits,
                    text => StoryWords(text, StoryFaces.OfOpening(act), "act-ending__text"));
            },
        };

        private ActLeaf LastLeaf() => new()
        {
            Close = "Wonderful!",
            Draw = button =>
            {
                OpenActWindow("ALL TWELVE ACTS", "The End of the Story", JournalPicture("journal"), button).Add(LanternLine());
                if (GameSettings.ScreenEffects) actEnding.Q<Fireworks>().Begin(EndingColour, currentSession.Quests.CurrentActNumber);
                SoundEffects.PlayCue(Cue.Legendary);
            },
        };

        /// <summary>From the Quest Board: how the act of now began, and how it ended when the story is over.</summary>
        private void ReadAct()
        {
            if (IsActEndingOpen || currentSession?.Quests is not { } quests) return;
            int act = quests.CurrentActNumber;
            var story = new List<ActLeaf> { BeginningLeaf(act, "Close") };
            if (quests.IsActFinished(act)) story.Add(EndLeaf(quests.Definitions.Last(q => q.ActNumber == act)));
            Read(story);
        }

        private VisualElement EndingWords(QuestDefinition quest, string style) =>
            StoryWords(currentSession.Quests.EndingOf(quest).Replace($"{quest.ActTitle} complete! ", ""), StoryFaces.OfEnding(quest.ActNumber), style);

        // ---- Leaves ----

        private void Read(IEnumerable<ActLeaf> story)
        {
            leaves.Clear();
            foreach (var next in story) leaves.Enqueue(next);
            TurnLeaf();
        }

        private void TurnLeaf()
        {
            actEnding?.RemoveFromHierarchy();
            ForgetFlint();
            leaf = leaves.Dequeue();
            SoundEffects.PlayCue(Cue.Page);
            leaf.Draw(leaves.Count > 0 ? TurnTheLeaf : leaf.Close);
        }

        /// <summary>The empty window: its title above, its button below, and between them the place for the texts, which scrolls when they are longer than the screen.</summary>
        private ScrollView OpenActWindow(string above, string title, Texture2D picture, string button)
        {
            HideEquipmentTooltip();
            hoverBox?.Hide();
            actEnding = Div("modal", "skill-party");
            actEnding.name = "act-ending";
            actEnding.Add(new Fireworks());
            var column = Div("skill-party__column");
            var card = Div("modal__panel", "skill-party__card", "skill-party__card--in", "pet-gift__card", "act-ending__card");
            card.EnableInClassList("act-ending__card--read", picture == null);
            card.Add(Words(above, "pet-gift__eyebrow"));
            card.Add(Words(title, "modal__title", "pet-gift__title"));
            var body = Div("act-ending__body");
            if (picture != null)
            {
                var stage = Div("act-ending__stage");
                var glow = Div("act-ending__glow");
                glow.style.backgroundImage = CombatPanel.Glow();
                stage.Add(glow);
                stage.Add(ContractImage(picture, "act-ending__picture"));
                body.Add(stage);
            }
            var texts = new ScrollView(ScrollViewMode.Vertical) { name = "act-ending-texts" };
            texts.AddToClassList("act-ending__texts");
            body.Add(texts);
            card.Add(body);
            var close = new Button(PressActButton) { text = button, name = "act-ending-close" };
            foreach (string style in new[] { "button", "button--primary", "skill-party__button", "pet-gift__button" }) close.AddToClassList(style);
            card.Add(close);
            column.Add(card);
            actEnding.Add(column);
            uiRoot.Add(actEnding);
            actEnding.BringToFront();
            close.Focus(); // Enter and the controller's button close it too
            ScrollWithKeys(actEnding, texts);
            return texts;
        }

        // The button is the only thing to choose here, so the arrows are free to move the text. A controller does it with its right stick.
        private static void ScrollWithKeys(VisualElement window, ScrollView texts) => window.RegisterCallback<KeyDownEvent>(e =>
        {
            float by = e.keyCode switch { KeyCode.DownArrow => ActLine, KeyCode.UpArrow => -ActLine, KeyCode.PageDown => ActScreen, KeyCode.PageUp => -ActScreen, _ => 0f };
            if (by == 0f) return;
            texts.scrollOffset += new Vector2(0, by);
            Swallow(e);
        }, TrickleDown.TrickleDown);

        // The boss of the last quest. Act 9 ends on a floor of the tower instead.
        private Texture2D PictureOfActEnd(QuestDefinition quest)
        {
            string boss = quest.TargetEnemyId;
            return database.Dungeons.SelectMany(d => d.Waves).FirstOrDefault(w => w.Enemy != null && w.Enemy.Id == boss)?.Enemy.Icon ?? JournalPicture("journal");
        }

        private VisualElement LanternLine()
        {
            var line = Div("act-ending__gift");
            var lantern = database.FindItem(LastAct.LanternId);
            line.Add(ContractImage(ItemImage(lantern), "act-ending__lantern"));
            line.Add(Words($"{lantern.DisplayName} is in your bank. You have finished every quest, and all of Pachari stays open to you.", "act-ending__gift-text"));
            return line;
        }

        /// <summary>The button of the window, and Escape: on to the next leaf, or back to the game after the last one.</summary>
        private void CloseActEnding()
        {
            if (actEnding == null) return;
            if (goOnFromFlint != null) { goOnFromFlint(); return; } // the rest of the page first
            leaf?.Turned?.Invoke();
            if (leaves.Count > 0) { TurnLeaf(); return; }
            RemoveActEnding();
            RefreshFireSign();
            RefreshQuestNavigation();
            if (questView?.style.display == DisplayStyle.Flex) questActRead?.Focus();
        }

        // Another profile, or none: what was not turned yet stays unread.
        private void RemoveActEnding()
        {
            actEnding?.RemoveFromHierarchy();
            actEnding = null;
            ForgetFlint();
            leaf = null;
            leaves.Clear();
        }
    }
}
