using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Random = UnityEngine.Random;

namespace Pachari.Game
{
    /// <summary>What one run of a dungeon can cost when the luck is as bad as it can be.</summary>
    public readonly struct RunNeed
    {
        /// <summary>The boss falls in the end.</summary>
        public readonly bool CanFinish;
        /// <summary>With this many potions no run is lost because they ran out.</summary>
        public readonly int Potions;
        /// <summary>With bad luck the player can fall even with potions left: the armour or the potion is too weak.</summary>
        public readonly bool CanFall;
        /// <summary>All blows together take less than the whole health: no luck can end this run.</summary>
        public bool IsHarmless => !CanFall && Potions == 0;
        public RunNeed(bool canFinish, int potions, bool canFall) { CanFinish = canFinish; Potions = potions; CanFall = canFall; }
    }

    /// <summary>How a player goes into a run: with the health and the charge of the special attacks that are left from before.</summary>
    internal sealed class RunStart
    {
        public int Health;
        public SpecialFight Special;
        /// <summary>The miss that is due. It is not forgotten between two runs. Null: nothing is due yet.</summary>
        public HitLuck Hits;
        /// <summary>What is left of the harder and softer hits before. Null: nothing.</summary>
        public HitSpread Spread;
        /// <summary>The seconds until the next potion can be drunk.</summary>
        public double PotionWait;
        /// <summary>How long the last run took.</summary>
        public double Seconds;
        /// <summary>The next run after one that has just ended: it goes on at once, and nobody drinks before it as at the door.</summary>
        public bool GoesOn;
        /// <summary>How near the last run came to a fall: so many more blows of the enemy the player could have taken at its worst moment. Endless when no blow came while a potion had to wait.</summary>
        public double Reserve;
        /// <summary>How often such a run comes for each one that is tried with less luck: it says what the reserve counts. 1 with a real luck.</summary>
        public double Weight = 1;
    }

    /// <summary>
    /// A dungeon that is cleared begins again by itself, live and while away, until the player does something else, leaves or falls. "Stop after" can end it
    /// after a number of runs. Nothing that runs out stops it, neither potions nor arrows: the player falls then, and after a fall nothing begins again by itself.
    /// </summary>
    public sealed partial class CombatManager
    {
        private const double LongestRunSeconds = 3600;
        /// <summary>Runs are tried in steps as short as this. In the long steps of the time away an archer drank a little earlier than live, and lost a third as many runs.</summary>
        private const float TrialStepSeconds = .5f;
        // Live play and the long steps of the time away drink at slightly different moments.
        internal const int SparePotionPercent = 10, SparePotions = 2;

        /// <summary>The part of the speed bonus that can end in the middle of a run (a surge, a meal, friends at the fire), set by the session.</summary>
        public Func<string, int> PassingSpeedBonus;
        /// <summary>The XP bonus of a surge, set by the session. It is one player's luck, so raids and the tower leave it out.</summary>
        public Func<string, int> SurgeXpBonus;

        /// <summary>Set in the copy that plays a run out with the worst luck: no block, no dodge, no lucky hit, no saved potion, and the softest hits.</summary>
        private bool unlucky;
        /// <summary>
        /// In a copy that is judged: only this part of the blocks and dodges comes (<see cref="RareLuck"/>). 1 in every real fight.
        /// </summary>
        private double luckShare = 1;
        /// <summary>Set in a copy that only tries a run out: a fall is counted, and the run goes on.</summary>
        private bool trial;
        private int trialFalls;
        // The least that was left in a run that is tried out, counted in blows of the enemy: 0 and less is a fall. Only blows count before which the next potion had to wait, to
        // the very moment. Before all others the player drinks in time (DrinkAt), so what they leave is little now and then, and still never too little.
        private double reserve = double.PositiveInfinity, blowAgo;
        private void NoteReserve(int hurt)
        {
            double left = (playerHealth - hurt) / (double)Math.Max(1, IncomingDamage());
            if (potionCooldown + blowAgo >= 0 && left < reserve) (reserve, reserveWeight) = (left, luckWeight);
        }

