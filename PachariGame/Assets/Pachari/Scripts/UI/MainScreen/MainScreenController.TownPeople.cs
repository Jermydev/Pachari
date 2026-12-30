using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The people in the buildings of the town (see <see cref="TownPeople"/>): a mark on the name of each building where somebody has a quest, and on top of a
    /// building's window who is there, with their picture, a line and the same quest cards as on the Quest Board. The board keeps every quest.
    /// </summary>
    public partial class MainScreenController
    {
        private readonly KeptRows townCards = new();
        private VisualElement townPeople, townFaces, townQuests;
        private Label townNews;
        private string townPerson; // the name of the one on show; null for the first
        private string townNewsKnown = "";
        private bool isTownWide;

        /// <summary>The window of the building on show has quest cards.</summary>
        private bool HasTownQuests => townQuests != null && rebuildPanel.style.display == DisplayStyle.Flex && townQuests.childCount > 0;

        /// <summary>The window of a building is open, and somebody is there.</summary>
        private bool IsVisiting => townFaces != null && rebuildPanel.style.display == DisplayStyle.Flex && townFaces.childCount > 0;

        private VisualElement TownPeoplePart()
        {
            townPeople = Div("town-people");
            townPeople.Add(townFaces = Div("town-people__faces"));
            townPeople.Add(townNews = Words("", "town-people__news"));
            townPeople.Add(townQuests = Div("town-people__quests"));
            WatchPresses(townQuests);
            return townPeople;
        }

        private void RefreshTownPeople(TownCatalog.Building building)
        {
            var people = TownPeople.At(building.Id, currentSession?.Quests);
            SetDisplay(townPeople, people.Count > 0);
            foreach (var person in people) currentSession.People.Meet(person.Id);
            var shown = people.FirstOrDefault(p => p.Name == townPerson) ?? people.FirstOrDefault();
            string shape = string.Join("|", people.Select(p => $"{p.Name} {p.Portrait} {p.Mark} {p == shown}")) + shown?.About;
            if (townFaces.userData as string != shape)
            {
                townFaces.userData = shape;
                townFaces.Clear();
                foreach (var person in people) townFaces.Add(TownFace(person, person == shown, people.Count > 1));
                townPortrait.Clear();
                if (shown != null && PersonPortrait(new PersonPage { Name = shown.Name, Portrait = shown.Portrait }) is { } portrait)
                    townPortrait.Add(ContractImage(portrait, "town-rebuild__portrait"));
            }
            var cards = shown?.Quests ?? new List<QuestDefinition>();
            isTownWide = cards.Count > 0 || people.Count > 1; // two people side by side need the room, too
            rebuildPanel.EnableInClassList("town-rebuild--wide", isTownWide);
            townCards.Show(townQuests, cards.Select(QuestRow).ToList());
            // What was just handed in or paid, as the board says it in its own line. Not what was said before the window was opened.
            string news = currentSession?.Quests.LastMessage ?? "";
            if (townPerson == null) townNewsKnown = news;
            townPerson = shown?.Name;
            Tell(townNews, news == townNewsKnown ? "" : QuestBoardWords.News(currentSession.Quests));
            SetDisplay(townNews, townNews.text.Length > 0);
        }

        /// <summary>What was said on the way, on the Quest Board for example, is no news in somebody's house.</summary>
        private void TownNewsIsOld()
        {
            townNewsKnown = currentSession?.Quests.LastMessage ?? "";
            if (IsVisiting) RefreshTownRebuild();
        }

        /// <summary>The cards and faces belong to a profile.</summary>
        private void ForgetTownPeople()
        {
            townPerson = null;
            townFaces.userData = null;
            townFaces.Clear();
            townQuests.Clear();
        }

        // One person has the whole width: the picture with the name and the line beside it. Several stand side by side, and a click turns to one of them.
        private VisualElement townPortrait;
        private const float PortraitLeast = 170f, PortraitMost = 430f;

        /// <summary>On a computer the one whose house it is stands large behind the board, if there is room for them above it. Else their small picture stands on it.</summary>
        private void FitTownPortrait()
        {
            if (townPortrait == null || rebuildPanel?.parent == null) return;
            float room = rebuildPanel.parent.layout.height - rebuildPanel.layout.height - 24f;
            bool fits = !phoneLayout && townPortrait.childCount > 0 && IsVisiting && room >= PortraitLeast;
            SetDisplay(townPortrait, fits);
            rebuildPanel.EnableInClassList("town-rebuild--portrait", fits);
            if (!fits) return;
            float side = Mathf.Min(room, PortraitMost);
            townPortrait.style.width = townPortrait.style.height = side;
        }

        private VisualElement TownFace(TownPerson person, bool shown, bool several)
        {
            var row = several ? new Button(() => { townPerson = person.Name; RefreshTownRebuild(); }) : new VisualElement();
            row.name = "town-person-" + person.Name;
            row.AddToClassList("town-person");
            row.EnableInClassList("town-person--several", several);
            row.EnableInClassList("town-person--shown", several && shown);
            row.Add(PersonFace(new PersonPage { Name = person.Name, Portrait = person.Portrait }, "town-person__face"));
            var words = Div("town-person__words");
            var name = Div("town-person__head");
            name.Add(new QuestBadge { Mark = person.Mark });
            name.Add(Plain(Words(person.Name, "town-person__name")));
            words.Add(name);
            words.Add(Plain(Words(person.Line ?? BookText.FirstSentence(person.About), "town-person__line")));
            row.Add(words);
            return row;
        }

        // ---- The marks ----

        private void RefreshTownMarks()
        {
            if (currentSession == null) return;
            var quests = currentSession.Quests;
            var marks = new Dictionary<string, (QuestMark, string)>();
            foreach (var building in TownCatalog.Buildings)
            {
                var givers = TownPeople.At(building.Id, quests).Where(p => p.Mark != QuestMark.None).ToList();
                if (givers.Count == 0) continue;
                var ready = givers.Where(p => p.Mark == QuestMark.Ready).ToList();
                var here = ready.Count > 0 ? QuestMark.Ready : QuestMark.Waiting;
                marks[building.Id] = (here, AskWords(here, (ready.Count > 0 ? ready : givers).Select(p => p.Name).ToList()));
            }
            town?.MarkQuests(marks);

            // In the bar at the top a mark stands only when something can be handed in: a quest is open somewhere on nearly every day.
            bool inTown = marks.Values.Any(m => m.Item1 == QuestMark.Ready);
            MarkTile(townRow, inTown ? QuestMark.Ready : QuestMark.None);
            var atFire = quests.At(StoryGivers.Fire).ToList();
            var mark = StorySwitch.IsOn ? quests.MarkAt(StoryGivers.Fire) : QuestMark.None; // without the story every quest is on the board alone
            MarkTile(campRow, mark == QuestMark.Ready ? mark : QuestMark.None);
            if (campAsk == null) return;
            SetDisplay(campAsk, mark != QuestMark.None && atFire.Any(q => q.Giver.Length > 0));
            campAskMark.Mark = mark;
            var askers = atFire.Where(q => q.Giver.Length > 0 && (mark != QuestMark.Ready || quests.MarkOf(q) == QuestMark.Ready)).Select(q => q.Giver).Distinct().ToList();
            campAskText.text = AskWords(mark, askers);
        }

        private Button campAsk;
        private QuestBadge campAskMark;
        private Label campAskText;

        /// <summary>In the camp: who of those who are not in the town has a quest. It leads to the board.</summary>
        private VisualElement CampAskPart()
        {
            campAsk = new Button(() => { boardTab = BoardTab.Story; ShowQuests(); }) { name = "camp-ask", tooltip = "Go to the Quest Board" };
            campAsk.AddToClassList("camp-party");
            campAsk.AddToClassList("camp-ask");
            campAsk.Add(campAskMark = new QuestBadge());
            campAsk.Add(campAskText = Plain(Words("", "camp-party__text")));
            campAsk.style.display = DisplayStyle.None;
            return campAsk;
        }

        private static void MarkTile(VisualElement tile, QuestMark mark)
        {
            if (tile?.Q(className: "nav-tile__badge") is not { } picture) return;
            var badge = picture.Q<QuestBadge>();
            if (badge == null) picture.Add(badge = new QuestBadge());
            badge.Mark = mark;
        }

        private static string AskWords(QuestMark mark, IReadOnlyList<string> people) => people.Count == 0 ? ""
            : mark == QuestMark.Ready ? $"You can hand something in to {Listed(people)}." : $"{Listed(people)} {(people.Count == 1 ? "has" : "have")} a quest for you.";

        /// <summary>"Wren", "Wren and Ashe", "Wren, Ashe and Bramble".</summary>
        private static string Listed(IReadOnlyList<string> names) => names.Count < 2 ? names.FirstOrDefault() ?? "" : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

        // ---- From the board to the town ----

        /// <summary>"Marla Flint, Blacksmith" under the title of a card. It leads to that building as long as she is there.</summary>
        private VisualElement GiverLine(QuestDefinition quest)
        {
            if (quest.GivenBy.Length == 0) return null;
            if (quest.Building is not { } building || !TownPeople.IsThere(quest, currentSession.Quests)) return Plain(Words(quest.GivenBy, "quest-card__giver"));
            var line = new Button(() => VisitTown(building.Id, quest.Giver)) { text = quest.GivenBy, enableRichText = false, tooltip = TownConditions.IsUnknown(currentSession, building.Id) ? $"Go to {quest.Giver} in the town" : $"Go to the {building.Name}" };
            line.AddToClassList("quest-card__giver");
            line.AddToClassList("quest-card__giver--town");
            return line;
        }

        private void VisitTown(string buildingId, string person)
        {
            ShowTown();
            town?.Select(null);
            town?.Select(buildingId);
            townPerson = person;
            RefreshTownRebuild();
        }
    }
}
