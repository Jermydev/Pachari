using System;
using System.Globalization;
using System.Text;

namespace Pachari.Online
{
    /// <summary>What may be said in the camp: the rules for a line of chat and the few reactions.</summary>
    public static class CampChat
    {
        public const int MaxLength = 100;
        /// <summary>The least time between two lines. The sender's own game keeps to it, so nothing typed is lost.</summary>
        public const float MinChatSeconds = 1.2f;
        /// <summary>The host drops only faster ones: two lines can arrive closer together than they were sent.</summary>
        public const float HostMinChatSeconds = 0.8f;
        public const float MinReactionSeconds = 0.6f;
        public const int HistoryLines = 40;

        /// <summary>The reactions: id, the words on the button. Above the player stands the picture Resources/Pachari/Reactions/<id>.</summary>
        public static readonly (string id, string label)[] Reactions =
        {
            ("wave", "Hello!"), ("cheer", "Hooray!"), ("laugh", "Ha ha"), ("thanks", "Thanks"), ("sorry", "Sorry"), ("brb", "Back soon"),
        };

        public static bool IsReaction(string id)
        {
            foreach (var r in Reactions) if (r.id == id) return true;
            return false;
        }

        public static string LabelOf(string id)
        {
            foreach (var r in Reactions) if (r.id == id) return r.label;
            return "";
        }

        private const int MostAccents = 2;
        // Letters by their kind, but they show nothing: fillers of the Korean alphabet and the empty Braille pattern.
        private const string Blanks = "\u115F\u1160\u3164\uFFA0\u2800";

        /// <summary>
        /// The line as it may be shown: no control marks or bars, nothing invisible or that turns the writing direction, at
        /// most two accents on a letter, spaces tidied, at most 100 characters without cutting one in half. Null if nothing is left.
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var sb = new StringBuilder();
            bool space = true;
            int accents = MostAccents; // none before the first letter
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) { if (!space) sb.Append(' '); space = true; accents = MostAccents; continue; }
                if (c == '|' || char.IsControl(c) || Blanks.IndexOf(c) >= 0) continue;
                bool pair = char.IsSurrogatePair(text, i);
                if (!pair && char.IsSurrogate(c)) continue;
                var kind = CharUnicodeInfo.GetUnicodeCategory(text, i);
                int length = pair ? 2 : 1;
                i += length - 1;
                if (kind == UnicodeCategory.Format) continue;
                if (kind == UnicodeCategory.NonSpacingMark || kind == UnicodeCategory.EnclosingMark)
                {
                    if (accents >= MostAccents) continue;
                    accents++;
                }
                else accents = 0;
                if (sb.Length + length > MaxLength) break;
                sb.Append(text, i - length + 1, length);
                space = false;
            }
            string result = sb.ToString().TrimEnd();
            return result.Length == 0 ? null : result;
        }
    }
}