        // With less blocks and dodges the bad runs come more often than they really do, by this much so far, and at the worst moment.
        private double luckWeight = 1, reserveWeight = 1;
        private void WeighLuck(double chance, bool avoided)
        {
            // Out of a hundred numbers, as they are drawn.
            double real = Math.Min(1, Math.Ceiling(chance) / 100), tried = Math.Min(1, Math.Ceiling(chance * luckShare) / 100);
            luckWeight *= avoided ? real / tried : (1 - real) / (1 - tried);
        }
        private static readonly Func<int, int> neverLucky = most => most;

        // What was worked out for each dungeon, style and kind of arrows or runes ("" for makeshift ones).
        private readonly Dictionary<(DungeonDefinition, string, string), (int kit, RunNeed need, long[] ammoFrom)> runNeeds = new();

        /// <summary>The dungeon the player is in alone; null outside of one.</summary>
        public DungeonDefinition ActiveDungeon => activeDungeon;

        /// <summary>The boss is beaten and the same dungeon begins again in a moment.</summary>
        public bool IsBetweenRuns => activeDungeon != null && waveIndex == 0 && IsEnemyRespawning && CurrentEnemy == BossOf(activeDungeon);

        /// <summary>What the "stop after" goal of this fight is kept under; null when nothing is being fought.</summary>
        public string GoalId => !IsActive || CurrentEnemy == null ? null
            : activeDungeon != null ? WorkGoals.DungeonId(activeDungeon.Id) : activeArea != null ? WorkGoals.FightId(CurrentEnemy.Id) : null;

        public bool CanHaveGoal => GoalId != null;

        // A copy that tries another kind out has that one in its slot.
        private ItemDefinition trialPotion;
        private ItemDefinition RunPotion => trialPotion != null ? trialPotion : WornNow("combat", EquipmentSlot.Potion) is { HealingAmount: > 0 } potion ? potion : null;
        /// <summary>How many of the potion in the slot are in the bank.</summary>
        public long PotionsHeld => RunPotion is { } potion ? inventory?.Count(potion.Id) ?? 0 : 0;

        /// <summary>What one run costs at worst, with the gear, the levels and the stance of now.</summary>
        /// <param name="styleId">The fighting style; the one of now when left out.</param>
        public RunNeed NeedOf(DungeonDefinition dungeon, string styleId = null)
        {
            if (dungeon == null || dungeon.Waves.Count == 0) return default;
            string style = styleId != null ? ValidStyle(styleId) : ActiveSkillId;
            return WithNext(() => NeedWith(dungeon, style, RunAmmo(dungeon, style)).need);
        }

        // The same when only these arrows or runes are used, and how many of them from the beginning of each wave to the end of the run.
        private (RunNeed need, long[] ammoFrom) NeedWith(DungeonDefinition dungeon, string style, ItemDefinition ammo)
        {
            // In tenths, so that not every blow asks anew.
            int full = PlayerMaximumHealth, tenths = PlayerHealth * 10 / full, kit = HashCode.Combine(KitOf(style, RunPotion), tenths);
            var key = (dungeon, style, ammo?.Id ?? "");
            if (runNeeds.TryGetValue(key, out var known) && known.kit == kit) return (known.need, known.ammoFrom);
            var need = PlayWith(ammo, dungeon, style, RunPotion, null, out var ammoFrom, new RunStart { Health = Math.Max(1, tenths * full / 10) });
            runNeeds[key] = (kit, need, ammoFrom);
            return (need, ammoFrom);
        }

        private int SteadySpeed(string style) => (extraActionSpeedBonus?.Invoke(style) ?? 0) - (PassingSpeedBonus?.Invoke(style) ?? 0);

