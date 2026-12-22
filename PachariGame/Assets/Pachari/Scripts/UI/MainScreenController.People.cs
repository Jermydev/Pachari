using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The people tab of the journal: everyone met so far on the left, and what is known of the chosen one on the right (see <see cref="PeopleBook"/>).</summary>
    public partial class MainScreenController
    {
        private string personShown = "";
        private Vector2 peopleScroll, personScroll;
        private static readonly string[] PeopleParts = { PeoplePages.AtTheFire, PeoplePages.InTheTown, PeoplePages.Elsewhere };

        internal static Texture2D PersonPortrait(PersonPage person) =>
            string.IsNullOrEmpty(person.Portrait) || person.Portrait == PeoplePages.NoPortrait ? null : Resources.Load<Texture2D>("Pachari/Faces/portrait_" + person.Portrait);

        /// <summary>The painted face, or a wooden frame with the first letter of the name.</summary>
        internal static VisualElement PersonFace(PersonPage person, params string[] styles)
        {
            var portrait = PersonPortrait(person);
            var face = portrait != null ? ContractImage(portrait, "story-face__picture") : Div("story-face__picture", "story-face__picture--letter");
            if (portrait == null) face.Add(Plain(Words(person.FirstLetter, "story-face__letter")));
            foreach (string style in styles) face.AddToClassList(style);
            return face;
        }

        // The tab opens at someone with something new to tell.
        private void ChoosePerson()
        {
            var people = currentSession.People;
            if (!people.HasAnyNews) return;
            personShown = people.Met.First(people.HasNews).Id;
            personScroll = Vector2.zero;
        }

        private PersonPage PersonOnShow => currentSession.People.Met.FirstOrDefault(p => p.Id == personShown) ?? currentSession.People.Met.FirstOrDefault();

        // Before anything is drawn, so that the dots of what is read now are gone at once.
        private void ReadPerson()
        {
            if (PersonOnShow is not { } person || !currentSession.People.HasNews(person)) return;
            currentSession.People.Read(person);
            RefreshJournalButton();
        }

        private void DrawPeopleTab()
        {
            var people = currentSession.People;
            var chosen = PersonOnShow;
            var row = Div("stories");
            journalBody.Add(row);
            var list = new ScrollView(ScrollViewMode.Vertical) { name = "people-list" };
            list.AddToClassList("stories__list");
            row.Add(list);
            foreach (var part in people.Met.GroupBy(p => PeoplePages.GroupOf(p.Id)).OrderBy(g => System.Array.IndexOf(PeopleParts, g.Key)))
            {
                list.Add(Words(part.Key, "people-part"));
                foreach (var person in part) list.Add(PersonButton(person, person.Id == chosen?.Id, people.HasNews(person)));
            }
            KeepScroll(list, peopleScroll, at => peopleScroll = at);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "person-page" };
            scroll.AddToClassList("stories__pages");
            row.Add(scroll);
            if (chosen == null)
            {
                scroll.Add(Words("You have not met anybody yet.", "quest-empty"));
                return;
            }
            var sheet = Div("stories__page", "person");
            var head = Div("person__head");
            head.Add(PersonFace(chosen, "person__face"));
            foreach (string other in chosen.Portraits.Skip(1)) head.Add(PersonFace(new PersonPage { Name = FaceName(other), Portrait = other }, "person__face"));
            head.Add(Plain(Words(chosen.Name, "stories__act", "person__name")));
            sheet.Add(head);
            sheet.Add(BookText.Page(string.Join("\n\n", chosen.Texts), "stories__text", currentSession.ProfileName));
            scroll.Add(sheet);
            KeepScroll(scroll, personScroll, at => personScroll = at);
        }

        private Button PersonButton(PersonPage person, bool shown, bool fresh)
        {
            var button = new Button(() => { if (PersonOnShow?.Id != person.Id) { personShown = person.Id; personScroll = Vector2.zero; DrawJournal(); } }) { name = "person-" + person.Id };
            foreach (string style in new[] { "records-row", "stories__story", "person-row" }) button.AddToClassList(style);
            button.EnableInClassList("stories__story--shown", shown);
            button.Add(PersonFace(person, "person-row__face"));
            button.Add(Plain(Words(person.Name, "stories__name", "person-row__name")));
            if (fresh) button.Add(FreshDot());
            button.tooltip = fresh ? "Something new to read" : "";
            return button;
        }

        // The page about the player has the player's own name, and that can hold anything.
        private static Label Plain(Label label)
        {
            label.enableRichText = false;
            return label;
        }

        private static VisualElement FreshDot()
        {
            var dot = Div("fresh-dot");
            dot.pickingMode = PickingMode.Ignore;
            return dot;
        }
    }
}
