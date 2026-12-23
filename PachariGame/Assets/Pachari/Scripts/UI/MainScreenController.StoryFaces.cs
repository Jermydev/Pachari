using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The painted faces beside the texts of the story: on a quest card, at the end of an act and in the journal (see <see cref="StoryFaces"/>).</summary>
    public partial class MainScreenController
    {
        internal static Texture2D StoryPortrait(StoryPerson person, string look = "") =>
            Resources.Load<Texture2D>("Pachari/Faces/portrait_" + person.ToString().ToLowerInvariant() + look);

        /// <summary>The face with its name below; null when none of the four speaks, so that the text takes the room.</summary>
        private static VisualElement StoryFace(StoryPerson? speaker, bool small = false, string look = "")
        {
            if (!StorySwitch.IsOn || speaker is not { } person) return null;
            var face = Div("story-face");
            face.name = "face-" + person.ToString().ToLowerInvariant();
            face.EnableInClassList("story-face--small", small);
            face.Add(ContractImage(StoryPortrait(person, look), "story-face__picture"));
            face.Add(Words(person.ToString(), "story-face__name"));
            return face;
        }

        /// <summary>The face of whoever asks for the quest; null for somebody without a picture. On a card the name stands beside it already.</summary>
        private static VisualElement QuestFace(QuestDefinition quest, bool small = false)
        {
            string portrait = StoryFaces.OfQuest(quest);
            if (portrait.Length == 0) return null;
            var face = Div("story-face");
            face.EnableInClassList("story-face--small", small);
            face.Add(ContractImage(Resources.Load<Texture2D>("Pachari/Faces/portrait_" + portrait), "story-face__picture"));
            if (small) face.Add(Words(FaceName(portrait), "story-face__name"));
            return face;
        }

        /// <summary>A text of the story for a label that shows it as it is: with the player's name in it, and rich text off because of that name.</summary>
        private void Tell(Label label, string text)
        {
            label.enableRichText = false;
            label.text = StoryName.Put(text, currentSession?.ProfileName);
        }

        /// <summary>A text of the story with the face of the one who speaks in it, or the text alone; in paragraphs, like a page of a book.</summary>
        private VisualElement StoryWords(string text, StoryPerson? speaker, string style) => StoryWords(text, StoryFace(speaker, small: true), style);
        private VisualElement StoryWords(string text, VisualElement face, string style)
        {
            var words = BookText.Page(text, style, currentSession?.ProfileName);
            if (face == null) return words;
            var row = Div("story-words");
            row.Add(face);
            row.Add(words);
            return row;
        }
    }
}
