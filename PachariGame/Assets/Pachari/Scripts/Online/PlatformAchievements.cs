using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;

namespace Pachari.Online
{
    /// <summary>
    /// Passes earned achievements on to the platform. They are earned per profile but belong to the player there, so
    /// any profile counts. When a profile opens, everything it already has is checked too: that catches up on
    /// achievements earned without Steam, on an older version, or before Steam knew them.
    /// </summary>
    public sealed class PlatformAchievements : IAchievementListener, IDisposable
    {
        public const float RetrySeconds = 60f;

        private readonly HashSet<string> waiting = new(StringComparer.Ordinal);
        private readonly HashSet<string> settled = new(StringComparer.Ordinal); // there already, or unknown there
        private IPlatformService platform = new NoPlatform();
        private GameSession session;
        private bool unsent;
        private float wait;

        public int WaitingCount => waiting.Count;

        public PlatformAchievements() => AchievementListeners.Add(this);
        public void Dispose() => AchievementListeners.Remove(this);

        public void Bind(IPlatformService service)
        {
            platform = service ?? new NoPlatform();
            settled.Clear();
            wait = 0;
            CatchUp();
        }

        public void SetSession(GameSession open)
        {
            if (session == open) return;
            session = open;
            CatchUp();
        }

        public void OnAchievementEarned(string steamId, string name) => Want(steamId);

        private void CatchUp()
        {
            if (session == null) return;
            foreach (var achievement in AchievementCatalog.All)
                if (session.Achievements.IsEarned(achievement.Id)) Want(achievement.SteamId);
        }

        private void Want(string id) { if (!settled.Contains(id)) waiting.Add(id); }

        public void Tick(float deltaSeconds)
        {
            if (wait > 0) { wait -= deltaSeconds; return; }
            if (!platform.IsReady || (waiting.Count == 0 && !unsent)) return;
            foreach (string id in waiting.ToArray())
            {
                // An id the platform refuses is not on its page (as on Valve's test app): asking again would not help.
                if (!platform.HasAchievement(id) && platform.GiveAchievement(id)) unsent = true;
                settled.Add(id);
                waiting.Remove(id);
            }
            if (unsent && platform.SendAchievements()) unsent = false;
            if (unsent) wait = RetrySeconds;
        }
    }
}
