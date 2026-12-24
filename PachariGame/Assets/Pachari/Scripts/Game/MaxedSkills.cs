using System;
using System.Collections.Generic;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One skill at level 99: when, after how much work, and whether its party was held.</summary>
    [Serializable]
    public sealed class MaxedSkill
    {
        public string skill;
        public long utcTicks;
        /// <summary>The time spent on the skill until then, in seconds.</summary>
        public double seconds;
        public bool celebrated;

        public DateTime Utc => new(Math.Clamp(utcTicks, 0, DateTime.MaxValue.Ticks), DateTimeKind.Utc);
    }

    /// <summary>
    /// Remembers when each skill reached level 99, so its party (MainScreenController.SkillParty) can wait for a good
    /// moment, also until the next start of the game, and its card can be looked at again. Every skill is noted once: a
    /// level lost by falling and won back is no second party. Skills that were at 99 before this existed have no card.
    /// </summary>
    public sealed class MaxedSkills
    {
        private readonly List<MaxedSkill> all = new();
        public IReadOnlyList<MaxedSkill> All => all;

        /// <summary>A skill just reached level 99.</summary>
        public event Action<MaxedSkill> Reached;

        public MaxedSkill Of(string skillId) => all.Find(m => m.skill == skillId);

        /// <summary>The first one whose party has not been held yet, or null.</summary>
        public MaxedSkill Waiting => all.Find(m => !m.celebrated);

        internal void OnXp(string skillId, int oldLevel, int newLevel, double secondsSoFar)
        {
            if (oldLevel >= XpTable.MaxLevel || newLevel < XpTable.MaxLevel || Of(skillId) != null) return;
            var made = new MaxedSkill { skill = skillId, utcTicks = DateTime.UtcNow.Ticks, seconds = secondsSoFar };
            all.Add(made);
            Reached?.Invoke(made);
        }

        /// <summary>A skill that was reset has no card of level 99 any more, and reaching it again is a party again.</summary>
        internal void Forget(string skillId) => all.RemoveAll(m => m.skill == skillId);

        internal void Save(SaveData data)
        {
            foreach (var m in all) data.maxedSkills.Add(new MaxedSkill { skill = m.skill, utcTicks = m.utcTicks, seconds = m.seconds, celebrated = m.celebrated });
        }

        /// <summary>Also forgets what was noted while the save's XP was put in: that was no new level.</summary>
        internal void Restore(SaveData data)
        {
            all.Clear();
            if (data?.maxedSkills == null) return;
            foreach (var m in data.maxedSkills)
                if (m != null && !string.IsNullOrEmpty(m.skill) && Of(m.skill) == null)
                    all.Add(new MaxedSkill { skill = m.skill, utcTicks = Math.Max(0, m.utcTicks), seconds = ProfileStatistics.ValidSeconds(m.seconds), celebrated = m.celebrated });
        }

        /// <summary>
        /// When in a stretch of even work a skill reached level 99, as a part of it (0 to 1). Work while away is worked out
        /// at once, so the moment has to be found afterwards.
        /// </summary>
        public static double PartUntil99(long xpBefore, long gained) =>
            gained <= 0 ? 1 : Math.Clamp((XpTable.XpForLevel(XpTable.MaxLevel) - xpBefore) / (double)gained, 0, 1);
    }

    public partial class GameSession
    {
        /// <summary>The skills at level 99, for their parties and cards.</summary>
        public MaxedSkills Maxed { get; } = new();

        private void WireMaxedSkills() => Skills.XpChanged += (skill, before, now) =>
        {
            if (now >= XpTable.MaxLevel && before < now) Maxed.OnXp(skill, before, now, WorkedSeconds(skill));
        };

        private double WorkedSeconds(string skillId)
        {
            var stats = Statistics.ForSkill(skillId);
            return stats.OnlineSeconds + stats.OfflineSeconds;
        }

        /// <summary>The XP and time of every skill before time away is worked out; call the result when that is done.</summary>
        private Action<OfflineReport, DateTime> WatchMaxedWhileAway(DateTime fromUtc)
        {
            int known = Maxed.All.Count;
            var before = new Dictionary<string, (long xp, double seconds)>();
            foreach (var pair in Skills.All) before[pair.Key] = (pair.Value, WorkedSeconds(pair.Key));
            var earned = new Dictionary<string, long>();
            void Earn(string skill, long xp) => earned[skill] = earned.TryGetValue(skill, out long sum) ? sum + xp : xp;
            Skills.XpOffered += Earn;
            return (report, nowUtc) =>
            {
                Skills.XpOffered -= Earn;
                for (int i = known; i < Maxed.All.Count; i++)
                {
                    var made = Maxed.All[i];
                    report.MaxedSkills.Add(made.skill);
                    before.TryGetValue(made.skill, out var start);
                    earned.TryGetValue(made.skill, out long gained);
                    double part = MaxedSkills.PartUntil99(start.xp, gained);
                    // Work that stopped early was over by then; crops and the camp go on all the time.
                    double ran = report.Action?.Skill?.Id == made.skill ? report.TimeActive.TotalSeconds
                        : report.Fight != null && (report.Fight.Style == made.skill || made.skill == "defence") ? report.Fight.SecondsFought : 0;
                    double at = part * (ran > 0 ? ran : report.TimeApplied.TotalSeconds);
                    made.utcTicks = Math.Min(nowUtc.Ticks, fromUtc.AddSeconds(at).Ticks);
                    made.seconds = start.seconds + (ran > 0 ? at : 0);
                }
            };
        }
    }
}
