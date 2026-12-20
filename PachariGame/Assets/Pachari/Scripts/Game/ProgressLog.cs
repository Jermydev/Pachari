using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>What was earned on one day: XP per skill (in the order of the save's list of skills), gold, and seconds played.</summary>
    [Serializable]
    public sealed class ProgressDay
    {
        /// <summary>Days since the first of January 1970, by the player's own clock.</summary>
        public int day;
        public long gold, seconds;
        public List<long> xp = new();
        public long TotalXp => xp.Sum();
    }

    [Serializable]
    public sealed class ProgressSave
    {
        public List<string> skills = new();
        public List<ProgressDay> days = new();
    }

    /// <summary>
    /// A row for each of the last 60 days, for the charts in the You window. It only looks at the totals now and then and
    /// writes down what came on top, so nothing that gives XP or gold has to know about it.
    /// </summary>
    public sealed class ProgressLog
    {
        public const int MostDays = 60;

        private readonly Func<string, long> xpOf;
        private readonly Func<long> gold;
        private readonly Func<double> seconds;
        private readonly IReadOnlyList<string> skillIds;
        private readonly Dictionary<string, long> xpBefore = new(StringComparer.Ordinal);
        private ProgressSave save = new();
        private long goldBefore;
        private double secondsBefore;
        private DateTime before;

        public ProgressLog(IEnumerable<string> skillIds, Func<string, long> xpOf, Func<long> goldEarned, Func<double> secondsPlayed)
        {
            this.skillIds = skillIds.ToList();
            (this.xpOf, gold, seconds) = (xpOf, goldEarned, secondsPlayed);
        }

        public static int DayOf(DateTime local) => (int)(local.Date - new DateTime(1970, 1, 1)).TotalDays;
        public static DateTime DateOf(int day) => new DateTime(1970, 1, 1).AddDays(day);

        /// <summary>From here on everything new counts.</summary>
        public void Start(DateTime local)
        {
            before = local;
            foreach (string id in skillIds) xpBefore[id] = xpOf(id);
            (goldBefore, secondsBefore) = (gold(), seconds());
        }

        /// <summary>
        /// Writes down what came since the last look, on the day of that look. Time away calls this at each midnight, so its
        /// days are right as well.
        /// </summary>
        public void Look(DateTime local)
        {
            if (before == default) { Start(local); return; }
            ProgressDay row = null;
            ProgressDay Row() => row ??= RowFor(DayOf(before));
            foreach (string id in skillIds)
            {
                long now = xpOf(id), more = now - xpBefore[id];
                xpBefore[id] = now;
                if (more <= 0) continue; // falling in a fight takes XP away, that is no progress
                int at = save.skills.IndexOf(id);
                if (at < 0) { at = save.skills.Count; save.skills.Add(id); }
                var xp = Row().xp;
                while (xp.Count <= at) xp.Add(0);
                xp[at] += more;
            }
            long goldNow = gold(), moreGold = goldNow - goldBefore;
            goldBefore = goldNow;
            if (moreGold > 0 || moreGold < 0 && save.days.Count > 0) Row().gold = Math.Max(0, Row().gold + moreGold); // less: a sale was bought back
            long whole = (long)(seconds() - secondsBefore);
            if (whole > 0) { secondsBefore += whole; Row().seconds += whole; }
            before = local;
        }

        private ProgressDay RowFor(int day)
        {
            var last = save.days.Count > 0 ? save.days[^1] : null;
            if (last != null && day <= last.day) return last; // also when the clock was put back
            save.days.Add(last = new ProgressDay { day = day });
            if (save.days.Count > MostDays) save.days.RemoveRange(0, save.days.Count - MostDays);
            return last;
        }

        /// <summary>The last days up to this one, oldest first. A day without play is null.</summary>
        public IReadOnlyList<ProgressDay> Last(int count, DateTime local)
        {
            int today = DayOf(local);
            var rows = new ProgressDay[count];
            foreach (var row in save.days)
                if (row.day > today - count && row.day <= today) rows[row.day - (today - count + 1)] = row;
            return rows;
        }

        public long XpOf(ProgressDay day, string skillId)
        {
            int at = day == null ? -1 : save.skills.IndexOf(skillId);
            return at >= 0 && at < day.xp.Count ? day.xp[at] : 0;
        }

        /// <summary>The day with the most XP; null before there is any.</summary>
        public ProgressDay BestDay => save.days.Where(d => d.TotalXp > 0).OrderByDescending(d => d.TotalXp).FirstOrDefault();

        public ProgressSave Save() => new()
        {
            skills = new List<string>(save.skills),
            days = save.days.Select(d => new ProgressDay { day = d.day, gold = d.gold, seconds = d.seconds, xp = new List<long>(d.xp) }).ToList(),
        };

        public void Restore(ProgressSave saved, DateTime savedLocal)
        {
            save = new ProgressSave();
            if (saved?.skills != null) save.skills.AddRange(saved.skills.Where(s => s != null));
            if (saved?.days != null)
                foreach (var day in saved.days.Where(d => d != null).OrderBy(d => d.day))
                    if (save.days.Count == 0 || save.days[^1].day < day.day)
                        save.days.Add(new ProgressDay { day = day.day, gold = Math.Max(0, day.gold), seconds = Math.Max(0, day.seconds), xp = (day.xp ?? new List<long>()).Select(x => Math.Max(0, x)).ToList() });
            if (save.days.Count > MostDays) save.days.RemoveRange(0, save.days.Count - MostDays);
            Start(savedLocal);
        }
    }
}