        // Plays the run with the rules of the real fight, so whatever a boss can do is counted. Everything that changes is a copy.
        /// <param name="luckNumber">Null: with the worst luck there is, to the end of the run. Else with the luck of a real run, until the first fall: another number, another run.</param>
        /// <param name="carried">The health and the special attacks the run begins with, and afterwards what it left of them for the next one; full health and empty ones when left out.</param>
        /// <param name="luckShare">Which part of the blocks and dodges comes; 1 for a run as it is really played.</param>
        internal RunNeed PlayOut(DungeonDefinition dungeon, string style, ItemDefinition potion, int? luckNumber, out long ammoUsed, RunStart carried = null, double luckShare = 1)
        {
            var run = PlayWith(RunAmmo(dungeon, style), dungeon, style, potion, luckNumber, out var ammoFrom, carried, luckShare);
            ammoUsed = ammoFrom[0];
            return run;
        }

        /// <param name="ammo">The arrows or runes that are used in it, and always enough of them; null for makeshift ones.</param>
        /// <param name="ammoFrom">How many of them were used from the beginning of each wave on.</param>
        private RunNeed PlayWith(ItemDefinition ammo, DungeonDefinition dungeon, string style, ItemDefinition potion, int? luckNumber, out long[] ammoFrom, RunStart carried = null, double luckShare = 1)
        {
            const long plenty = Plenty;
            bool worstLuck = luckNumber == null;
            var levels = new PlayerSkills();
            foreach (string id in CombatSkills.Ids) levels.SetXp(id, XpTable.XpForLevel(skills.GetLevel(id)));
            var bag = new Inventory();
            if (potion != null) bag.Set(potion.Id, plenty);
            if (ammo != null) bag.Set(ammo.Id, plenty);
            var run = new CombatManager(levels, bag, equipment, database, extraActionSpeedBonus: SteadySpeed)
                { unlucky = worstLuck, luckShare = luckShare, trial = true, trialPotion = potion, OtherPotions = false, specials = Specials, HealBonusPercent = HealBonusPercent, Upgrades = Upgrades,
                  assumesAmmo = true, assumedAmmo = ammo, OldArrowRule = OldArrowRule, OldRuneRule = OldRuneRule, ArrowPoints = ArrowPoints, Element = Element };
            foreach (var (standing, stance) in stances) run.stances[standing] = stance;
            run.Clock = () => DateTime.MinValue; // no time to rest
            (run.hitLuck, run.hitSpread) = worstLuck ? (new HitLuck(() => 0, 1), null) : (carried?.Hits, carried?.Spread); // each enemy gets the softest hits, see SpawnEnemy
            if (carried?.Special != null) (run.special, carried.Special.IsBig) = (carried.Special, () => run.activeDungeon != null);
            if (carried != null) (run.restShare, run.potionCooldown) = (carried.Health / (double)run.PlayerMaximumHealth, carried.PotionWait);
            double seconds = 0;
            ammoFrom = new long[dungeon.Waves.Count];
            int wave = 0;
            var luck = Random.state; // the real fight's luck must not hang on this
            try
            {
                if (luckNumber is { } number) Random.InitState(number);
                run.EnterDungeon(dungeon, style, carried is { GoesOn: true });
                for (; run.IsActive && (worstLuck || run.trialFalls == 0) && seconds < LongestRunSeconds; seconds += TrialStepSeconds)
                {
                    run.Tick(TrialStepSeconds);
                    if (ammo != null && run.IsActive && run.waveIndex > wave) ammoFrom[wave = run.waveIndex] = bag.Count(ammo.Id); // how many are left, for now
                }
            }
            finally { Random.state = luck; }

            if (carried != null)
                (carried.Health, carried.PotionWait, carried.Seconds, carried.Hits, carried.Spread, carried.GoesOn, carried.Reserve, carried.Weight) =
                    (run.PlayerHealth, Math.Max(0, run.potionCooldown - RespawnDelaySeconds), seconds, run.hitLuck, run.hitSpread, true, run.reserve, run.reserveWeight);
            if (ammo != null)
            {
                ammoFrom[0] = plenty;
                for (int i = 0; i < ammoFrom.Length; i++) ammoFrom[i] = Math.Max(0, ammoFrom[i] - bag.Count(ammo.Id));
            }
            bool finished = run.DefeatedCount(dungeon.Id) > 0, falls = run.trialFalls > 0;
            if (potion == null) return new RunNeed(finished, falls ? int.MaxValue : 0, falls);
            // A fall stands for the potions that would have filled the health again.
            long used = plenty - bag.Count(potion.Id) + run.trialFalls * (long)Math.Ceiling(run.PlayerMaximumHealth / (double)PotionHealing(potion));
            return new RunNeed(finished, (int)(used == 0 ? 0 : used + used * SparePotionPercent / 100 + SparePotions), falls);
        }

