using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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
            string first = (Paragraphs(text).FirstOrDefault() ?? "").Replace("*", ""); // without the writer's marks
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

        // *in another time* and **a name** at the head of a part, as the writer marks them.
        private static readonly Regex Name = new(@"\*\*(.+?)\*\*"), Leaning = new(@"\*(.+?)\*");

        /// <summary>A paragraph with such marks, for a label with rich text; whatever else looks like a tag in it stays as it is.</summary>
        internal static string Marked(string paragraph) =>
            Leaning.Replace(Name.Replace(paragraph.Replace("<", "<noparse><</noparse>"), "<b>$1</b>"), "<i>$1</i>");

        /// <summary>More room between the lines of a page that is read in peace. Whatever looks like a tag in it stays as it is, also in the name of a player.</summary>
        internal static VisualElement Airy(VisualElement page)
        {
            foreach (var label in page.Query<Label>(className: "book__paragraph").ToList())
            {
                if (!label.enableRichText) label.text = label.text.Replace("<", "<noparse><</noparse>");
                label.enableRichText = true;
                label.text = LineRoom + label.text;
            }
            return page;
        }
        internal const string LineRoom = "<line-height=130%>";

        /// <summary>In front of a small heading inside a text.</summary>
        private const string Heading = "### ";

        /// <param name="name">Who stands for {name} in the text.</param>
        public static VisualElement Page(string text, string style, string name = null)
        {
            var page = new VisualElement();
            page.AddToClassList("book");
            bool spoken = false;
            foreach (string paragraph in Paragraphs(text))
            {
                if (paragraph.StartsWith(Heading))
                {
                    var heading = new Label(paragraph.Substring(Heading.Length)) { enableRichText = false };
                    heading.AddToClassList(style);
                    heading.AddToClassList("book__heading");
                    page.Add(heading);
                    spoken = false;
                    continue;
                }
                bool marked = paragraph.Contains('*') && !paragraph.Contains(StoryName.Token); // a name may hold anything, so never beside one
                var label = new Label(marked ? Marked(paragraph) : StoryName.Put(paragraph, name)) { enableRichText = marked };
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
