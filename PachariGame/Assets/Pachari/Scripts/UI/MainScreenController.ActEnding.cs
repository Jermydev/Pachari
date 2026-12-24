using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The window for the texts of the story. It shows one leaf at a time, and its button turns to the next one: at the end of an act how it
    /// ended, the pages that belong to that, how the next act begins and the pages after that. Only the last act waits on the board until it is opened. What was not read yet comes first, so that the
    /// story never runs backwards. After the last act the last leaf is the end of the whole story, with the Lantern. By the rules of the companion's
    /// window: never over another window, a raid or the tower, and it waits, also until the next start (see QuestJournal.ActNews). After act 1 the
    /// companion's window follows when all of it is read. The Quest Board opens the same window to read how the act of now began, at the first look
    /// by itself, and for a night at the fire or a page about somebody (MainScreenController.FireNight).
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly Color EndingColour = new(1f, .84f, .43f);
        private const float ActLine = 90f, ActScreen = 330f; // how far an arrow and a Page key move the text
        private const string TurnTheLeaf = "Read on";
        private const float ActPart = .85f, ActEndNear = 12f, ActTurn = 350f; // the button moves the text by this part of the window, in milliseconds
        private const float PageLeast = .55f, PageRoom = 0f, MostEndRoom = 60f; // a page begins at a paragraph if that is not much shorter, and so far above its first line
        private const float AfterSpace = .15f; // the space bar can also reach the button as a click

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
        private string actLastWord; // what the button says when the end of the text is on the screen
        private float? actScrollsTo;
        private bool actSpaceHeld;
        private float actSpaceAt = float.MinValue;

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
            if (!StorySwitch.IsOn) return LeavesWithoutStory(quest, last);
            var story = fire.UnreadBeforeEndOf(act).Select(FireLeaf).ToList();
            story.Add(EndLeaf(quest));
            story.AddRange(fire.AtEndOf(act).Where(p => !fire.IsBehind(p)).Select(FireLeaf));
            if (last) story.Add(LastLeaf());
            else if (quests.LastActWaits) story[^1].Close = "Back to the fire"; // the last act begins on the Quest Board, when the player opens it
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

        // While the story is switched off: that the act is done and what is open now, and after the last one the Lantern.
        private List<ActLeaf> LeavesWithoutStory(QuestDefinition quest, bool last)
        {
            var end = EndLeaf(quest);
            var story = new List<ActLeaf> { end };
            if (last) story.Add(LastLeaf());
            story[^1].Turned = () => currentSession?.Quests.ActSeen();
            return story;
        }

        /// <summary>The sign on the Quest Board was clicked. The act has begun when its page is turned; closed before that, the game brings the sign back.</summary>
        private void BeginLastAct()
        {
            if (IsActEndingOpen || currentSession?.Quests is not { LastActWaits: true, ActNews: 0 } quests) return;
            if (!StorySwitch.IsOn)
            {
                quests.BeginLastAct();
                RefreshFireSign();
                RefreshQuestNavigation();
                return;
            }
            var beginning = BeginningLeaf(QuestJournal.LastActNumber, "Begin");
            beginning.Turned = quests.BeginLastAct;
            Read(new[] { beginning });
        }

        private ActLeaf EndLeaf(QuestDefinition quest) => new()
        {
            Draw = button =>
            {
                var texts = OpenActWindow($"ACT {quest.ActNumber} FINISHED", quest.ActTitle, PictureOfActEnd(quest), button);
                texts.Add(EndingWords(quest, "act-ending__text"));
                AddTownHallLine(texts, quest.ActNumber);
            },
        };

        // With some acts the next level of the Town Hall opens, and somebody has a word about it. Not for a hall that is higher already.
        private void AddTownHallLine(VisualElement texts, int act)
        {
            int level = StoryTownHall.LevelAfter(act);
            if (!StorySwitch.IsOn || level == 0 || currentSession.Town.GetLevel(TownConditions.Hall) >= level || !StoryTownHall.WhenALevelOpens.TryGetValue(act, out string words)) return;
            var page = BookText.Page(words, "act-ending__text");
            page.style.marginTop = 24f; // another evening
            texts.Add(page);
            var line = Div("act-ending__gift");
            line.Add(ContractImage(TownPicture(TownConditions.Hall, level), "act-ending__lantern"));
            line.Add(Words($"The Town Hall can go up to level {level} now.", "act-ending__gift-text"));
            texts.Add(line);
        }

        private Texture2D TownPicture(string building, int level) => townArt == null ? null : townArt.Find(TownLayout.SpriteName(building, level));

        private ActLeaf BeginningLeaf(int act, string close) => new()
        {
            Close = close,
            Draw = button =>
            {
                var quest = currentSession.Quests.Definitions.First(q => q.ActNumber == act);
                AddStoryPage(OpenActWindow($"ACT {act}", quest.ActTitle, null, button), "start:" + act, quest.ActOpening, !currentSession.Fire.BeginningWaits,
                    text => StoryWords(text, StoryFace(StoryFaces.OfOpening(act), true, StoryFaces.LookAtOpening(act)), "act-ending__text"));
                ChangeFaceOnTheWay("start:" + act, actEnding.Q<ScrollView>("act-ending-texts"));
            },
        };

        private ActLeaf LastLeaf() => new()
        {
            Close = "Wonderful!",
            Draw = button =>
            {
                OpenActWindow("ALL TWELVE ACTS", StorySwitch.IsOn ? "The End of the Story" : "Every Quest Is Done", JournalPicture("journal"), button).Add(LanternLine());
                if (GameSettings.ScreenEffects) actEnding.Q<Fireworks>().Begin(EndingColour, currentSession.Quests.CurrentActNumber);
                SoundEffects.PlayCue(Cue.Legendary);
            },
        };

        /// <summary>From the Quest Board: how the act of now began, and how it ended when the story is over.</summary>
        private void ReadAct()
        {
            if (IsActEndingOpen || !StorySwitch.IsOn || currentSession?.Quests is not { } quests) return;
            int act = quests.CurrentActNumber;
            var story = new List<ActLeaf> { BeginningLeaf(act, "Close") };
            if (quests.IsActFinished(act)) story.Add(EndLeaf(quests.Definitions.Last(q => q.ActNumber == act)));
            Read(story);
        }

        private VisualElement EndingWords(QuestDefinition quest, string style) => !StorySwitch.IsOn && currentSession.Quests.LastActWaits
            ? StoryWords("The last act waits on the Quest Board.", (VisualElement)null, style)
            : StoryWords(currentSession.Quests.EndingOf(quest).Replace($"{quest.ActTitle} complete! ", ""), StoryFaces.OfEnding(quest.ActNumber), style);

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
            var close = new Button(() => { if (Time.unscaledTime - actSpaceAt > AfterSpace) PressActButton(); }) { text = button, name = "act-ending-close" };
            foreach (string style in new[] { "button", "button--primary", "skill-party__button", "pet-gift__button" }) close.AddToClassList(style);
            card.Add(close);
            (actLastWord, actScrollsTo) = (button, null);
            texts.verticalScroller.valueChanged += _ => RefreshActButton();
            foreach (var part in new[] { texts.contentContainer, texts.contentViewport }) part.RegisterCallback<GeometryChangedEvent>(_ => { MakeRoomAtTheEnd(texts); RefreshActButton(); });
            column.Add(card);
            actEnding.Add(column);
            uiRoot.Add(actEnding);
            actEnding.BringToFront();
            close.Focus(); // Enter and the controller's button close it too
            ScrollWithKeys(actEnding, texts);
            return texts;
        }

        // ---- No text is left behind ----

        /// <summary>As long as there is more to read, the button says so. Its own word comes with the end of the text.</summary>
        private void RefreshActButton()
        {
            if (actEnding?.Q<Button>("act-ending-close") is not { } close) return;
            string word = flint != null || IsTextBelow(actEnding.Q<ScrollView>("act-ending-texts")) ? TurnTheLeaf : actLastWord;
            if (close.text != word) close.text = word;
        }

        private static float MostScroll(ScrollView texts) => texts.contentContainer.layout.height - texts.contentViewport.layout.height;

        // Without a layout (nothing has a size yet) nothing is below.
        private static bool IsTextBelow(ScrollView texts) => texts != null && MostScroll(texts) - texts.scrollOffset.y > ActEndNear;

        /// <summary>The window's button, the space bar and the A of a controller: on by a page of the window, and from its end on as the button says.</summary>
        private void PressActButton()
        {
            if (Time.unscaledTime - flintDoneAt < AfterFlint) return;
            if (actEnding?.Q<ScrollView>("act-ending-texts") is { } texts && IsTextBelow(texts)) ScrollByAPage(texts);
            else CloseActEnding();
        }

        private void ScrollByAPage(ScrollView texts)
        {
            float window = texts.contentViewport.layout.height, most = MostScroll(texts), from = actScrollsTo ?? texts.scrollOffset.y;
            if (from > most - ActEndNear) return; // it is on its way to the end
            float to = Mathf.Min(most, PageBreaks.Before(LinesOf(texts), from + window * PageLeast, from + window * ActPart) - PageRoom);
            if (flint != null && most < from + window - ActLine) to = most; // the flint is the last thing there: it comes whole, and no line is passed over
            actScrollsTo = to;
            Slide(texts, () => to, GameSettings.ScreenEffects ? ActTurn : 0f, () => actScrollsTo = null);
        }

        /// <summary>The paragraphs of the window: how far down each one begins, how high it is and how many lines it has.</summary>
        private static List<(float top, float height, int lines)> LinesOf(ScrollView texts) => texts.Query<Label>(className: "act-ending__text").ToList().Where(l => l.layout.height > 0f).Select(l =>
        {
            var box = l.ChangeCoordinatesTo(texts.contentContainer, l.contentRect);
            float line = l.MeasureTextSize("X", 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).y;
            return (box.y, box.height, Mathf.Max(1, line > 0f ? Mathf.RoundToInt(box.height / line) : 1));
        }).ToList();

        // The last page begins at a line as well: below the text there is so much room that it can be moved up that far.
        private static void MakeRoomAtTheEnd(ScrollView texts)
        {
            float room = texts.contentContainer.resolvedStyle.paddingBottom, end = MostScroll(texts) - room;
            float need = end > ActEndNear ? PageBreaks.After(LinesOf(texts), end) - PageRoom - end : 0f;
            if (!(need > 0f) || need > MostEndRoom) need = 0f;
            if (Mathf.Abs(need - room) > .5f) texts.contentContainer.style.paddingBottom = need;
        }

        // The button is the only thing to choose here, so the arrows are free to move the text. A controller does it with its right stick.
        private void ScrollWithKeys(VisualElement window, ScrollView texts)
        {
            window.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Space || flint != null && IsInView(texts, flint)) return; // there it strikes the flint
                if ((e.target as VisualElement)?.name == "prologue-skip") return; // the Tab key led there
                Swallow(e);
                if (actSpaceHeld) return;
                (actSpaceHeld, actSpaceAt) = (true, Time.unscaledTime);
                PressActButton();
            }, TrickleDown.TrickleDown);
            window.RegisterCallback<KeyUpEvent>(e => { if (e.keyCode == KeyCode.Space) actSpaceHeld = false; }, TrickleDown.TrickleDown);
            MoveWithKeys(window, texts);
        }

        private static void MoveWithKeys(VisualElement window, ScrollView texts) => window.RegisterCallback<KeyDownEvent>(e =>
        {
            float by = e.keyCode switch { KeyCode.DownArrow => ActLine, KeyCode.UpArrow => -ActLine, KeyCode.PageDown => ActScreen, KeyCode.PageUp => -ActScreen, _ => 0f };
            if (by == 0f) return;
            texts.scrollOffset += new Vector2(0, by);
            Swallow(e);
        }, TrickleDown.TrickleDown);

        // The boss of the last quest, or the building it was for. Act 9 ends on a floor of the tower instead.
        private Texture2D PictureOfActEnd(QuestDefinition quest)
        {
            if (quest.Parts.FirstOrDefault(p => p.Kind == QuestPartKind.Building) is { } built && TownPicture(built.TargetId, built.Count) is { } house) return house;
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
            if (questView?.style.display == DisplayStyle.Flex) (StorySwitch.IsOn ? questActRead : questActiveButton)?.Focus();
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
