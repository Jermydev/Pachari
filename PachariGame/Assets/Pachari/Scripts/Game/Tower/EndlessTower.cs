using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a climb came to: shown on the tower page after it.</summary>
    public sealed class TowerResult
    {
        /// <summary>Floors beaten in this climb.</summary>
        public int Floors;
        public bool Fell, NewBest;
        public string LastFoe = "";
        public long Gold;
        public readonly Dictionary<string, long> Xp = new();
        public int PotionsUsed;
        public double Seconds;
        /// <summary>What new floors gave for the first time, one line each.</summary>
        public readonly List<string> FirstTime = new();
        /// <summary>The item in each of those lines.</summary>
        public readonly List<string> FirstTimeItems = new();
    }

    /// <summary>
    /// The Endless Tower for one player, alone: one enemy a floor, every floor harder, until they fall or leave. Their
    /// other work waits meanwhile, as in a raid, and the hits, blocks and potions are the ones of a raid too
    /// (<see cref="RaidFighter"/>). Falling costs nothing. Gold and XP are paid floor by floor, so leaving or closing the
    /// game in the middle loses nothing but the place in the tower.
    /// </summary>
    public sealed class EndlessTower
    {
        private const float Step = .25f;
        /// <summary>A frozen game catches up on this much at most.</summary>
        private const float LongestTick = 10f;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly Action<long> awardGold;
        private readonly Random random;
        private List<CombatEnemyDefinition> pool;
        private RaidBoss stand;
        private string style;
        private int week, weekSeen, paidFloor, payLevel;
        private (double gold, double xp) pay;
        private readonly Dictionary<(string style, Stance stance), double> floorDamage = new();
        private readonly Dictionary<string, double> floorBonus = new(); // damage times the percent that added XP then, for each style and for Defense

        public IRaidClock Clock { get; set; } = new SystemRaidClock();
        /// <summary>The latest time seen on the clock: the weekly reward is paid once per week by this, not by a clock put back.</summary>
        public ClockMark Mark { get; set; } = new();
        /// <summary>Where the floors come from. Only the simulation puts other numbers in.</summary>
        internal Func<int, TowerFloor> Floors { get; set; }

        public RaidFighter Fighter { get; private set; }
        public bool IsRunning => Fighter != null;
        public TowerFloor Floor { get; private set; }
        /// <summary>The floor above, so the player can get ready for it.</summary>
        public TowerFloor Next { get; private set; }
        public double FloorHealth { get; private set; }
        /// <summary>Seconds of rest left before this floor's fight.</summary>
        public float RestLeft { get; private set; }
        public TowerResult Result { get; private set; }

        public int BestFloor { get; private set; }
        public int WeekBest { get; private set; }
        /// <summary>The highest floor whose first time reward was paid.</summary>
        public int PaidFloor => paidFloor;
        public string Style => Fighter?.Style ?? style ?? session.CampStyle;

        /// <summary>Something on the page changed (not for every hit).</summary>
        public event Action Changed;
        public event Action<TowerResult> Ended;
        /// <summary>A line for the player: a reward.</summary>
        public event Action<string> Told;

        public EndlessTower(GameSession session, SkillDatabase database, Action<long> awardGold, Random random = null)
        {
            this.session = session; this.database = database; this.awardGold = awardGold;
            this.random = random ?? new Random();
            Floors = number => TowerCatalog.Floor(pool ??= TowerCatalog.Pool(database), week, number);
        }

        public int BestLevel => session.Combat.BestStyleLevel;

        // Coming and going ------------------------------------------------------------------------

        /// <summary>Why the player can't go in now; empty when they can.</summary>
        public string WhyNot()
        {
            if (IsRunning) return "You are in the tower.";
            if (BestLevel < TowerCatalog.MinimumLevel)
                return $"You need level {TowerCatalog.MinimumLevel} as a Knight, Ranger or Mage. Your best is {BestLevel}.";
            if (session.Raids.IsFighting) return "You are in a fight with your camp.";
            return CanUse(Style) ? "" : $"You have no weapon for the {CombatManager.StyleName(Style)}.";
        }

        public bool CanUse(string styleId) => session.Combat.CanFightWith(styleId);

        public bool Enter()
        {
            if (WhyNot().Length > 0) return false;
            NoticeWeek();
            session.Raids.SetReady(false); // nobody should wait for someone who is up in the tower
            week = TowerCatalog.WeekOf(Mark.ObserveLocal(Clock.LocalNow)); // a climb over midnight keeps its floors
            Result = null;
            var climb = new TowerResult();
            Begin(1);
            stand ??= new RaidBoss("endless_tower", "The Endless Tower", "", TowerCatalog.MinimumLevel, 1, 1, 1, 0, 0, 1,
                RaidParts.None, 0, 0, "", Array.Empty<string>());
            session.Combat.LeaveForAnotherFight();
            Fighter = new RaidFighter(session, database, stand, 0, Style, random, (session.Combat.HealthToGoIn(), 0)); // hurt as in any fight
            running = climb;
            payLevel = 0;
            Changed?.Invoke();
            return true;
        }

        private TowerResult running;

        /// <summary>Goes home with everything earned.</summary>
        public void Leave()
        {
            if (IsRunning) End(false);
        }

        /// <summary>On this floor one blow could take all health in that style: the page asks before it changes to it.</summary>
        public bool IsRiskyChange(string styleId) => IsRunning && !IsFixed && Fighter.Style != styleId && CanUse(styleId) && session.Combat.CanBeCrushed(Floor.Foe, styleId);

        /// <summary>The style to change to for more damage on this floor, but never one in which a blow can take all health. Null when there is none.</summary>
        public string AdvisedStyle(TowerFloor floor) =>
            session.Combat.BetterStyle(floor.Foe, Style, style => CanUse(style) && !session.Combat.CanBeCrushed(floor.Foe, style));

        /// <summary>One or two sentences about the floor above, so the player can get ready for it.</summary>
        public string NextAdvice => session.Combat.WithNext(() => AdviceForNext);
        private string AdviceForNext
        {
            get
            {
                string crushed = session.Combat.CanBeCrushed(Next.Foe, Style) ? $"One blow can take all your health there: your {CombatManager.StyleName(Style)} armor is far too weak." : "";
                string change = AdvisedStyle(Next) is { } better ? $"Change to {CombatManager.StyleName(better)} in the rest before it."
                    : crushed.Length > 0 ? "" : session.Combat.IsRight(Next.Foe, Style) ? Next.Foe.Spot.CanBeMissed ? session.Combat.MatchupText(Next.Foe, Style).text : "What you bring is right for it." : $"Stay a {CombatManager.StyleName(Style)}. {(Next.Foe.Spot.CanBeMissed ? session.Combat.MatchupText(Next.Foe, Style).text : "")}";
                return $"{crushed} {change}".Trim();
            }
        }

        /// <summary>On a floor nothing changes, and another weapon that is chosen there waits for the next one; in the rest before it everything can be changed.</summary>
        public bool IsFixed => IsRunning && RestLeft <= 0;

        /// <summary>Picks the style to go in with, or changes style in the rest between two floors.</summary>
        public bool UseStyle(string styleId)
        {
            if (Array.IndexOf(RaidFighter.Styles, styleId) < 0 || !CanUse(styleId)) return false;
            if (Fighter != null && Fighter.Style != styleId && (IsFixed || !Fighter.SwitchTo(styleId))) return false;
            style = styleId;
            Changed?.Invoke();
            return true;
        }

        public void CloseResult()
        {
            Result = null;
            Changed?.Invoke();
        }

        private void Begin(int number)
        {
            Floor = Floors(number);
            Next = Floors(number + 1);
            FloorHealth = Floor.Health;
            RestLeft = TowerCatalog.RestSeconds;
            floorDamage.Clear();
            floorBonus.Clear();
        }

        // The climb -------------------------------------------------------------------------------

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0) return;
            NoticeWeek();
            deltaSeconds = Math.Min(deltaSeconds, LongestTick);
            for (; deltaSeconds > 0 && IsRunning; deltaSeconds -= Step) Advance(Math.Min(Step, deltaSeconds));
        }

        private void Advance(float seconds)
        {
            running.Seconds += seconds;
            if (RestLeft > 0)
            {
                RestLeft = Math.Max(0, RestLeft - seconds);
                Fighter.Rest(seconds);
                if (RestLeft <= 0) Changed?.Invoke();
                return;
            }
            double before = Fighter.Damage;
            var with = (Fighter.Style, session.Combat.StanceOf(Fighter.Style));
            // A floor on which a prepared player can not fall is kept like one: above them the blows grow past what potions can hold.
            Fighter.DrinksInTime = Floor.Number <= TowerCatalog.FairFloor(session.Combat.StyleLevel(Fighter.Style));
            Fighter.Tick(seconds, new RaidMoment(Floor.Foe, 1, Floor.BlowStrength)); // the rest between two floors fills the barrier
            double done = Math.Min(FloorHealth, Fighter.Damage - before); // what a hit has too much hits nobody
            FloorHealth -= done;
            floorDamage[with] = (floorDamage.TryGetValue(with, out double had) ? had : 0) + done;
            foreach (string skillId in new[] { with.Style, "defence" }) floorBonus[skillId] = floorBonus.GetValueOrDefault(skillId) + done * session.Combat.XpBonusElsewhere(skillId, with.Style);
            if (FloorHealth <= 0) Clear();
            else if (Fighter.IsDown) End(true);
        }

        private void Clear()
        {
            int number = Floor.Number;
            Pay();
            running.Floors = number;
            WeekBest = Math.Max(WeekBest, number);
            if (number > BestFloor) { BestFloor = number; running.NewBest = true; }
            if (number % TowerCatalog.RewardEvery == 0 && number > paidFloor)
            {
                paidFloor = number;
                string got = Give(TowerCatalog.FirstTimeReward(number)); // on its own line: with nobody listening it still has to be given
                Told?.Invoke($"Floor {number} for the first time! You get {got}");
                running.FirstTime.Add($"Floor {number} for the first time: {got}");
                running.FirstTimeItems.Add(TowerCatalog.FirstTimeReward(number).itemId);
            }
            Fighter.Heal(TowerCatalog.RestHealing + session.Combat.GearPerkFor(Fighter.Style, Pachari.Items.GearPerk.HealAfterWin) / 100.0);
            Begin(number + 1);
            session.Combat.AfterOtherFight();
            Changed?.Invoke();
        }

        private void Pay()
        {
            if (payLevel != BestLevel) pay = TowerCatalog.BestArea(database, payLevel = BestLevel);
            long gold = (long)Math.Round(Floor.Health * pay.gold * TowerCatalog.GoldShare(payLevel));
            if (gold > 0) awardGold?.Invoke(gold);
            running.Gold += gold;
            double xp = Floor.Health * pay.xp * TowerCatalog.PayShare;
            double defence = 0;
            foreach (var part in floorDamage.ToList())
            {
                var (weapon, guard) = GuardRules.Shared(part.Key.stance, xp * part.Value / Floor.Health);
                double all = floorDamage.Where(p => p.Key.style == part.Key.style).Sum(p => p.Value);
                Train(part.Key.style, all > 0 ? weapon * (1 + floorBonus.GetValueOrDefault(part.Key.style) / all / 100) : weapon);
                defence += guard;
            }
            Train("defence", defence * (1 + floorBonus.GetValueOrDefault("defence") / Floor.Health / 100));
        }

        private void Train(string skillId, double xp)
        {
            long whole = (long)Math.Round(xp);
            if (whole <= 0) return;
            session.Skills.AddXp(skillId, whole);
            running.Xp[skillId] = (running.Xp.TryGetValue(skillId, out long had) ? had : 0) + whole;
        }

        private void End(bool fell)
        {
            var climb = running;
            climb.Fell = fell;
            climb.LastFoe = Floor.Foe.DisplayName;
            climb.PotionsUsed = Fighter.PotionsUsed;
            session.Combat.ComeBackWith(Fighter.Health);
            Fighter = null;
            running = null;
            session.Combat.AfterOtherFight();
            Result = climb;
            Ended?.Invoke(climb);
            Changed?.Invoke();
        }

        // Rewards ---------------------------------------------------------------------------------

        /// <summary>Hands over a reward and says what it was.</summary>
        private string Give((long gold, string itemId, int count) reward)
        {
            awardGold?.Invoke(reward.gold);
            var item = database?.FindItem(reward.itemId);
            var gear = session.FindGear(GearFinds.TowerReward, GearFinds.AnyWork, fight: true);
            string also = gear != null ? $" And {ItemCatalog.WithArticle(gear.Rarity.ToLowerInvariant())} piece of gear: {gear.DisplayName}!" : "";
            if (item == null) return $"{reward.gold:N0} gold.{also}";
            string wait = "";
            if (!session.Inventory.Add(item.Id, reward.count))
            {
                session.Combat.RestoreLoot(item, reward.count);
                wait = " Your bank is full: the items wait until a slot is free.";
            }
            return $"{reward.gold:N0} gold and {reward.count:N0} × {item.DisplayName}.{wait}{also}";
        }

        /// <summary>A new week by the calendar: the reward for the last one, once. A clock that goes back changes nothing.</summary>
        private void NoticeWeek()
        {
            int now = TowerCatalog.WeekOf(Mark.ObserveLocal(Clock.LocalNow));
            // A week saved far ahead came from a clock that was wrong: take it as corrected, paying nothing.
            if (weekSeen > now + 7) { weekSeen = now; WeekBest = 0; Changed?.Invoke(); return; }
            if (now <= weekSeen) return;
            int best = weekSeen == 0 ? 0 : WeekBest;
            weekSeen = now;
            WeekBest = 0;
            if (best > 0)
            {
                string got = Give(TowerCatalog.WeeklyReward(best));
                Told?.Invoke($"You reached floor {best} of the Endless Tower last week. You get {got}");
            }
            Changed?.Invoke();
        }

        public TimeSpan UntilNextWeek => TowerCatalog.UntilNextWeek(Clock.LocalNow);

        // Save ------------------------------------------------------------------------------------

        public void Save(SaveData data)
        {
            data.towerBest = BestFloor;
            data.towerPaidFloor = paidFloor;
            data.towerWeek = weekSeen;
            data.towerWeekBest = WeekBest;
        }

        public void Restore(SaveData data)
        {
            BestFloor = Math.Max(0, data.towerBest);
            paidFloor = Math.Max(0, data.towerPaidFloor);
            weekSeen = Math.Max(0, data.towerWeek);
            WeekBest = Math.Clamp(data.towerWeekBest, 0, BestFloor);
        }
    }
}
