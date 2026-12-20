using System;
using System.Collections.Generic;

namespace Pachari.Online
{
    /// <summary>
    /// What arrives from the other players, on its way to the game. Steam brings messages and the news of who joined on two
    /// different roads, so the first words of a new friend can be here before the friend is: they wait a moment and then come
    /// in the order they were sent. And one message that goes wrong somewhere never stops the ones after it.
    /// </summary>
    public sealed class LobbyInbox
    {
        public const float EarlySeconds = 10f;
        public const int MostEarly = 100;
        /// <summary>In letters. The longest real message, the raid board or a friend's card, is far below this.</summary>
        public const int LongestMessage = 100_000;

        private readonly Func<ulong, bool> isMember;
        private readonly Func<Action<ulong, string>> listeners;
        private readonly Action<Exception> report;
        private readonly List<(ulong from, string text, float age)> early = new();

        /// <param name="listeners">Who hears the messages now (the lobby's MessageReceived).</param>
        /// <param name="report">Something went wrong in one of them.</param>
        public LobbyInbox(Func<ulong, bool> isMember, Func<Action<ulong, string>> listeners, Action<Exception> report)
        {
            this.isMember = isMember;
            this.listeners = listeners;
            this.report = report;
        }

        public void Receive(ulong from, string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > LongestMessage) return;
            if (isMember(from))
            {
                if (early.Count > 0) HandOverEarly();
                Hand(from, text);
            }
            else if (early.Count < MostEarly) early.Add((from, text, 0f));
        }

        /// <summary>Call after the game has heard who is in the camp now.</summary>
        public void MembersChanged()
        {
            if (early.Count > 0) HandOverEarly();
        }

        public void Tick(float deltaSeconds)
        {
            for (int i = early.Count - 1; i >= 0; i--)
            {
                var (from, text, age) = early[i];
                if ((age += deltaSeconds) > EarlySeconds) early.RemoveAt(i); else early[i] = (from, text, age);
            }
        }

        /// <summary>The camp is over: what was sent to it is for nobody now.</summary>
        public void Clear() => early.Clear();

        private void HandOverEarly()
        {
            var now = early.FindAll(e => isMember(e.from));
            if (now.Count == 0) return;
            early.RemoveAll(e => isMember(e.from));
            foreach (var (from, text, _) in now) if (isMember(from)) Hand(from, text); // one of them may have closed the camp
        }

        private void Hand(ulong from, string text)
        {
            if (listeners() is not { } all) return;
            foreach (Action<ulong, string> listener in all.GetInvocationList())
                try { listener(from, text); }
                catch (Exception e) { report?.Invoke(e); }
        }
    }
}
