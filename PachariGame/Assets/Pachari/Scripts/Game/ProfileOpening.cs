using System;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// A profile that is being opened: it is read, and the time away is counted up, a piece in every frame when it is much.
    /// Until <see cref="Count"/> says that it is over, nobody else may know the session: it is somewhere in the middle of the time away, and
    /// written down now that time would be paid again at the next start. The save on the disk stays the old one until then.
    /// </summary>
    public sealed class ProfileOpening
    {
        /// <summary>A longer gap between two pieces is no slow frame: the app was in the background, the computer slept or the clock was changed.</summary>
        public const int LongestGapSeconds = 60;

        private readonly SkillDatabase database;
        private readonly Func<SaveData> readAgain;
        private GameSession session;
        private AwayNotes notes;
        private GameSession.AwayCount count;
        private DateTime last;

        /// <summary>The finished session; null while it still counts.</summary>
        public GameSession Session { get; private set; }
        public OfflineReport Report { get; private set; }
        public int Slot { get; }
        /// <summary>How much of the time away is counted, from 0 to 1.</summary>
        public float Part => Session != null ? 1 : count.Part;

        /// <param name="readAgain">Reads the save on the disk, for a count that has to start over.</param>
        public ProfileOpening(int slot, SaveData data, SkillDatabase database, DateTime nowUtc, Func<SaveData> readAgain)
        {
            (Slot, this.database, this.readAgain) = (slot, database, readAgain);
            Begin(data, nowUtc);
        }

        private void Begin(SaveData data, DateTime nowUtc)
        {
            session = GameSession.FromSave(Slot, data, database);
            session.Inventory.Marks.TakeSales(); // only what is sold from now on belongs in the welcome summary
            // Pets found and bounties finished while away are listed in the summary: nobody listens yet when they happen.
            notes = new AwayNotes(session);
            last = session.TimeMark.Observe(nowUtc); // a clock put back pays no time twice
            count = session.BeginAway(data.AwaySince(last), last);
        }

        /// <summary>Counts on. True when it is over and the session is ready to be played and saved.</summary>
        /// <param name="nowUtc">The time now, asked once a frame: up to here the time is counted as away, and from here on as played.</param>
        /// <param name="isTimeUp">Null counts everything in one go.</param>
        public bool Count(DateTime nowUtc, Func<bool> isTimeUp)
        {
            if (Session != null) return true;
            var now = session.TimeMark.Observe(nowUtc);
            // A long gap is time away like any other, with the same limit: so all of it is counted anew, from the untouched save.
            if ((now - last).TotalSeconds > LongestGapSeconds && readAgain?.Invoke() is { } data)
            {
                Begin(data, nowUtc);
                now = last;
            }
            last = now;
            if (!count.Count(now, isTimeUp)) return false;
            Report = count.Report;
            notes.Finish(Report);
            var (soldItems, soldGold) = session.Inventory.Marks.TakeSales();
            foreach (var sold in soldItems) Report.AutoSold.Add((sold.Key, sold.Value));
            Report.AutoSoldGold = soldGold;
            Session = session;
            return true;
        }
    }
}
