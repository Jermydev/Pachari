using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>The player falls: what it costs, what was missing, and the way back up.</summary>
    public sealed partial class CombatManager
    {
        public long LastDeathXpLoss { get; private set; }
        public string LastDeathSkillId { get; private set; }
        public string LastDeathItemId { get; private set; }

        public void Respawn()
        {
            if (!IsDead) return;
            IsDead = false;
            LeavePlace();
            LastMessage = "You are back on your feet. Your health comes back while you do not fight.";
            Changed?.Invoke();
        }

        private int DeathLoss => System.Math.Max(0, DeathLossPercent?.Invoke() ?? TownBonuses.DeathLossBasePercent);

        /// <summary>
        /// High levels take a day and more, so a share of the level alone would cost most of a night. A fall never takes more
        /// than two hours of the same fight, and less with a Chapel.
        /// </summary>
        private long MostXpLostInAFall =>
            (long)(Pace.style / Pace.seconds * 3600 * MostHoursLostInAFall * DeathLoss / TownBonuses.DeathLossBasePercent);
        public const double MostHoursLostInAFall = 2;

        private void Die(string enemyName)
        {
            if (IsDead) return;
            if (trial) { trialFalls++; playerHealth = PlayerMaximumHealth; return; } // only counted: the run is played to its end
            if (activeDungeon != null) Goals?.Clear(WorkGoals.DungeonId(activeDungeon.Id)); // a fall ends the runs
            if (away != null)
            {
                // Falling while away only ends the fight: no XP and no gear is lost. The health is that of after a fall.
                awayDied = true;
                away.Crushed = WasCrushed;
                if (CurrentEnemy != null) away.EnemyName = CurrentEnemy.DisplayName;
                LastMessage = $"You were defeated by {ItemCatalog.InText(enemyName)} while you were away. Nothing was lost. {WhatWasMissing}".TrimEnd();
                LieDown();
                LeavePlace();
                TakeNextAfterFight();
                Changed?.Invoke();
                return;
            }
            long mostLost = MostXpLostInAFall; // worked out while the fight still counts as running
            LieDown();
            IsDead = true;
            LastDeathSkillId = ActiveSkillId;
            long currentXp = skills.GetXp(ActiveSkillId);
            long levelProgress = currentXp - XpTable.XpForLevel(skills.GetLevel(ActiveSkillId));
            LastDeathXpLoss = System.Math.Min(mostLost, (System.Math.Max(0L, levelProgress) * DeathLoss + 99) / 100);
            LastDeathItemId = null;
            // A newcomer can't lose a worn item: that is how the first sword used to vanish.
            if (equipment != null && skills.GetLevel(ActiveSkillId) >= ItemSafeLevel && Random.Range(0, 5) == 0)
            {
                var candidates = equipment.All.Where(entry => entry.slot != EquipmentSlot.Potion && entry.slot != EquipmentSlot.Ammo &&
                    (entry.skillId == ActiveSkillId || entry.skillId == "combat" || (ActiveSkillId == "melee" && entry.skillId == "defence" && entry.slot == EquipmentSlot.Tool))).ToList();
                if (candidates.Count > 0)
                {
                    var lost = candidates[Random.Range(0, candidates.Count)];
                    // A legendary piece is never lost. When the dice pick one, nothing is, so the other pieces are in no more danger.
                    if (database?.FindItem(lost.itemId)?.GearRarity != GearRarity.Legendary)
                    {
                        LastDeathItemId = lost.itemId;
                        equipment.DestroyEquipped(lost.skillId, lost.slot);
                    }
                }
            }
            if (LastDeathXpLoss > 0) skills.SetXp(ActiveSkillId, currentXp - LastDeathXpLoss);
            LastMessage = $"You were defeated by {ItemCatalog.InText(enemyName)}. {WhatWasMissing}".TrimEnd();
            TakeNextAfterFight();
            Died?.Invoke(LastDeathXpLoss, LastDeathSkillId);
            Changed?.Invoke();
        }

        /// <summary>One hint after a fall: the crushing blow, the potions that ran out, or what helps against the boss.</summary>
        private string WhatWasMissing => WasCrushed ? CrushedText : string.Join(" ", new[] { !IsMakeshift(ActiveSkillId) ? "" : InWords($"You had no {AmmoWord(ActiveSkillId)}, so you did half the damage.", ActiveSkillId), NextPotion != null ? "" : RunPotion == null ? "Your potion slot was empty." : "You had no potions left, and the fight was not over.", RuleAdvice, CurrentEnemy != null ? GuardAdvice(ActiveSkillId, CurrentEnemy) : "" }.Where(t => !string.IsNullOrEmpty(t)));
    }
}
