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
            Raids.FightStarted += () => Stats.Add(GameStats.RaidsJoined, 1);
            Raids.FightEnded += result => { if (result.Won) Stats.Add(GameStats.RaidsWon, 1); };

            Bounties = new DailyBounties(Skills, database, Inventory, AddGold);
            Runner.Completed += Bounties.RecordAction;
            Combat.EnemyDefeated += Bounties.RecordKill;
            Bounties.Claimed += job => Stats.Add(job != null ? GameStats.BountiesDone : GameStats.BountyDays, 1);
            Bounties.Tick(DateTime.Now);

            Companions = new Companions(Skills);
            Runner.Completed += (action, completions) => { if (action?.Skill != null) Companions.Work(action.Skill.Id, completions * (double)action.Duration); };
            Combat.EnemyDefeated += _ => Companions.Defeat(Combat.ActiveSkillId);
            // Crops left growing count as work: a harvest stands for its growing time, shared by the plots.
            Farming.Harvested += (itemId, _) =>
            {
                var crop = Farming.Crops.FirstOrDefault(c => c?.ProduceItem?.Id == itemId);
                if (crop != null) Companions.Work("farming", crop.GrowthHours * 3600.0 / Math.Max(1, Farming.UnlockedPlotCount));
            };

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

        private void RestoreContent(SaveData data)
        {
            Stats.Restore(data);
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
