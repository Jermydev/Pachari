using System;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The traveler's journal: one window with a tab for the treasure map, the sets, the stories, the people and the secret recipes, and a search over everything beside them (see Search).</summary>
    public partial class MainScreenController
    {
        private enum JournalTab { Map, Sets, Stories, People, Recipes }

        private JournalTab journalTab = JournalTab.Map;
        private VisualElement journalTabs, journalBody; // the search box stands beside the tabs and is never drawn again, so typing goes on
        private GameSession journalSession;
        private string journalNote = "";
        private Treasure journalFind;
        private bool diggingTreasure; // what lies in the chest is told by its own window alone

        private static string TabButton(JournalTab tab) => "journal-" + tab.ToString().ToLowerInvariant();
        private bool IsJournalOpen => IsFightWindowOpen && journalBody?.panel != null;

        internal static Texture2D JournalPicture(string name) => Resources.Load<Texture2D>("Pachari/Journal/" + name);

        private void BindJournal(GameSession session)
        {
            journalSession = session;
            (journalTab, storyShown, storyAct) = (JournalTab.Map, StorySwitch.IsOn ? MainStory : Stories.All[0].Id, 0);
            storyScrolls.Clear();
            (personShown, peopleScroll, personScroll) = ("", Vector2.zero, Vector2.zero);
            journalFind = null;
            journalNote = "";
            session.Maps.PieceFound += OnMapPiece;
            session.Maps.Changed += OnJournalChanged;
            session.Stories.Found += OnStoryPage;
            session.Fire.Came += OnFireCame;
            session.Secrets.Learned += OnSecretRecipe;
            session.RunesMissing += OnRunesMissing;
            newPages.Clear();
            RefreshJournalButton();
        }

        private void UnbindJournal()
        {
            if (journalSession == null) return;
            journalSession.Maps.PieceFound -= OnMapPiece;
            journalSession.Maps.Changed -= OnJournalChanged;
            journalSession.Stories.Found -= OnStoryPage;
            journalSession.Fire.Came -= OnFireCame;
            journalSession.Secrets.Learned -= OnSecretRecipe;
            journalSession.RunesMissing -= OnRunesMissing;
            journalSession = null;
        }

        // A new mage has no runes. A click opens the shop, which sells the first ones.
        private void OnRunesMissing() => ShowContentToast(database?.FindItem("rune_fire_1")?.Icon, AmmoWords.FirstRunesTitle, AmmoWords.FirstRunesFrom, () => ShowShopOn("magic"));

        private void OnJournalChanged()
        {
            RefreshJournalButton();
            if (IsJournalOpen && !(journalTab == JournalTab.Stories && IsMainStoryShown)) DrawJournal(); // whoever reads the main story is not disturbed: nothing on that page is new
        }

        private void OnMapPiece()
        {
            var maps = currentSession.Maps;
            int have = maps.Pieces % TreasureMaps.PiecesPerMap;
            string text = have == 0 ? "The map is whole. Find out where to dig!" : $"You have {have} of {TreasureMaps.PiecesPerMap} pieces.";
            notifications.AddEvent(have == 0 ? "A treasure map is whole" : $"Found a map piece, {have} of {TreasureMaps.PiecesPerMap}", DateTime.Now);
            TellRareMoment(new RareMoment
            {
                Picture = JournalPicture("map_piece"), Above = "Treasure map", Title = have == 0 ? "The map is whole!" : "You found a map piece", Text = have == 0 ? "Find out where to dig." : text,
                Sound = Cue.Page, Seconds = have == 0 ? 5f : 3.5f, Open = () => ShowJournal(JournalTab.Map),
            });
            QueueWhatNext();
        }

        private void ShowJournal(JournalTab tab)
        {
            if (uiRoot == null || currentSession == null) return;
            if (!StorySwitch.IsOn && tab == JournalTab.People) tab = JournalTab.Map;
            journalTab = tab;
            journalFind = null;
            journalNote = "";
            if (tab == JournalTab.People) ChoosePerson();
            var panel = OpenFightWindow("journal-window", "Journal", tab == JournalTab.Sets ? "sets" : "journal");
            var top = Div("journal__top");
            top.Add(journalTabs = Div("fights-tabs", "journal__tabs"));
            top.Add(JournalSearchBox());
            panel.Add(top);
            panel.Add(journalBody = Div("journal"));
            DrawJournal();
        }

        /// <summary>A page of the journal, chosen with its tab. It takes the place of what was searched for.</summary>
        private void TurnTo(JournalTab tab)
        {
            (journalTab, journalFind, journalNote) = (tab, null, "");
            if (tab == JournalTab.People) ChoosePerson();
            ClearJournalSearch();
            DrawJournal();
        }

        private void DrawJournal()
        {
            var focus = journalBody.panel?.focusController.focusedElement as VisualElement;
            string focused = focus != null && (journalBody.Contains(focus) || journalTabs.Contains(focus)) ? focus.name : null;
            if (journalTab == JournalTab.People && !IsSearching) ReadPerson();
            DrawJournalTabs();
            if (!IsSearching) DrawJournalPage(); // what was found stays until the search box is empty
            // A redraw must not take the place of a keyboard or controller player away.
            if (!string.IsNullOrEmpty(focused)) ((journalBody.Q<Button>(focused) ?? journalTabs.Q<Button>(focused)) is { enabledSelf: true } same ? same : journalTabs.Q<Button>(TabButton(journalTab)))?.Focus();
        }

        private void DrawJournalTabs()
        {
            journalTabs.Clear();
            void Tab(JournalTab tab, string text, bool fresh = false)
            {
                var button = SmallButton(text, () => TurnTo(tab));
                button.name = TabButton(tab);
                button.EnableInClassList("records-selected", journalTab == tab && !IsSearching);
                if (!fresh) { journalTabs.Add(button); return; }
                var holder = Div("tab-with-dot"); // a button with something in it no longer makes room for its own words
                button.tooltip = "Something new to read";
                holder.Add(button);
                holder.Add(FreshDot());
                journalTabs.Add(holder);
            }
            Tab(JournalTab.Map, "Treasure map");
            Tab(JournalTab.Sets, currentSession.ItemSets.ReadyCount is > 0 and var ready ? $"Sets ({ready})" : "Sets");
            Tab(JournalTab.Stories, "Stories");
            if (StorySwitch.IsOn) Tab(JournalTab.People, "People", currentSession.People.HasAnyNews);
            Tab(JournalTab.Recipes, "Secret recipes");
        }

        private void DrawJournalPage()
        {
            journalBody.Clear();
            switch (journalTab)
            {
                case JournalTab.Sets: DrawSetsTab(); break;
                case JournalTab.Stories: DrawStoriesTab(); break;
                case JournalTab.People: DrawPeopleTab(); break;
                case JournalTab.Recipes: DrawRecipesTab(); break;
                default: DrawTreasureTab(); break;
            }
        }

        // ---- Treasure map ----

        private void DrawTreasureTab()
        {
            var maps = currentSession.Maps;
            var row = Div("treasure");
            journalBody.Add(row);
            if (journalFind != null) { DrawTreasureFind(row, journalFind); return; }
            row.Add(TreasureMap(maps));
            var side = Div("treasure__side");
            row.Add(side);
            if (!maps.HasMap)
            {
                side.Add(Words($"{maps.PiecesShown} of {TreasureMaps.PiecesPerMap} pieces", "journal__title"));
                side.Add(Words("Map pieces turn up while you gather or fight, even while the game is closed. Four pieces make a map.", "journal__text"));
                if (maps.Dug > 0) side.Add(Words($"Treasures dug up: {maps.Dug:N0}", "journal__small"));
                return;
            }
            side.Add(Words("Where is this?", "journal__title"));
            side.Add(Words(maps.Place.Riddle, "treasure__riddle"));
            var answers = Div("treasure__answers");
            foreach (var answer in maps.Answers())
            {
                var place = answer;
                bool wrong = maps.WasWrong(place.Id);
                var button = new Button(() => DigAt(place)) { name = "dig-" + place.Id, text = place.NameIn(database) + (wrong ? "\nnothing there" : "") };
                button.AddToClassList("button");
                button.AddToClassList("treasure__answer");
                button.SetEnabled(!wrong);
                button.EnableInClassList("treasure__answer--wrong", wrong);
                button.tooltip = wrong ? "You dug here already and found nothing" : "Dig here";
                answers.Add(button);
            }
            side.Add(answers);
            if (maps.IsFirstTry) side.Add(Words($"Right on the first try: {TreasureMaps.FirstTryPercent}% more gold.", "treasure__first"));
            side.Add(Words(journalNote.Length > 0 ? journalNote : "Pick a place to dig. A wrong one costs nothing.", "journal__text"));
            if (maps.WholeMaps > 1) side.Add(Words($"{maps.WholeMaps - 1:N0} more map{(maps.WholeMaps == 2 ? " waits" : "s wait")} after this one.", "journal__small"));
        }

        /// <summary>The map in its four quarters. A piece that is missing is a dark gap.</summary>
        private static VisualElement TreasureMap(TreasureMaps maps)
        {
            var map = Div("treasure__map");
            var drawing = maps.Place != null ? Resources.Load<Texture2D>("Pachari/Maps/" + maps.Place.Id) : null;
            for (int i = 0; i < TreasureMaps.PiecesPerMap; i++)
            {
                var quarter = Div("treasure__quarter");
                if (i < maps.PiecesShown && drawing != null)
                {
                    var picture = new Image { image = drawing, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
                    picture.uv = new Rect(i % 2 * .5f, i < 2 ? .5f : 0, .5f, .5f);
                    picture.AddToClassList("treasure__drawing");
                    quarter.Add(picture);
                }
                else
                {
                    quarter.AddToClassList("treasure__quarter--missing");
                    quarter.Add(Words("?", "treasure__gap"));
                }
                map.Add(quarter);
            }
            return map;
        }

        private void DigAt(TreasurePlace place)
        {
            var maps = currentSession.Maps;
            bool first = maps.IsFirstTry;
            journalNote = $"You dig at {place.NameIn(database)}. Nothing here. Read the riddle again.";
            diggingTreasure = true;
            var result = maps.Dig(place.Id);
            diggingTreasure = false;
            switch (result)
            {
                case DigResult.Found:
                    journalFind = maps.LastFound;
                    journalNote = "";
                    SoundEffects.PlayCue(Cue.QuestDone);
                    notifications.AddEvent($"Treasure dug up at {journalFind.Place.NameIn(database)}", DateTime.Now);
                    DrawJournal();
                    PopIn(journalBody.Q(className: "treasure__chest"), 0);
                    PopIn(journalBody.Q(className: "treasure__gold"), 250);
                    PopIn(journalBody.Q(className: "treasure__find"), 400);
                    journalBody.Q<Button>("treasure-next")?.Focus();
                    break;
                case DigResult.WrongPlace:
                    SoundEffects.PlayCue(Cue.Dig);
                    if (first) game?.SaveNow(); // the first try is gone, also for who closes the game now
                    break;
            }
        }

        private void DrawTreasureFind(VisualElement row, Treasure find)
        {
            var picture = ContractImage(JournalPicture("treasure"), "treasure__chest");
            row.Add(picture);
            var side = Div("treasure__side");
            row.Add(side);
            side.Add(Words($"Treasure at {find.Place.NameIn(database)}!", "journal__title"));
            side.Add(Words($"+{find.Gold:N0} gold", "treasure__gold"));
            if (find.FirstTryGold > 0) side.Add(Words($"Solved on the first try: +{find.FirstTryGold:N0} gold", "treasure__first"));
            if (find.Item != null)
            {
                var chip = Div("treasure__find");
                var found = ContractImage(find.Item.Icon, "treasure__find-picture");
                GearPicture.ShowSmall(found, find.Item.Icon);
                chip.Add(found);
                var name = Words(find.Count > 1 ? $"{find.Count:N0} × {find.Item.DisplayName}" : find.Item.DisplayName, "treasure__find-name");
                GearLook.MarkName(name, find.Item);
                chip.Add(name);
                RegisterItemTooltip(chip, find.Item);
                side.Add(chip);
                if (find.Waits) side.Add(Words("Your bank is full. It waits until there is room.", "journal__small"));
            }
            if (find.Extra.Length > 0) side.Add(Words(find.Extra, "journal__text"));
            bool more = currentSession.Maps.HasMap;
            var next = new Button(() => { if (currentSession.Maps.HasMap) { journalFind = null; DrawJournal(); } else CloseFightWindow(); }) { name = "treasure-next", text = more ? "Next map" : "Good" };
            next.AddToClassList("button");
            next.AddToClassList("button--primary");
            next.AddToClassList("treasure__next");
            side.Add(next);
        }
    }
}
