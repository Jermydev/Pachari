using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Pachari.Desk
{
    /// <summary>What a Windows message can be about. Each has its own switch.</summary>
    public enum DeskNews { WorkStopped, CropsReady, BigFind, FriendsFight }

    /// <summary>The switches of the Windows messages, kept on this computer.</summary>
    public static class DeskSettings
    {
        private const string MessagesKey = "pachari.settings.windows-messages", IconKey = "pachari.settings.clock-icon", ExplainedKey = "pachari.settings.clock-icon-explained";

        /// <summary>The one switch over all of them.</summary>
        public static bool Messages
        {
            get => PlayerPrefs.GetInt(MessagesKey, 1) == 1;
            set => PlayerPrefs.SetInt(MessagesKey, value ? 1 : 0);
        }

        public static bool Wants(DeskNews kind) => PlayerPrefs.GetInt(MessagesKey + "." + kind, 1) == 1;
        public static void SetWants(DeskNews kind, bool on) => PlayerPrefs.SetInt(MessagesKey + "." + kind, on ? 1 : 0);

        /// <summary>Closing the window hides the game to an icon next to the Windows clock. Off until the player wants it.</summary>
        public static bool ClockIcon
        {
            get => PlayerPrefs.GetInt(IconKey, 0) == 1;
            set => PlayerPrefs.SetInt(IconKey, value ? 1 : 0);
        }

        /// <summary>The player was told once where the game goes when the window closes.</summary>
        public static bool ClockIconExplained
        {
            get => PlayerPrefs.GetInt(ExplainedKey, 0) == 1;
            set => PlayerPrefs.SetInt(ExplainedKey, value ? 1 : 0);
        }
    }

    /// <summary>
    /// Decides which messages go out and when: one a minute at most, and what happens in between waits and goes out
    /// together, the newest of each kind. Only a legendary find does not wait. Nothing is said while the window is in front.
    /// </summary>
    public sealed class DeskMessages
    {
        public const double SecondsBetween = 60;
        /// <summary>Plots bring in crops all day long: once in a while is enough.</summary>
        public const double SecondsBetweenCrops = 1800;

        private readonly Dictionary<DeskNews, (string title, string text)> waiting = new();
        private double next, nextCrops;

        public Func<DeskNews, bool> Wants { get; set; } = kind => DeskSettings.Messages && DeskSettings.Wants(kind);
        public int Waiting => waiting.Count;

        /// <param name="now">Seconds on any clock that only goes forward.</param>
        /// <param name="legendary">It does not wait for its minute.</param>
        /// <param name="title">Another heading than the usual one for this kind.</param>
        public void Add(DeskNews kind, string text, double now, bool legendary = false, string title = null)
        {
            if (string.IsNullOrEmpty(text) || !Wants(kind)) return;
            if (kind == DeskNews.CropsReady)
            {
                if (now < nextCrops) return;
                nextCrops = now + SecondsBetweenCrops;
            }
            waiting[kind] = (title ?? Title(kind), text);
            if (legendary) next = now;
        }

        /// <summary>The message to show now; its text is null when there is none. All that waited goes into one, the most pressing first.</summary>
        public (string title, string text) Take(double now, bool inFront)
        {
            if (inFront) { waiting.Clear(); return default; } // the player sees it all
            if (waiting.Count == 0 || now < next) return default;
            var news = waiting.Where(w => Wants(w.Key)).OrderBy(w => Order(w.Key)).ToList();
            waiting.Clear();
            if (news.Count == 0) return default;
            next = now + SecondsBetween;
            return (news[0].Value.title, string.Join("\n", news.Select(w => w.Value.text)));
        }

        public static string Title(DeskNews kind) => kind switch
        {
            DeskNews.BigFind => "What a find!", DeskNews.FriendsFight => "Your friends call you", DeskNews.WorkStopped => "Your work stopped", _ => "Your crops are in",
        };

        private static int Order(DeskNews kind) => kind switch { DeskNews.BigFind => 0, DeskNews.FriendsFight => 1, DeskNews.WorkStopped => 2, _ => 3 };
    }
}
