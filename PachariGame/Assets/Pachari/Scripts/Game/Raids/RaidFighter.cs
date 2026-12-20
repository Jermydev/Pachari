using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum RaidStrike { Hit, Blow, Blocked, Healed, Dodged, Barrier }

    /// <summary>How the fight stands at this moment, as far as one player's own blows are concerned.</summary>
    public readonly struct RaidMoment
    {
        public readonly CombatEnemyDefinition Foe;
        /// <summary>How much of a hit gets through (the boss's temper).</summary>
        public readonly double DamageTaken;
        /// <summary>How hard the boss hits, as a multiple of its normal blow.</summary>
        public readonly double BlowStrength;
        /// <summary>Another number is another enemy: a mage's barrier is full again for it.</summary>
        public readonly int Enemy;

        public RaidMoment(CombatEnemyDefinition foe, double damageTaken, double blowStrength, int enemy = 0)
        {
            Foe = foe; DamageTaken = damageTaken; BlowStrength = blowStrength; Enemy = enemy;
        }
    }

    /// <summary>
    /// The local player's part in a raid: their hits, the boss's blows on them, their potions and their style. Every
    /// player's own game runs this for itself and tells the host the damage done. Nothing is lost by falling.
    /// </summary>
    public sealed partial class RaidFighter
    {
        public static readonly string[] Styles = { "melee", "ranged", "magic" };
        private const float Step = .25f;
        /// <summary>A frozen game catches up on this much at most.</summary>
        private const float LongestTick = 10f;

        private readonly CombatManager combat;
        private readonly Inventory inventory;
        private readonly SkillDatabase database;
        private readonly Random random;
        private readonly Dictionary<string, double> damageByStyle = new();
        private readonly MagicBarrier barrier = new();
        private double hitTimer, blowTimer, potionWait;
        private int enemy;
        private bool lastStandUsed;

        /// <summary>The player hit, was hit, blocked, dodged or drank, and how much it was. Only for showing it.</summary>
        public event Action<RaidStrike, int> Struck;

        public RaidBoss Boss { get; }
        public int FightId { get; }
        /// <summary>Tells this stay in the fight from an earlier one, for the host's counting.</summary>
        public int Stint { get; }
        public string Style { get; private set; }
        public float SwitchSecondsLeft { get; private set; }
        public int Health { get; private set; }
        public int MaximumHealth => combat.PlayerMaximumHealth;
        /// <summary>A mage's magic barrier, as in any fight; 0 in another style.</summary>
        public int MaximumBarrier => combat.MaximumBarrierFor(Style);
        public int Barrier => IsDown ? 0 : barrier.Left(MaximumBarrier);
        public bool IsDown => Health <= 0;
        /// <summary>At the giant: seconds until a fallen player stands up again.</summary>
        public float PauseLeft { get; private set; }
        public double Damage { get; private set; }
        public int PotionsUsed { get; private set; }
        public int LastHit { get; private set; }
        public int LastBlow { get; private set; }
        public int Falls { get; private set; }
        public double SecondsStanding { get; private set; }
        public double DamageWith(string style) => damageByStyle.TryGetValue(style, out double damage) ? damage : 0;

        /// <summary><paramref name="wounds"/>: the health and pause from an earlier stay at the giant, when those still count.</summary>
        public RaidFighter(GameSession session, SkillDatabase database, RaidBoss boss, int fightId, string style, Random random = null,
            (int health, float pause)? wounds = null)
        {
            combat = session.Combat; inventory = session.Inventory; this.database = database;
            Boss = boss; FightId = fightId;
            this.random = random ?? new Random();
            Stint = this.random.Next(1, int.MaxValue);
            Style = combat.CanFightWith(style) && Array.IndexOf(Styles, style) >= 0 ? style : "melee";
            Health = Math.Min(MaximumHealth, wounds?.health ?? MaximumHealth);
            PauseLeft = IsDown ? wounds?.pause ?? 0 : 0;
        }

        /// <summary>Changes the fighting style. The player doesn't hit for a moment while they change weapons.</summary>
        public bool SwitchTo(string style)
        {
            if (style == Style || Array.IndexOf(Styles, style) < 0 || !combat.CanFightWith(style)) return false;
            Style = style;
            SwitchSecondsLeft = RaidCatalog.StyleSwitchSeconds;
            hitTimer = 0;
            return true;
        }

        /// <summary>Stops fighting a raid: the same as falling.</summary>
        public void GiveUp() => Health = 0;

        public void Tick(float deltaSeconds, RaidMoment now)
        {
            deltaSeconds = Math.Min(deltaSeconds, LongestTick);
            if (enemy != now.Enemy) { barrier.Fill(); lastStandUsed = false; }
            enemy = now.Enemy;
            for (; deltaSeconds > 0; deltaSeconds -= Step) Advance(Math.Min(Step, deltaSeconds), now);
        }

        private void Advance(float seconds, RaidMoment now)
        {
            if (IsDown)
            {
                if (PauseLeft <= 0) return; // out until the raid ends
                PauseLeft = Math.Max(0, PauseLeft - seconds);
                if (PauseLeft > 0) return;
                Health = MaximumHealth;
                hitTimer = blowTimer = 0;
                barrier.Fill();
                return;
            }
            SecondsStanding += seconds;
            potionWait = Math.Max(0, potionWait - seconds);
            blowTimer += seconds;
            barrier.Recover(seconds);
            if (blowTimer >= now.Foe.AttackInterval)
            {
                blowTimer -= now.Foe.AttackInterval;
                TakeBlow(now);
                if (IsDown) return;
            }
            if (potionWait <= 0 && Health <= combat.AutoPotionHealth) Drink();
            if (SwitchSecondsLeft > 0) { SwitchSecondsLeft = Math.Max(0, SwitchSecondsLeft - seconds); return; }
            hitTimer += seconds;
            float every = combat.RaidHitSeconds(Style);
            if (hitTimer < every) return;
            hitTimer -= every;
            Hit(now);
        }

        private void Hit(RaidMoment now)
        {
            if (!combat.CanFightWith(Style)) return;
            LastHit = Math.Max(1, (int)Math.Round(combat.RaidHit(now.Foe, Style) * now.DamageTaken) * combat.LuckyHits(Style, random.Next));
            combat.UseRaidAmmo(Style);
            Damage += LastHit;
            damageByStyle[Style] = DamageWith(Style) + LastHit;
            Struck?.Invoke(RaidStrike.Hit, LastHit);
        }

        private void TakeBlow(RaidMoment now)
        {
            LastBlow = 0;
            // The same rules as in any fight: a knight blocks, an archer dodges and shoots sooner, a mage has the barrier.
            if (random.Next(100) < combat.BlockChanceFor(Style) + combat.EvasionFor(Style))
            {
                bool dodged = Style == "ranged";
                if (dodged && SwitchSecondsLeft <= 0) hitTimer += combat.RaidHitSeconds(Style) * ClassDefence.QuickShot;
                Struck?.Invoke(dodged ? RaidStrike.Dodged : RaidStrike.Blocked, 0);
                return;
            }
            int blow = Math.Max(1, (int)Math.Round(combat.IncomingDamageFrom(now.Foe, Style) * now.BlowStrength));
            blow = combat.AtLowHealth(blow, Style, Health);
            int held = barrier.Take(blow, MaximumBarrier);
            LastBlow = blow - held;
            // A ring that catches its wearer: once for each enemy.
            if (LastBlow >= Health && !lastStandUsed && combat.GearPerkFor(Style, GearPerk.LastStand) > 0) { lastStandUsed = true; LastBlow = Health - 1; }
            Health = Math.Max(0, Health - LastBlow);
            if (held > 0) Struck?.Invoke(RaidStrike.Barrier, held);
            if (LastBlow > 0) Struck?.Invoke(RaidStrike.Blow, LastBlow);
            if (!IsDown) return;
            Falls++;
            potionWait = 0;
            SwitchSecondsLeft = 0;
            if (Boss.IsGiant) PauseLeft = RaidCatalog.GiantPauseSeconds;
        }

        /// <summary>The same as in any fight: one potion (or healing food) at a time, then a short wait.</summary>
        /// <summary>The player asks for a potion now: the same potion and the same wait as the automatic one. Says what happened.</summary>
        public string DrinkNow()
        {
            if (IsDown) return "You have fallen. A potion does not help any more.";
            if (Health >= MaximumHealth) return "Your health is full.";
            if (potionWait > 0) return "Wait a moment before the next potion.";
            int used = PotionsUsed, before = (int)Health;
            Drink();
            return PotionsUsed > used ? $"You drank a potion and got {(int)Health - before} health." : "You have no potion ready. Put one in the potion slot on a combat page.";
        }

        private void Drink()
        {
            var potion = database.FindItem(combat.GetEquippedItemId("combat", EquipmentSlot.Potion));
            if (potion == null || potion.HealingAmount <= 0 || inventory.Count(potion.Id) < 1) return;
            int spare = combat.GearPerkFor(Style, GearPerk.PotionSave);
            if ((spare <= 0 || random.Next(100) >= spare) && !inventory.TryRemove(potion.Id, 1)) return;
            int before = Health;
            Health = Math.Min(MaximumHealth, Health + potion.HealingAmount + potion.HealingAmount * combat.GearPerkFor(Style, GearPerk.PotionHeal) / 100);
            potionWait = CombatManager.PotionCooldownSeconds;
            PotionsUsed++;
            Struck?.Invoke(RaidStrike.Healed, Health - before);
        }
    }
}
