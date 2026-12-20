using System;
using System.Collections.Generic;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What sharing a camp does for one player's skills, while the others are there:
    ///
    /// Shared XP: while you train, you also learn the skills your campmates train. The shares add up
    /// to <see cref="TotalSharePercent"/>%, split evenly between campmates (2 players 50% each, 3 25%,
    /// 4 16.7%), of the best item YOU have unlocked, whatever item the campmate is on. It is paid as
    /// if you were making that item: each time one would be done you get your share of its XP,
    /// rounded up to a whole number (pine logs give 4 XP, so half is 2 XP every 3 seconds).
    /// The one limit is the campmate's level: if they are lower than you in the skill, it is the
    /// best item THEY have unlocked. So a level 99 power-levels nobody, and a level 1 can't feed a
    /// level 99. Gear, food and events never raise it.
    ///
    /// Working together: in a skill a campmate is training too, you work
    /// <see cref="TogetherSpeedPercent"/>% faster instead, however many of you there are. You also get more XP (CampTraining.Together).
    ///
    /// A campmate counts once they finish something (until then they send level 0), so starting a
    /// craft over and over without ever paying for it teaches nobody.
    ///
    /// Combat and farming get neither: crops grow on their own while a player does other things.
    /// </summary>
    public sealed partial class CampTraining
    {
        public const int TotalSharePercent = 50;
        public const int TogetherSpeedPercent = 5;

        private readonly PlayerSkills skills;
        private readonly SkillDatabase database;
        // The level of each campmate training the skill; 0 until they have finished something.
        private readonly Dictionary<string, List<int>> training = new(StringComparer.Ordinal);
        // How far along the next item is, in seconds.
        private readonly Dictionary<(string skillId, int level), double> progress = new();
        // Finding the best item looks through every recipe, so it is kept.
        private readonly Dictionary<(string skillId, int level), SkillXpRates.Item> bestItems = new();
        private int campmates;

        /// <summary>Raised when the campmates or what they train change.</summary>
        public event Action Changed;

        public CampTraining(PlayerSkills skills, SkillDatabase database)
        {
            this.skills = skills;
            this.database = database;
        }

        /// <summary>Whether campmates can help with this skill at all.</summary>
        public static bool IsShared(string skillId) =>
            !string.IsNullOrEmpty(skillId) && skillId != "farming" && !CombatSkills.Contains(skillId);

        /// <summary>One entry per campmate (not the local player): the skill they train ("" when idle) and their level in it.</summary>
        public void SetCampmates(IReadOnlyList<(string skillId, int level)> mates)
        {
            campmates = mates?.Count ?? 0;
            training.Clear();
            for (int i = 0; i < campmates; i++)
            {
                var (id, level) = mates[i];
                if (!IsShared(id)) continue;
                if (!training.TryGetValue(id, out var levels)) training[id] = levels = new List<int>();
                levels.Add(level);
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// What you learn in this skill while you train another: this much XP, every so many seconds.
        /// Usually one line; more when lower-level campmates each teach a different item.
        /// </summary>
        public List<(int xp, float seconds)> SharedItems(string skillId)
        {
            var items = new List<(int, float)>();
            if (!training.TryGetValue(skillId ?? "", out var levels)) return items;
            int own = skills.GetLevel(skillId);
            for (int i = 0; i < levels.Count; i++)
            {
                if (!Teaches(levels, i, own, out int level, out int teachers)) continue;
                var item = BestItem(skillId, level);
                if (!item.IsNone) items.Add((ShareOf(item, teachers), item.Seconds));
            }
            return items;
        }

        /// <summary>The speed bonus for training this skill alongside a campmate.</summary>
        public int SpeedBonusFor(string skillId) =>
            training.TryGetValue(skillId ?? "", out var levels) && levels.Exists(level => level > 0) ? TogetherSpeedPercent : 0;

        /// <param name="activeSkillId">What the local player is doing, "" when idle: idle players learn
        /// nothing, and neither do those who only have crops growing.</param>
        public void Tick(float deltaSeconds, string activeSkillId)
        {
            if (deltaSeconds <= 0f || training.Count == 0 || string.IsNullOrEmpty(activeSkillId) || activeSkillId == "farming") return;
            foreach (var (skillId, levels) in training)
            {
                if (skillId == activeSkillId) continue;
                int own = skills.GetLevel(skillId);
                for (int i = 0; i < levels.Count; i++)
                {
                    if (!Teaches(levels, i, own, out int level, out int teachers)) continue;
                    var item = BestItem(skillId, level);
                    if (item.IsNone) continue;
                    progress.TryGetValue((skillId, level), out double seconds);
                    seconds += deltaSeconds;
                    long done = (long)Math.Floor(seconds / item.Seconds);
                    progress[(skillId, level)] = seconds - done * (double)item.Seconds;
                    if (done > 0) skills.AddXp(skillId, done * ShareOf(item, teachers));
                }
            }
        }

        /// <summary>
        /// The level campmate <paramref name="index"/> teaches at (theirs or yours, the lower) and how
        /// many teach at it. False if they don't teach, or an earlier campmate already covers that level.
        /// </summary>
        private static bool Teaches(List<int> levels, int index, int own, out int level, out int teachers)
        {
            level = Math.Min(own, levels[index]);
            teachers = 0;
            if (level <= 0) return false;
            for (int i = 0; i < levels.Count; i++)
            {
                if (Math.Min(own, levels[i]) != level) continue;
                if (i < index) return false;
                teachers++;
            }
            return true;
        }

        // Rounded up; the tiny step back keeps an exact 2 from becoming 3.
        private int ShareOf(SkillXpRates.Item item, int teachers) =>
            (int)Math.Ceiling(item.Xp * TotalSharePercent * teachers / (100.0 * campmates) - 1e-6);

        private SkillXpRates.Item BestItem(string skillId, int level)
        {
            if (!bestItems.TryGetValue((skillId, level), out var item))
                bestItems[(skillId, level)] = item = SkillXpRates.BestItem(database?.Get(skillId), level);
            return item;
        }
    }
}
