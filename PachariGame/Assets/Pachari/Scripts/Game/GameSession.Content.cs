using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The solo content that sits beside the core session: running totals, daily bounties, companions and
    /// achievements. They are kept here so GameSession itself only gets a few hook lines.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>Running totals by name. Raids, trading and the town add to their own counters here.</summary>
        public GameStats Stats { get; } = new();
        /// <summary>Today's three small jobs.</summary>
        public DailyBounties Bounties { get; private set; }
        /// <summary>Rare pets found while training, and the one chosen.</summary>
        public Companions Companions { get; set; } // settable so tests can give it known dice
        /// <summary>About 50 goals with small gold rewards; a Steam version can listen through AchievementListeners.</summary>
        public Achievements Achievements { get; private set; }
        private float achievementClock, campClock;
        internal SkillDatabase Skill => skillDatabase;
        private bool achievementsChecked;

        private HashSet<string> bossIds;

        private void WireContent(SkillDatabase database)
        {
            Runner.Completed += (action, completions) =>
            {
                Stats.Add(GameStats.Actions, completions);
                Stats.Add(GameStats.ActionsIn(action?.Skill?.Id), completions);
            };
            Farming.Harvested += (_, quantity) => Stats.Add(GameStats.Harvests, quantity);
            Combat.EnemyDefeated += enemyId =>
            {
                Stats.Add(GameStats.Kills, 1);
                if (IsBoss(database, enemyId)) Stats.Add(GameStats.BossKills, 1);
            };
            Combat.Died += (_, _) => Stats.Add(GameStats.Deaths, 1);
            Goals.Rewarded += _ => Stats.Add(GameStats.CampGoalsDone, 1);

            Bounties = new DailyBounties(Skills, database, Inventory, AddGold);
            Runner.Completed += Bounties.RecordAction;
            Combat.EnemyDefeated += Bounties.RecordKill;
            Bounties.Claimed += job => Stats.Add(job != null ? GameStats.BountiesDone : GameStats.BountyDays, 1);
            Bounties.Tick(DateTime.Now);

            Companions = new Companions(Skills);
            Runner.Completed += (action, completions) => { if (action?.Skill != null) Companions.Work(action.Skill.Id, completions * (double)action.Duration); };
            Combat.EnemyDefeated += enemyId => Companions.Defeat(Combat.ActiveSkillId, EnemyLevelOf(enemyId));
            // Crops left growing count as work: a harvest stands for its growing time, shared by the plots.
            // The harvest event gives the produce, not the rounds: the rounds are worked out from it (a long absence is many rounds).
            Farming.Harvested += (itemId, quantity) => RecordFarmRounds(itemId, EstimateRounds(itemId, quantity));

            Achievements = new Achievements(this, amount => AddGold(amount));
            Quests.Changed += OpenTheHollowThrone;
        }

        /// <summary>Called every frame by the game loop: the date moving on gives new bounties.</summary>
        public void TickContent(float deltaSeconds)
        {
            Bounties.Tick(DateTime.Now);
            // Camp time: minutes spent in the camp with at least one other player.
            if (Goals.InCamp)
            {
                campClock += deltaSeconds;
                if (campClock >= 60f) { Stats.Add(GameStats.CampMinutes, (long)(campClock / 60f)); campClock %= 60f; }
            }
            achievementClock += deltaSeconds;
            if (achievementClock >= 1f || !achievementsChecked)
            {
                achievementClock = 0;
                achievementsChecked = true;
                Achievements.Check();
                OpenTheHollowThrone();
            }
        }


        /// <summary>The Hollow Throne opens once the Act 4 finale has been taken, and stays open after it is filed.</summary>
        private void OpenTheHollowThrone()
        {
            var finale = Quests.GetProgress(Act4Quests.Finale);
            if (finale != null && (finale.accepted || finale.claimed)) Combat.Note(Act4Quests.DungeonOpenRecord);
        }

        private bool IsBoss(SkillDatabase database, string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId) || database == null) return false;
            bossIds ??= new HashSet<string>(database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
                .Where(e => e != null && e.IsBoss).Select(e => e.Id));
            return bossIds.Contains(enemyId);
        }

        /// <summary>
        /// Crops left growing count as work for the farming pet: every finished round stands for its growing time, shared
        /// by the plots. Hook the farming harvest event (crop, rounds) to this; a long time away is many rounds.
        /// </summary>
        public void RecordFarmRounds(string produceItemId, long rounds)
        {
            var crop = Farming.Crops.FirstOrDefault(c => c?.ProduceItem?.Id == produceItemId);
            if (crop == null || rounds <= 0) return;
            Companions.Work("farming", crop.GrowthHours * 3600.0 * rounds / Math.Max(1, Farming.UnlockedPlotCount));
        }

        // Until the harvest event carries the rounds: the produce is the crop's yield times the rounds, plus the gear bonus.
        private long EstimateRounds(string produceItemId, long produced)
        {
            var crop = Farming.Crops.FirstOrDefault(c => c?.ProduceItem?.Id == produceItemId);
            if (crop == null) return 0;
            double each = Math.Max(1, crop.HarvestQuantity) * (1 + Math.Clamp(Equipment.YieldBonusPercent("farming", skillDatabase) + ExtraYieldBonusPercent("farming"), 0, 100) / 100.0);
            return Math.Max(1, (long)Math.Round(produced / each));
        }

        /// <summary>A profile from before the counters existed starts them from the kills the combat records already hold, once.</summary>
        internal void SeedKillsFromRecords()
        {
            long kills = 0, bosses = 0;
            foreach (var pair in Combat.Records)
            {
                if (!IsEnemyId(pair.Key)) continue;
                kills += pair.Value;
                if (IsBoss(skillDatabase, pair.Key)) bosses += pair.Value;
            }
            Stats.RaiseTo(GameStats.Kills, kills);
            Stats.RaiseTo(GameStats.BossKills, bosses);
        }

        private Dictionary<string, int> enemyLevels;
        private int EnemyLevelOf(string id)
        {
            if (enemyLevels == null)
            {
                enemyLevels = new Dictionary<string, int>();
                if (skillDatabase != null)
                    foreach (var enemy in skillDatabase.CombatAreas.SelectMany(a => a.Enemies).Concat(skillDatabase.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))))
                        if (enemy != null) enemyLevels[enemy.Id] = enemy.Level;
            }
            return id != null && enemyLevels.TryGetValue(id, out int level) ? level : 1000;
        }

        private HashSet<string> enemyIds;
        private bool IsEnemyId(string id)
        {
            if (skillDatabase == null || string.IsNullOrEmpty(id)) return false;
            enemyIds ??= new HashSet<string>(skillDatabase.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(skillDatabase.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy))).Where(e => e != null).Select(e => e.Id));
            return enemyIds.Contains(id);
        }

        private void RestoreContent(SaveData data)
        {
            Stats.Restore(data);
            if (data?.gameStats == null || data.gameStats.Count == 0) SeedKillsFromRecords(); // no counters yet: an older profile
            Bounties.Restore(data, DateTime.Now);
            Companions.Restore(data);
            Achievements.Restore(data);
            OpenTheHollowThrone();
        }

        private void SaveContent(SaveData data)
        {
            Stats.Save(data);
            Bounties.Save(data);
            Companions.Save(data);
            Achievements.Save(data);
        }
    }
}

namespace Pachari.Game
{
    /// <summary>
    /// Listens while time away is played out and puts what it found (companions, finished bounties, bounties paid at
    /// a new day) into the welcome back summary, because the screens are not listening yet when it happens.
    /// </summary>
    public sealed class AwayNotes
    {
        private readonly GameSession session;
        private readonly System.Collections.Generic.List<string> pets = new(), jobs = new();

        public AwayNotes(GameSession session)
        {
            this.session = session;
            session.Companions.Found += OnPet;
            session.Bounties.Finished += OnJob;
        }

        private void OnPet(Companion pet) => pets.Add(pet.Id);
        private void OnJob(Bounty bounty) => jobs.Add(BountyCalendar.Describe(bounty));

        public void Finish(Pachari.Save.OfflineReport report)
        {
            session.Companions.Found -= OnPet;
            session.Bounties.Finished -= OnJob;
            if (report == null) return;
            report.PetsFound.AddRange(pets);
            report.BountiesFinished.AddRange(jobs);
            report.BountiesPaid = session.Bounties.LastPaidJobs;
            report.BountyGoldPaid = session.Bounties.LastPaidGold;
        }
    }
}
