using System;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// The places in the story where the player strikes the flint himself: the page stops after this sentence, and goes on when the third spark has caught.
    /// The sentence stands word for word in the page; if it is not found, the page is shown whole.
    /// </summary>
    public static class StoryFlints
    {
        /// <summary>The beginning of act 1; the others go by the title of their page.</summary>
        public const string FirstFire = "start:1";
        /// <summary>Two sparks go out, and the third one catches.</summary>
        public const int Strikes = 3;

        public static readonly (string page, string until)[] Places =
        {
            (FirstFire, "You kneel down in a puddle and strike the flint."),
            ("Who Lights the Lamp?", "You kneel down beside the loom and strike the flint."),
            ("What Is Left", "You kneel down beside them and strike your flint."),
            ("The First Fire", "You kneel down in the wet grass and strike the flint."),
        };

        /// <summary>The text of a page up to the flint; null for a page without one.</summary>
        public static string Before(string page, string text)
        {
            string until = Places.FirstOrDefault(p => p.page == page).until;
            int at = until == null || text == null ? -1 : text.IndexOf(until, StringComparison.Ordinal);
            return at < 0 ? null : text.Substring(0, at + until.Length);
        }
    }
}
