using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The painted faces beside the texts of the story: on a quest card, at the end of an act and in the journal (see <see cref="StoryFaces"/>).</summary>
    public partial class MainScreenController
    {
        internal static Texture2D StoryPortrait(StoryPerson person, bool helmet = false) =>
            Resources.Load<Texture2D>("Pachari/Faces/portrait_" + person.ToString().ToLowerInvariant() + (helmet ? "_helmet" : ""));

        /// <summary>The face with its name below; null when none of the four speaks, so that the text takes the room.</summary>
        private static VisualElement StoryFace(StoryPerson? speaker, bool small = false, bool helmet = false)
        {
            if (speaker is not { } person) return null;
            var face = Div("story-face");
            face.EnableInClassList("story-face--small", small);
            face.Add(ContractImage(StoryPortrait(person, helmet), "story-face__picture"));
            face.Add(Words(person.ToString(), "story-face__name"));
            return face;
        }

        /// <summary>A text of the story for a label that shows it as it is: with the player's name in it, and rich text off because of that name.</summary>
        private void Tell(Label label, string text)
        {
            label.enableRichText = false;
            label.text = StoryName.Put(text, currentSession?.ProfileName);
        }

        /// <summary>A text of the story with the face of the one who speaks in it, or the text alone; in paragraphs, like a page of a book.</summary>
        private VisualElement StoryWords(string text, StoryPerson? speaker, string style, bool helmet = false)
        {
            var words = BookText.Page(text, style, currentSession?.ProfileName);
            if (StoryFace(speaker, small: true, helmet) is not { } face) return words;
            var row = Div("story-words");
            row.Add(face);
            row.Add(words);
            return row;
        }
    }
}
