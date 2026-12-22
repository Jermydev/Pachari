using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A long text of the story as a page of a book: a label for each paragraph (they are parted by an empty line). Lines of a conversation
    /// stand closer together than told paragraphs, so that a short answer does not look lost.
    /// </summary>
    internal static class BookText
    {
        private const int LongestLine = 170; // letters; a longer paragraph is told, also when somebody speaks in it
        private const string Opening = "\"\u201C", Closing = "\"\u201D\u2019)";

        public static IReadOnlyList<string> Paragraphs(string text) =>
            (text ?? "").Replace("\r", "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();

        /// <summary>A line of a conversation: it begins with what is said, or it is short and somebody speaks in it.</summary>
        public static bool IsSpoken(string paragraph) =>
            paragraph.Length > 0 && (Opening.IndexOf(paragraph[0]) >= 0 || paragraph.Length <= LongestLine && paragraph.IndexOfAny(Opening.ToCharArray()) >= 0);

        /// <summary>The first sentence alone, never in the middle of what somebody says.</summary>
        public static string FirstSentence(string text)
        {
            string first = Paragraphs(text).FirstOrDefault() ?? "";
            bool speaking = false;
            for (int i = 0; i < first.Length; i++)
            {
                char c = first[i];
                if (c == '"') speaking = !speaking;
                else if (c == '\u201C') speaking = true;
                else if (c == '\u201D') speaking = false;
                if (speaking || !IsEnd(first, i)) continue;
                return first.Substring(0, i + 1);
            }
            return first;
        }

        // A stop, or the mark that closes a speech after one, with a new sentence behind it: "Stop!" says Wren goes on.
        private static bool IsEnd(string text, int at)
        {
            int stop = at;
            while (stop > 0 && Closing.IndexOf(text[stop]) >= 0) stop--;
            if (".!?\u2026".IndexOf(text[stop]) < 0) return false;
            if (at + 1 >= text.Length) return true;
            return text[at + 1] == ' ' && at + 2 < text.Length && !char.IsLower(text[at + 2]);
        }

        /// <param name="name">Who stands for {name} in the text.</param>
        public static VisualElement Page(string text, string style, string name = null)
        {
            var page = new VisualElement();
            page.AddToClassList("book");
            bool spoken = false;
            foreach (string paragraph in Paragraphs(text))
            {
                var label = new Label(StoryName.Put(paragraph, name)) { enableRichText = false }; // a name may hold anything
                label.AddToClassList(style);
                label.AddToClassList("book__paragraph");
                bool speaks = IsSpoken(paragraph);
                label.EnableInClassList("book__paragraph--first", page.childCount == 0);
                label.EnableInClassList("book__paragraph--talk", speaks && spoken);
                spoken = speaks;
                page.Add(label);
            }
            return page;
        }
    }
}