        /// <summary>
        /// A run is over: counts it, and says whether the next one begins. When the runs end here, that is handed back as a goal, to be told when
        /// the last drops are in the bank.
        /// </summary>
        private bool RunsAgain(DungeonDefinition dungeon, out WorkGoal over)
        {
            over = null;
            if (away != null) away.Runs++;
            if (Goals == null) return false; // a copy that tries one run out
            string id = WorkGoals.DungeonId(dungeon.Id), why = null;
            if (!Goals.Count(id, 1) && (why = WhyNoOtherRun(dungeon)).Length == 0) return true;
            over = Goals.For(id) ?? new WorkGoal { id = id, skill = ActiveSkillId, amount = WorkGoals.MostAmount, done = (Haul?.runs ?? 0) + 1 };
            over.why = why;
            return false;
        }

        /// <summary>The run that ends now is not the last one, and the next will start.</summary>
        public bool AnotherRunFollows(DungeonDefinition dungeon) =>
            dungeon != null && Goals != null && (Goals.For(WorkGoals.DungeonId(dungeon.Id)) is not { } goal || goal.done + 1 < goal.amount) && !NeverEnds(dungeon);

        // The hits are too weak to win and nothing in there can end it with a fall either: the player would stand there for ever.
        private bool NeverEnds(DungeonDefinition dungeon) => NeedOf(dungeon) is { CanFinish: false, IsHarmless: true };

        /// <summary>Why no other run starts by itself, in one sentence; empty when one does. Whoever can fall in it goes on, and falls.</summary>
        public string WhyNoOtherRun(DungeonDefinition dungeon) => WithNext(() => !NeverEnds(dungeon) ? ""
            : IsMakeshift(ActiveSkillId) ? $"You have no {AmmoWord(ActiveSkillId)} left, and your hits are too weak for another run without them." : "Your hits are too weak for another run.");

        /// <summary>What the runs that go on now brought, or the last ones: from going in until the last boss fell.</summary>
        public RunHaul Haul { get; private set; }

        private RunHaul NewHaul(DungeonDefinition dungeon) =>
            new() { dungeonId = dungeon.Id, styleXpFrom = skills.GetXp(ActiveSkillId), defenceXpFrom = skills.GetXp("defence") };

        private void CountHaul(long gold)
        {
            if (Haul == null) return;
            Haul.gold += gold;
            Haul.styleXp = Math.Max(0, skills.GetXp(ActiveSkillId) - Haul.styleXpFrom);
            Haul.defenceXp = Math.Max(0, skills.GetXp("defence") - Haul.defenceXpFrom);
        }

        private void EnterDungeon(DungeonDefinition dungeon, string styleId, bool goesOn = false)
        {
            activeArea = null; activeDungeon = dungeon; ActiveSkillId = ValidStyle(styleId);
            float wait = TakeHealthAlong();
            waveIndex = 0; enemiesLeftInWave = dungeon.Waves[0].Count;
            Meet(dungeon.Waves[0].Enemy, wait, !goesOn);
            IsActive = true;
            LastFight = (ActiveSkillId, null, dungeon);
        }

        /// <summary>The same dungeon from the start, after the usual wait: just as if the player had entered it again.</summary>
        private void QueueNextRun(DungeonDefinition dungeon)
        {
            waveIndex = 0;
            enemiesLeftInWave = dungeon.Waves[0].Count;
            queuedRespawnEnemy = dungeon.Waves[0].Enemy;
            enemyRespawnRemaining = RespawnDelaySeconds;
        }
    }
}
