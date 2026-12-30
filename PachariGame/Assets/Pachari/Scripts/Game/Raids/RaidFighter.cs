using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum RaidStrike { Hit, Blow, Blocked, Healed, Dodged, Barrier, Special, Wound, Move, Cloud, Withstood, StruckBack, Missed }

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

        /// <summary>The part of its health the enemy has left: some change at half of it (SecondForms).</summary>
        public readonly double FoeHealth;

        public RaidMoment(CombatEnemyDefinition foe, double damageTaken, double blowStrength, int enemy = 0, double foeHealth = 1)
        {
            Foe = foe; DamageTaken = damageTaken; BlowStrength = blowStrength; Enemy = enemy; FoeHealth = foeHealth;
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
        private readonly Dictionary<(string style, Stance stance), double> damageByStance = new();
        private readonly Dictionary<string, double> mealByStyle = new(); // damage times the percent of the meal that worked then
        private readonly Dictionary<string, double> xpBonus = new(); // the same with everything that adds XP, and for Defense
        private readonly MagicBarrier barrier = new();
        private readonly SpecialFight special;
        private double hitTimer, blowTimer, potionWait;
        private int enemy;
        private string foeId;
        private bool lastStandUsed;
        private BossRule rule;

        /// <summary>The player hit, was hit, blocked, dodged or drank, and how much it was. Only for showing it.</summary>
        public event Action<RaidStrike, int> Struck;
        /// <summary>A heavy blow got through to this player (see CombatManager.HeavyBlowHit). Every player's own computer works out their own blows.</summary>
        public event Action<BossMove> HeavyBlowHit;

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
        /// <summary>What the roles of the group do for this player; nothing without any.</summary>
        public GroupBoost Group { get; set; }
        public int PotionsUsed { get; private set; }
        public int LastHit { get; private set; }
        public int LastBlow { get; private set; }
        private string lastBlowEnded = "none yet";
        /// <summary>The same in words for the screen: a number, or what kept it off.</summary>
        public string LastBlowText => LastBlow <= 0 ? lastBlowEnded : WasCrushed ? $"crushing blow, {LastBlow:N0}" : LastBlow.ToString("N0");
        /// <summary>The last blow took all health, because the armour is far too weak.</summary>
        public bool WasCrushed { get; private set; }
        /// <summary>The special attacks of this fight, and the last one that went off.</summary>
        public SpecialFight Special => special;
        public SpecialAttack LastSpecial { get; private set; }
        /// <summary>The boss's moves against this player, and the last one that landed.</summary>
        public BossMoveClock Moves { get; } = new();
        public BossMove LastMove { get; private set; }
        /// <summary>What the enemy has become, or null while it is as it came.</summary>
        public SecondForm Form { get; private set; }
        private float stillFor;
        /// <summary>This player neither hits nor is hit for so long, while the change of the enemy is shown. Everyone's own game waits, and the group loses nothing by it.</summary>
        public void StandStill(float seconds) => stillFor = seconds;
        /// <summary>The rule of a dungeon's boss while it costs this player something, else null.</summary>
        public BossRule Rule => rule;
        /// <summary>The move that is on its way and the seconds left, or null when none is near.</summary>
        public (BossMove move, double seconds) Warning
        {
            get
            {
                if (IsDown) return (null, 0);
                var (move, seconds, _) = Moves.Warning(blowTimer);
                return (move, seconds);
            }
        }
        /// <summary>How full one is, from 0 to 1.</summary>
        public double SpecialCharge(SpecialAttack attack) => attack?.Style == Style && !IsDown ? special.ShownCharge(attack, hitTimer) : special.ChargeOf(attack);
        public int Falls { get; private set; }
        public double SecondsStanding { get; private set; }
        public double DamageWith(string style) => damageByStyle.TryGetValue(style, out double damage) ? damage : 0;
        /// <summary>The XP a meal adds to what was done with this style, in percent: it counts for the hits it was there for.</summary>
        public double MealXpWith(string style) => DamageWith(style) is > 0 and var all ? mealByStyle.GetValueOrDefault(style) / all : 0;
        /// <summary>Everything that adds to the XP of a style or of Defense, the meal too, in percent: it counts for the hits it was there for.</summary>
        public double XpBonusWith(string skillId) =>
            (skillId == "defence" ? Damage : DamageWith(skillId)) is > 0 and var all ? xpBonus.GetValueOrDefault(skillId) / all : 0;
        /// <summary>The part of the damage with this style that was done standing like this, from 0 to 1: the XP is shared by it.</summary>
        public double PartStanding(string style, Stance stance) =>
            DamageWith(style) is > 0 and var all ? damageByStance.GetValueOrDefault((style, stance)) / all : stance == Stance.Attack ? 1 : 0;

        /// <summary><paramref name="wounds"/>: the health and pause from an earlier stay at the giant, when those still count.</summary>
        public RaidFighter(GameSession session, SkillDatabase database, RaidBoss boss, int fightId, string style, Random random = null,
            (int health, float pause)? wounds = null)
        {
            combat = session.Combat; inventory = session.Inventory; this.database = database;
            special = new SpecialFight(combat.Specials, true);
            special.Used += (attack, damage, _) => { LastSpecial = attack; Struck?.Invoke(RaidStrike.Special, damage); };
            Moves.Landed += move => { LastMove = move; Struck?.Invoke(RaidStrike.Move, 0); };
            special.Wounded += (attack, damage) => { LastSpecial = attack; Struck?.Invoke(RaidStrike.Wound, damage); };
            Boss = boss; FightId = fightId;
            this.random = random ?? new Random();
            Stint = this.random.Next(1, int.MaxValue);
            Style = combat.CanFightWith(style) && Array.IndexOf(Styles, style) >= 0 ? style : "melee";
            Health = Math.Min(MaximumHealth, wounds?.health ?? MaximumHealth);
            PauseLeft = IsDown ? wounds?.pause ?? 0 : 0;
        }

        /// <summary>Changes the fighting style in the rest between two floors of the tower. The player doesn't hit for a moment while they change weapons.</summary>
        public bool SwitchTo(string style)
        {
            if (style == Style || Array.IndexOf(Styles, style) < 0 || !combat.CanFightWith(style)) return false;
            Style = style;
            SwitchSecondsLeft = RaidCatalog.StyleSwitchSeconds;
            hitTimer = 0;
            return true;
        }

        private readonly SupplyClock supplyClock = new();
        private RaidMoment moment;

        /// <summary>How long the potions and the arrows last against the enemy of now.</summary>
        public IReadOnlyList<Supply> Supplies => IsDown || moment.Foe == null ? Array.Empty<Supply>()
            : supplyClock.Read(SecondsStanding, (moment.Foe.Id, Style), combat.StockOf(Style), () => combat.SuppliesInGroup(moment.Foe, Style, moment.BlowStrength * (1 - Group.Guard), Health, rule?.Cost == RuleCost.PotionsBoil));

        /// <summary>Stops fighting a raid: the same as falling.</summary>
        public void GiveUp() => Health = 0;
        /// <summary>The player chose to stop: the result says so, not that they fell.</summary>
        public bool HasLeft;

        public void Tick(float deltaSeconds, RaidMoment now)
        {
            deltaSeconds = Math.Min(deltaSeconds, LongestTick);
            float waited = Math.Min(stillFor, deltaSeconds);
            stillFor -= waited;
            deltaSeconds -= waited;
            if (enemy != now.Enemy) { barrier.Fill(); lastStandUsed = false; special.NewEnemy(); foeId = null; }
            enemy = now.Enemy;
            moment = now;
            if (foeId != now.Foe.Id) { foeId = now.Foe.Id; Form = null; Moves.Start(now.Foe); } // a raid boss changes its weakness, but it is the same one
            if (Form == null && SecondForms.With(foeId, now.FoeHealth) is { } form) { Form = form; Moves.Become(form); }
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
                foeId = null;
                return;
            }
            SecondsStanding += seconds;
            rule = Boss.IsDungeon ? combat.RuleBiting(Boss.Dungeon, now.Foe, Style) : null;
            potionWait = Math.Max(0, potionWait - seconds);
            blowTimer += seconds;
            barrier.Recover(seconds);
            special.Wait(seconds);
            while (special.WoundDue >= 0) Count(special.Bite());
            RaiseShield(seconds, now);
            Moves.Wait(seconds);
            while (Moves.CloudDue >= 0)
            {
                Suffer(Math.Max(1, (int)Math.Round(BlowOf(now) * Moves.Cloud())), RaidStrike.Cloud);
                if (IsDown) return;
            }
            if (blowTimer >= now.Foe.AttackInterval)
            {
                blowTimer -= now.Foe.AttackInterval;
                double through = combat.HeavyThrough(Style);
                var blow = Moves.Next(blowTimer, through);
                if (blow.Move != null)
                {
                    if (!blow.Move.IsOfStrong) barrier.GetBack(BossMoves.WarnedBarrier);
                    if (blow.Move.Kind == MoveKind.Daze) hitTimer -= combat.RaidHitSeconds(Style, true) * BossMoves.DazeWait * through;
                }
                bool gotThrough = false;
                for (int i = 0; i < blow.Hits && !IsDown; i++) gotThrough |= TakeBlow(now, blow);
                if (blow.Move != null && gotThrough) HeavyBlowHit?.Invoke(blow.Move);
                if (IsDown) return;
                if (blow.Move != null && through < 1) WithstandBlow(now);
            }
            if (potionWait <= 0 && Health <= CombatManager.PotionLimit(UsualPotionLimit(now), Moves.Warning(blowTimer, combat.HeavyThrough(Style)), () => (int)Math.Ceiling(BlowOf(now)))) Drink();
            if (SwitchSecondsLeft > 0) { SwitchSecondsLeft = Math.Max(0, SwitchSecondsLeft - seconds); return; }
            hitTimer += seconds;
            float every = combat.RaidHitSeconds(Style, true);
            if (hitTimer < every) return;
            hitTimer -= every;
            Hit(now);
        }

        /// <summary>On the fair floors of the tower a potion is drunk before the next blow could be the last, as in every fight alone (CombatManager.DrinkAt). Raids are made for the usual limit.</summary>
        public bool DrinksInTime;
        private int UsualPotionLimit(RaidMoment now) => DrinksInTime ? Math.Max(combat.AutoPotionHealth, Math.Min(MaximumHealth - 1, (int)Math.Ceiling(BlowOf(now)) + 1)) : combat.AutoPotionHealth;

        // The boss's health belongs to the whole group, so here every rule but the boiling potions is a weaker hit: just as long a fight.
        private double RuleShare => rule == null || rule.Cost == RuleCost.PotionsBoil ? 1 : BossRules.HitShare;

        private HitLuck hitLuck;
        private HitSpread hitSpread;

        private void Hit(RaidMoment now)
        {
            if (!combat.CanFightWith(Style)) return;
            double one = combat.RaidHit(now.Foe, Style) * now.DamageTaken * RuleShare * WeakSpot(now);
            int chance = combat.HitChance(now.Foe, Style);
            float every = combat.RaidHitSeconds(Style, true);
            hitLuck ??= new HitLuck(random.NextDouble);
            // A hit that a special attack goes off with never misses.
            bool hits = hitLuck.Hits(chance, special.IsReadyIn(Style, combat.StyleLevel(Style), every));
            if (hits) LastHit = Math.Max(1, (int)Math.Round(one * Moves.HitThrough() * (hitSpread ??= new HitSpread(random.NextDouble)).Next()) * combat.LuckyHits(Style, random.Next));
            combat.UseRaidAmmo(Style);
            if (hits) Count(LastHit);
            Struck?.Invoke(hits ? RaidStrike.Hit : RaidStrike.Missed, hits ? LastHit : 0);
            double perSecond = one * combat.LuckyHitsOnAverage(Style) / every * (chance / 100.0);
            Count(special.Strike(Style, combat.StyleLevel(Style), every, perSecond, now.Foe.IsBoss, int.MaxValue, MaximumHealth, 0, out int healed));
            Health = Math.Min(MaximumHealth, Health + healed);
        }

        private void Count(int damage)
        {
            Damage += damage;
            damageByStyle[Style] = DamageWith(Style) + damage;
            mealByStyle[Style] = mealByStyle.GetValueOrDefault(Style) + damage * combat.MealXp(Style);
            foreach (string skillId in new[] { Style, "defence" }) xpBonus[skillId] = xpBonus.GetValueOrDefault(skillId) + (double)damage * combat.XpBonusElsewhere(skillId, Style);
            var standing = (Style, combat.StanceOf(Style));
            damageByStance[standing] = damageByStance.GetValueOrDefault(standing) + damage;
        }

        /// <summary>One blow; false when it was blocked or dodged.</summary>
        private bool TakeBlow(RaidMoment now, BossBlow turn)
        {
            LastBlow = 0;
            lastBlowEnded = Style == "ranged" ? "dodged" : "blocked";
            if (special.Guard()) { Struck?.Invoke(Style == "ranged" ? RaidStrike.Dodged : RaidStrike.Blocked, 0); return false; }
            // The same rules as in any fight: a knight blocks, an archer dodges and shoots sooner, a mage has the barrier.
            if (random.Next(100) < combat.AvoidChance(Style, turn.Move))
            {
                bool dodged = Style == "ranged";
                if (dodged && SwitchSecondsLeft <= 0) hitTimer += combat.RaidHitSeconds(Style, true) * ClassDefence.QuickShot;
                Struck?.Invoke(dodged ? RaidStrike.Dodged : RaidStrike.Blocked, 0);
                return false;
            }
            int crushing = combat.CrushingChance(now.Foe, Style, Boss.Dungeon);
            Suffer(Math.Max(1, (int)Math.Round(BlowOf(now) * turn.Strength)), RaidStrike.Blow, crushing > 0 && random.Next(100) < crushing);
            return true;
        }

        /// <summary>The group's shield and the barrier take what they can, the rest is lost.</summary>
        private void Suffer(int blow, RaidStrike kind, bool crushing = false)
        {
            blow = combat.AtLowHealth(blow, Style, Health);
            int held = 0;
            WasCrushed = crushing;
            if (crushing) blow = MaximumHealth; // no shield and no barrier holds it
            else
            {
                int shielded = TakeShield(blow);
                held = shielded + barrier.Take(blow - shielded, MaximumBarrier);
            }
            LastBlow = blow - held;
            // A ring that catches its wearer: once for each enemy.
            if (LastBlow >= Health && !lastStandUsed && combat.GearPerkFor(Style, GearPerk.LastStand) > 0) { lastStandUsed = true; LastBlow = Health - 1; }
            Health = Math.Max(0, Health - LastBlow);
            if (held > 0) Struck?.Invoke(RaidStrike.Barrier, held);
            if (LastBlow > 0) Struck?.Invoke(kind, LastBlow);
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
            if (IsDown) return "You have fallen. A potion doesn't help anymore.";
            if (Health >= MaximumHealth) return "Your health is full.";
            if (potionWait > 0) return "Wait a moment before the next potion.";
            int before = (int)Health;
            return Drink() ? $"You drank a potion and got {(int)Health - before} health." : CombatManager.NoPotionReadyText;
        }

        private bool Drink()
        {
            var potion = database.FindItem(combat.GetEquippedItemId("combat", EquipmentSlot.Potion));
            if (potion == null || potion.HealingAmount <= 0 || inventory.Count(potion.Id) < 1) return false;
            int spare = combat.PotionSavePercent(Style);
            int uses = rule?.Cost == RuleCost.PotionsBoil ? (int)Math.Min(BossRules.BoiledPotions, inventory.Count(potion.Id)) : 1;
            if (spare > 0 && random.Next(100) < spare) uses = 0;
            else if (!inventory.TryRemove(potion.Id, uses)) return false;
            int before = Health;
            Health = Math.Min(MaximumHealth, Health + combat.PotionHealing(potion, Style));
            potionWait = CombatManager.PotionCooldownSeconds;
            PotionsUsed += uses;
            Struck?.Invoke(RaidStrike.Healed, Health - before);
            return true;
        }
    }
}
