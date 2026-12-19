using System;
using System.Text;

namespace Pachari.Online
{
    /// <summary>What may be said in the camp: the rules for a line of chat and the few reactions.</summary>
    public static class CampChat
    {
        public const int MaxLength = 100;
        /// <summary>The least time between two lines from one player; the host drops faster ones.</summary>
        public const float MinChatSeconds = 1.2f;
        public const float MinReactionSeconds = 0.6f;
        public const int HistoryLines = 40;

        /// <summary>The reactions: id, the words shown above the player (TEMP: plain words, no art yet).</summary>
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

        /// <summary>The line as it may be shown: no control marks or bars, spaces tidied, at most 100 characters. Null if nothing is left.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var sb = new StringBuilder();
            bool space = true;
            foreach (char c in text)
            {
                if (c == '|' || char.IsControl(c) && !char.IsWhiteSpace(c)) continue;
                if (char.IsWhiteSpace(c)) { if (!space) sb.Append(' '); space = true; continue; }
                sb.Append(c);
                space = false;
                if (sb.Length >= MaxLength) break;
            }
            string result = sb.ToString().TrimEnd();
            return result.Length == 0 ? null : result;
        }
    }
}
