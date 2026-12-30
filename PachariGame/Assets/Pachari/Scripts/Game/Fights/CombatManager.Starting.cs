using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>A fight begins, ends, and goes on where it was when the game was closed.</summary>
    public sealed partial class CombatManager
    {
        public bool StartAreaCombat(CombatAreaDefinition area, CombatEnemyDefinition enemy, string skillId)
        {
            if (area == null || enemy == null) return false;
            if (!area.Enemies.Contains(enemy)) { LastMessage = "That enemy is not at this place."; Changed?.Invoke(); return false; }
            string style = ValidStyle(skillId);
            if (!CanEnter(area.RequiredLevel, style)) { LastMessage = $"This place needs {StyleName(style)} level {area.RequiredLevel}."; Changed?.Invoke(); return false; }
            if (!CanEnter(enemy.Level, style)) { LastMessage = $"This enemy needs {StyleName(style)} level {enemy.Level}."; Changed?.Invoke(); return false; }
            if (Gate(area.Id) is { Length: > 0 } gate) { LastMessage = gate; Changed?.Invoke(); return false; }
            if (!FlushPendingLoot()) { LastMessage = "Free a bank slot to collect your pending combat loot first."; Changed?.Invoke(); return false; }
            if (!HasRequiredWeapon(style) && !PutOnWeapon(style)) { LastMessage = WeaponPlaces.Needed(database, style); Changed?.Invoke(); return false; }
            runner?.Stop();
            TakeNext();
            activeArea = area; activeDungeon = null; ActiveSkillId = ValidStyle(skillId);
            float wait = TakeHealthAlong();
            Meet(enemy, wait);
            IsActive = true;
            LastMessage = wait > 0 ? $"Waiting for {ItemCatalog.InText(enemy.DisplayName)} to return." : $"Fighting {ItemCatalog.InText(enemy.DisplayName)} in {area.DisplayName}.";
            LastFight = (ActiveSkillId, enemy, null);
            Goals?.Started(WorkGoals.FightId(enemy.Id));
            Changed?.Invoke(); return true;
        }

        public bool StartDungeon(DungeonDefinition dungeon, string skillId)
        {
            if (dungeon == null || dungeon.Waves.Count == 0 || dungeon.Chest == null) return false;
            if (WhyNotDungeon(dungeon, skillId) is { Length: > 0 } why) { LastMessage = why; Changed?.Invoke(); return false; }
            FlushPendingLoot(); // there is room for all of it
            runner?.Stop();
            TakeNext();
            EnterDungeon(dungeon, skillId);
            Haul = NewHaul(dungeon);
            Goals?.Started(WorkGoals.DungeonId(dungeon.Id));
            LastMessage = $"You enter {ItemCatalog.DungeonInText(dungeon.DisplayName)} · wave 1 of {dungeon.Waves.Count}.";
            Changed?.Invoke(); return true;
        }

        /// <summary>The player runs away: by the button, or because they begin other work. There is no pause: the next fight begins from the start.</summary>
        public void Stop()
        {
            if (!IsActive) return;
            LastMessage = activeDungeon != null ? $"You ran away from {ItemCatalog.DungeonInText(activeDungeon.DisplayName)}." : enemyHealth > 0 ? $"You ran away from {ItemCatalog.InText(EnemyName)}." : "The fight is over.";
            EndFight();
            Changed?.Invoke();
        }

        /// <summary>What the button does, for its tooltip.</summary>
        public string RunAwayText => activeDungeon != null ? "You keep your health, but the dungeon begins again at its first wave." : "You keep your health, but the enemy is back at full health next time.";

        /// <summary>The last fight once more, from its beginning. False when it can not be fought now; the message says why.</summary>
        public bool FightAgain()
        {
            var (style, enemy, dungeon) = LastFight;
            if (dungeon != null) return StartDungeon(dungeon, style);
            var area = enemy == null ? null : database?.CombatAreas.FirstOrDefault(a => a != null && a.Enemies.Contains(enemy));
            return area != null && StartAreaCombat(area, enemy, style);
        }

        /// <summary>
        /// Into a raid, a dungeon together or the tower: out of the own fight. That one begins again by itself afterwards, but nobody stands still for it: the enemy
        /// is back at full health, and a dungeon is at its first wave.
        /// </summary>
        internal void LeaveForAnotherFight()
        {
            if (!IsActive || CurrentEnemy == null) return;
            TakeNext();
            if (activeDungeon != null)
            {
                if (IsBetweenRuns) return; // the next run has not begun
                waveIndex = 0;
                enemiesLeftInWave = activeDungeon.Waves[0].Count;
                if (queuedRespawnEnemy != null) queuedRespawnEnemy = activeDungeon.Waves[0].Enemy;
                else SpawnEnemy(activeDungeon.Waves[0].Enemy, trackEncounter: false);
            }
            else if (enemyHealth > 0)
            {
                enemyHealth = CurrentEnemy.MaximumHealth;
                playerAttackTimer = enemyAttackTimer = 0;
                StartOver();
            }
            Changed?.Invoke();
        }

        /// <summary>Writes the stances and the fight that is running, so it can carry on after a restart.</summary>
        public void SaveFight(SaveData data)
        {
            SaveStances(data);
            SaveTypes(data);
            SaveNext(data);
            data.onlyWornPotion = !OtherPotions;
            data.lastFightStyle = LastFight.style;
            data.lastFightEnemyId = LastFight.enemy?.Id;
            data.lastFightDungeonId = LastFight.dungeon?.Id;
            SaveHealth(data);
            if (!IsActive || CurrentEnemy == null) return;
            data.fightStyle = ActiveSkillId;
            data.fightAreaId = activeArea?.Id;
            data.fightDungeonId = activeDungeon?.Id;
            data.runHaul = activeDungeon != null && Haul != null ? Haul : new Save.RunHaul();
            data.fightEnemyId = CurrentEnemy.Id;
            data.fightWave = waveIndex;
            data.fightEnemiesLeft = enemiesLeftInWave;
            data.fightHealth = playerHealth;
            data.fightAwaitingRespawn = IsEnemyRespawning;
            data.fightGolden = IsGolden || goldenNext != null;
        }

        /// <summary>Puts the saved stances back and, when a fight was running, carries on with it. False if there was none
        /// or it can no longer be fought (a changed level, a missing weapon).</summary>
        public bool RestoreFight(SaveData data)
        {
            RestoreStances(data);
            RestoreTypes(data);
            RestoreNext(data);
            OtherPotions = !data.onlyWornPotion;
            RestoreLastFight(data);
            bool goesOn = GoOnWith(data);
            TakeNext(onlyFree: true); // chosen in a raid or a climb, or for a fight that can not go on: nothing of these is saved
            return goesOn;
        }

        private bool GoOnWith(SaveData data)
        {
            if (database == null || string.IsNullOrEmpty(data.fightStyle)) return false;
            string style2 = ValidStyle(data.fightStyle);
            CombatEnemyDefinition enemy;
            CombatAreaDefinition area = null;
            DungeonDefinition dungeon = null;
            if (!string.IsNullOrEmpty(data.fightDungeonId))
            {
                dungeon = database.Dungeons.FirstOrDefault(d => d != null && d.Id == data.fightDungeonId);
                if (dungeon == null || data.fightWave < 0 || data.fightWave >= dungeon.Waves.Count) return false;
                enemy = dungeon.Waves[data.fightWave].Enemy;
                if (!CanEnter(dungeon.RecommendedLevel, style2)) return false;
            }
            else
            {
                area = database.CombatAreas.FirstOrDefault(a => a != null && a.Id == data.fightAreaId);
                enemy = area?.Enemies.FirstOrDefault(e => e != null && e.Id == data.fightEnemyId);
                if (enemy == null || !CanEnter(area.RequiredLevel, style2) || !CanEnter(enemy.Level, style2)) return false;
            }
            if (!HasRequiredWeapon(style2)) return false;
            activeArea = area; activeDungeon = dungeon; ActiveSkillId = style2;
            LastFight = (style2, dungeon != null ? null : enemy, dungeon);
            if (dungeon != null) Haul = data.runHaul?.dungeonId == dungeon.Id ? data.runHaul : NewHaul(dungeon);
            IsDead = false; LastDeathXpLoss = 0; LastDeathSkillId = null;
            queuedRespawnEnemy = null; enemyRespawnRemaining = 0; potionCooldown = 0;
            if (dungeon != null)
            {
                waveIndex = data.fightWave;
                enemiesLeftInWave = Mathf.Clamp(data.fightEnemiesLeft, 1, dungeon.Waves[waveIndex].Count);
            }
            playerHealth = Mathf.Clamp(data.fightHealth, 1, PlayerMaximumHealth);
            isResting = false;
            goldenNext = data.fightGolden ? enemy.Id : null;
            SpawnEnemy(enemy, trackEncounter: data.fightAwaitingRespawn || data.statistics == null || data.version < SaveData.StatisticsVersion);
            IsActive = true;
            LastMessage = $"Fighting {ItemCatalog.InText(enemy.DisplayName)} in {(activeDungeon != null ? ItemCatalog.DungeonInText(ActiveLocationName) : ActiveLocationName)}.";
            return true;
        }

        private string ValidStyle(string id) => id == "ranged" || id == "magic" ? id : "melee";

        // Bows and staffs have no fight without one, so the best weapon in the bank goes on by itself.
        private bool PutOnWeapon(string style)
        {
            var best = inventory?.Slots.Select(id => database?.FindItem(id))
                .Where(i => i != null && i.CombatPower > 0 && i.EquipmentSkillId == style && i.Fits(style, EquipmentSlot.Tool) && i.RequiredSkillLevel <= EquipLevel(style, i))
                .OrderByDescending(GearPath.Worth).FirstOrDefault(); // a staff and the wand of its level have the same power
            return best != null && TryEquipItem(style, EquipmentSlot.Tool, best) && HasRequiredWeapon(style);
        }

        private bool HasRequiredWeapon(string style)
        {
            if (style == "melee") return true; // unarmed melee is the entry-level fallback
            var weapon = WornNow(style, EquipmentSlot.Tool);
            return weapon != null && weapon.Fits(style, EquipmentSlot.Tool) && weapon.CombatPower > 0
                && (style != "magic" || weapon.EquipmentSkillId == "magic");
        }
    }
}
