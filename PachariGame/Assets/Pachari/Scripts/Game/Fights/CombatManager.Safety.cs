using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;


namespace Pachari.Game
{
    /// <summary>
    /// The one judgement whether a health potion is strong enough for a fight. The fight page, the shop, the dungeon cards and
    /// the window after a time away all ask here, so they never promise a night that ends after five minutes.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>More falls than this in an hour are too many: about one night of ten hours in a hundred.</summary>
        public const double RiskAnHour = .001;
        /// <summary>A dungeon is tried so often with the luck of a real run: one fall and the potion is too weak there. So "safe" is lost once in a hundred runs at most.
        /// The run with the worst luck does not say it alone: who blocks nothing drinks early, and a blow that comes after a lucky one can hit harder than what is left.</summary>
        private const int TriedRuns = 300;
        /// <summary>
        /// In the tried runs only this part of the blocks and dodges comes. So many runs with a real luck would only find what goes wrong once in a hundred runs, and that is
        /// a fall every few hours. Who never falls with this much bad luck is safe.
        /// </summary>
        internal const double TrialLuck = .4;
        /// <summary>
        /// But not everybody who falls with it is in danger. So whoever did is tried again, for so many hours with nearly a real luck. No fall in those means about what
        /// <see cref="RiskAnHour"/> means in the lands.
        /// </summary>
        private const double FairerHours = 50;
        /// <summary>While enemies dodge: this part of the blocks and dodges comes in the tried runs, for so many hours, or less when they are so many times away from what is allowed.</summary>
        internal const double RareLuck = .75;
        private const double RareHours = 20, FarFrom = 30;
        /// <summary>With less than this part of a blow left one point of health decides, and that is as good as a fall. More for a mage: without blocks and dodges nearly every
        /// run ends the same way, so the runs say less about the one that goes worse.</summary>
        private const double LeastReserve = .05, LeastOfAMage = .1;
        /// <summary>
        /// The few runs of a mage that go worse go much worse, and they do not come more often in the tried ones. In the Void Citadel hundreds of runs ended with a third of a blow left and
        /// one in 2,400 with none. So a mage who had less than half a blow left in any run is tried so many times as long.
        /// </summary>
        private const double NearForAMage = .5, LongerForAMage = 4;
        /// <summary>In a run of a minute and a half a quarter of the blocks and dodges is missing then, in a longer one less: the more blows, the more the luck evens out.</summary>
        internal static double FairerLuck(double runSeconds) => 1 - .25 * Math.Sqrt(Math.Min(1, 90 / runSeconds));
        /// <summary>Runs are tried one after the other, as they are really played: the special attacks keep their charge. A mage has no luck, so without that every
        /// run would be the same one. The first row begins as full as they are now, each other one with another charge. They begin with the health of now, or with full health
        /// in the middle of a run: whoever comes hurt drinks first, and has to be as safe as the others.</summary>
        private const int RunsInARow = 10;
        /// <summary>
        /// A mage neither blocks nor dodges. So less luck changes nothing in the tried runs: a fall in them comes in the real ones too, and the one that comes later is easily missed. In
        /// Buried Sun a mage fell in the 94th run, every evening. So whoever had less than this left at the worst moment, in blows of the enemy, is tried on in more and longer rows.
        /// While enemies dodge, a mage has luck as well: then <see cref="JudgeByReserve"/> says it.
        /// </summary>
        private const double LittleLeft = .25;
        private const int LongRows = 20, RunsInALongRow = 100;
        /// <summary>A screen that asks waits no longer than this, and asks again with its next picture.</summary>
        internal const double PatienceMilliseconds = 8;
        /// <summary>The same for this player. At 0 every look tries exactly one run, on any PC: so the tests can count the looks.</summary>
        internal double Patience { get; set; } = PatienceMilliseconds;
        /// <summary>A line of the fight that goes on waits even less: there every picture counts, and what was worked out before stands there meanwhile.</summary>
        internal const double PatienceInTheFight = 4;
        internal const int KeptRisks = 400; // one line of a fight needs up to a hundred of them (WaitingLinesTests)

        private sealed class Trial
        {
            public int gear, styleLevel, defenceLevel, runs, quarters;
            public bool isOver, holds;
            /// <summary>There was a fall with <see cref="TrialLuck"/>: now the runs have <see cref="FairerLuck"/>, for so many seconds up to now.</summary>
            public bool again;
            public double seconds;
            /// <summary>How long one run takes.</summary>
            public double length;
            public RunStart carried;
            /// <summary>While enemies dodge: what was left in each run and how much it counts, and how many of the counted runs were lost.</summary>
            public readonly List<(double left, double weight)> reserves = new();
            public double lost, least;
            /// <summary>While they do not: the least that was left in the runs so far, in blows.</summary>
            public double worstLeft = double.PositiveInfinity;
            /// <summary>The answer before the last change of gear or level.</summary>
            public bool? before;
        }

        private readonly Dictionary<FallRisk, double> risks = new();
        private readonly Dictionary<(DungeonDefinition dungeon, string style, string potion, string ammo), Trial> trials = new();

        /// <summary>
        /// The falls to expect in an hour against this enemy when only this potion is drunk, and there are always more of them.
        /// Without a potion: as long as none is drunk.
        /// </summary>
        public double FallsPerHour(ItemDefinition potion, CombatEnemyDefinition enemy, string styleId)
        {
            if (enemy == null) return 0;
            string style = ValidStyle(styleId);
            return CrushesPerHour(enemy, style) + FallsByBlows(potion, enemy, style);
        }

        // The same without crushing blows, which no potion changes.
        private double FallsByBlows(ItemDefinition potion, CombatEnemyDefinition enemy, string style)
        {
            if (potion != null && HoldsOut(potion, enemy, style)) return 0;
            return As(enemy, style, () =>
            {
                var kit = FallsLike(potion, enemy, style);
                return kit.Avoid > 0 ? RiskOf(kit) : WithAPointToSpare(kit, potion);
            });
        }

        // The chance to fall without a potion for whoever begins with so little health: in the first fights, or within so many seconds.
        private double RiskFrom(int health, CombatEnemyDefinition enemy, string style, double within = 0) => InArea(enemy, style, () =>
        {
            var kit = FallsLike(null, enemy, style);
            (kit.Begins, kit.Within) = (health, within);
            return RiskOf(kit);
        });

        private FallRisk FallsLike(ItemDefinition potion, CombatEnemyDefinition enemy, string style)
        {
            int blow = IncomingDamage();
            var kit = new FallRisk
            {
                Health = PlayerMaximumHealth, DrinkAt = Math.Max(AutoPotionHealth, SafeFromOneBlow), Heal = potion != null ? PotionHealing(potion) : 0,
                Recovery = RecoveryAfterWin, Blow = blow, BlowWhenLow = AtLowHealth(blow, style, 1), Barrier = MaximumBarrier,
                Avoid = Math.Min(1, (BlockChancePercent + EvasionPercent) / 100.0),
                Interval = enemy.AttackInterval, Rest = RespawnDelaySeconds, HitSeconds = LastingAttackInterval, DodgesHasten = EvasionPercent > 0, Fights = FightsOneByOne,
            };
            if (BossMoves.IsStrong(enemy))
            {
                (kit.Heavy, kit.HeavyEvery) = (BossMoves.StrongBlow * HeavyThrough(style), BossMoves.RhythmOf(enemy.AttackInterval));
                kit.StrikesBack = StruckBackPercent(style) * HitChance(enemy, style) / 10000.0;
                kit.DrinkAt = Math.Max(kit.DrinkAt, Math.Min(PlayerMaximumHealth - 1, blow + 1)); // as in the fight: never at less than one blow
            }
            return kit;
        }

        // Who avoids nothing has no luck, good or bad: where the blows and the potions are worth the same, a single point decides between never and after
        // two minutes. So nothing is called safe that would end if the potion healed a point less. Where a weaker kind holds like that, this one does too:
        // the forecast sees falls there now and then that never come (none in 720 hours that were played).
        private double WithAPointToSpare(FallRisk kit, ItemDefinition potion)
        {
            if (potion == null) return RiskOf(kit);
            double least = double.MaxValue;
            foreach (int heal in PotionKinds.Where(p => p.HealingAmount < potion.HealingAmount).Select(PotionHealing).Prepend(kit.Heal))
            {
                kit.Heal = heal;
                double risk = RiskOf(kit);
                if (risk <= RiskAnHour && heal > 1)
                {
                    kit.Heal = heal - 1;
                    risk = Math.Max(risk, RiskOf(kit));
                }
                if (risk <= RiskAnHour) return risk;
                least = Math.Min(least, risk);
            }
            return least;
        }

        // Asked for with every redraw, so what was worked out is kept.
        private double RiskOf(FallRisk kit)
        {
            if (risks.TryGetValue(kit, out double risk)) return risk;
            if (MustWait()) return 0; // nobody reads this answer, see OutlookSoon
            if (risks.Count >= KeptRisks) risks.Clear();
            return risks[kit] = kit.Begins > 0 ? kit.SoonFrom() : kit.PerHour();
        }

        /// <summary>This potion carries the player through a whole night against this enemy, also with the bad luck of a night.</summary>
        public bool IsStrongEnough(ItemDefinition potion, CombatEnemyDefinition enemy, string style) =>
            potion != null && enemy != null && !CanBeCrushed(enemy, style) && MakesUpForBlows(potion, enemy, ValidStyle(style));

        /// <summary>Strong enough for all blows but the crushing ones.</summary>
        private bool MakesUpForBlows(ItemDefinition potion, CombatEnemyDefinition enemy, string style) =>
            HoldsOut(potion, enemy, style) || !enemy.IsBoss && FallsByBlows(potion, enemy, style) <= RiskAnHour;

        /// <summary>The same for a whole dungeon with its boss: no potion is needed at all, or no fall in many tried runs with bad luck.</summary>
        public bool IsStrongEnough(ItemDefinition potion, DungeonDefinition dungeon, string styleId) =>
            potion != null && dungeon != null && !CanBeCrushed(dungeon, styleId) && Try(potion, dungeon, ValidStyle(styleId), RunAmmo(dungeon, ValidStyle(styleId)), double.PositiveInfinity).holds;

        /// <summary>The same for a screen: tries a few runs on, and answers null as long as it is not known.</summary>
        /// <param name="rest">For the run that goes on now: the arrows or runes only have to last to its end.</param>
        private bool? IsStrongEnoughSoon(ItemDefinition potion, DungeonDefinition dungeon, string style, bool rest = false) =>
            CanBeCrushed(dungeon, style) ? false : Try(potion, dungeon, style, RunAmmo(dungeon, style, rest), Patience) is { isOver: true } trial ? trial.holds : null;

        private Trial Try(ItemDefinition potion, DungeonDefinition dungeon, string style, ItemDefinition ammo, double milliseconds)
        {
            int quarters = QuartersBefore, gear = GearOf(style, potion), level = skills.GetLevel(style), defence = skills.GetLevel("defence");
            var key = (dungeon, style, potion.Id, ammo?.Id ?? "");
            trials.TryGetValue(key, out var trial);
            // Who was safe there is safe with a higher level too, and with more health.
            bool known = trial != null && trial.gear == gear && (trial.styleLevel == level && trial.defenceLevel == defence && trial.quarters == quarters
                || trial.isOver && trial.holds && trial.quarters <= quarters && trial.styleLevel <= level && trial.defenceLevel <= defence);
            if (!known)
                trials[key] = trial = new Trial
                    { gear = gear, quarters = quarters, styleLevel = level, defenceLevel = defence, least = style == "magic" ? LeastOfAMage : LeastReserve, before = trial is { isOver: true } ? trial.holds : trial?.before };
            if (trial.isOver) return trial;
            // With a potion that makes up for the hardest blows there no luck can be bad enough.
            if (trial.runs == 0 && dungeon.Waves.All(w => HoldsOut(potion, w.Enemy, style))) { trial.isOver = trial.holds = true; return trial; }
            bool isMage = style == "magic" && !EnemiesDodge.IsOn;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                // First the worst luck there is. Then every run has a luck of its own, worse than a real one, and the same question gets the same answer.
                bool worst = trial.runs == 0;
                int before = trial.runs - 1, inARow = RunsInARow;
                if (isMage && before >= TriedRuns) (before, inARow) = (before - TriedRuns, RunsInALongRow);
                if (worst) trial.carried = new RunStart { Health = PlayerMaximumHealth };
                else if (before % inARow == 0 || trial.carried == null) trial.carried = StartOf(style, before / inARow % (TriedRuns / RunsInARow), quarters);
                var run = PlayWith(ammo, dungeon, style, potion, worst ? null : trial.runs, out _, trial.carried, EnemiesDodge.IsOn ? RareLuck : trial.again ? FairerLuck(trial.length) : TrialLuck);
                if (worst) trial.length = trial.carried.Seconds;
                if (trial.again) trial.seconds += trial.carried.Seconds;
                if (!worst) trial.worstLeft = Math.Min(trial.worstLeft, trial.carried.Reserve);
                if (run.CanFall && !worst && !trial.again && !EnemiesDodge.IsOn && !isMage) (trial.again, trial.runs) = (true, 0);
                else trial.isOver = worst ? run.IsHarmless && LastsWithoutPotions(dungeon, style, potion, ammo, quarters)
                    : run.CanFall || (trial.again ? trial.seconds >= FairerHours * 3600
                        : trial.runs == TriedRuns && !(isMage && trial.worstLeft < LittleLeft) || trial.runs == TriedRuns + LongRows * RunsInALongRow);
                trial.holds = trial.isOver && !run.CanFall;
                if (EnemiesDodge.IsOn && !worst)
                {
                    JudgeByReserve(trial);
                    if (run.CanFall) trial.carried = null; // the next one begins anew
                }
                trial.runs++;
            } while (!trial.isOver && watch.Elapsed.TotalMilliseconds < milliseconds);
            return trial;
        }

        /// <summary>
        /// While enemies dodge, the runs are tried with <see cref="RareLuck"/>. Bad runs come more often then, and each one counts only as much as it is rarer in a real fight
        /// (<see cref="RunStart.Weight"/>). Together with how near the others came to a fall (<see cref="NearFalls"/>) that says how often one really comes, even when it is once
        /// in ten thousand runs.
        /// </summary>
        private static void JudgeByReserve(Trial trial)
        {
            const double allowed = RiskAnHour / 10;
            trial.seconds += trial.carried.Seconds;
            trial.reserves.Add((trial.carried.Reserve, trial.carried.Weight));
            if (trial.carried.Reserve < trial.least) trial.lost += trial.carried.Weight;
            trial.holds = false;
            trial.isOver = trial.lost > allowed * RareHours; // more than may be lost in all the hours
            if (trial.isOver || trial.runs % TriedRuns != 0) return;
            double distance = NearFalls.Distance(trial.reserves), hours = trial.seconds / 3600, aRun = allowed * hours / trial.runs;
            bool Holds(double times) => trial.lost <= allowed * times * hours && distance >= NearFalls.DistanceOf(aRun * times);
            trial.holds = Holds(1);
            // Far above what is allowed a part of the hours is enough, and far below too when one more blow could always have been taken. With less than that left a few runs can
            // miss the one bad moment, and where a potion hardly ever has to wait, only all the hours can say how it ends when it does.
            double least = trial.reserves.Min(r => r.left);
            trial.isOver = hours >= (trial.least == LeastOfAMage && least < NearForAMage ? LongerForAMage : 1) * RareHours || !Holds(FarFrom) || !double.IsInfinity(distance) && Holds(1.0 / FarFrom) && least >= 1;
        }

        /// <summary>
        /// One run that costs no potion says nothing about the next one: the health is not full again between two runs. Only who drinks nothing in a whole row of them
        /// with the worst luck needs no potion there. All others are tried out like everybody, or the weakest potion would be called strong enough and fail an hour later.
        /// </summary>
        private bool LastsWithoutPotions(DungeonDefinition dungeon, string style, ItemDefinition potion, ItemDefinition ammo, int quarters)
        {
            var row = StartOf(style, 0, quarters);
            for (int i = 0; i < RunsInARow; i++)
                if (!PlayWith(ammo, dungeon, style, potion, null, out _, row).IsHarmless) return false;
            return true;
        }

        // How full the special attacks are when a row of runs begins: as now, then spread evenly over all they can be.
        private RunStart StartOf(string style, int row, int quarters = 4)
        {
            var fight = new SpecialFight(Specials, true);
            if (row == 0) fight.ChargeLike(Special);
            else fight.ChargeTo(style, skills.GetLevel(style), row * .754877666 % 1, row * .569840291 % 1);
            var hits = new HitLuck(() => UnityEngine.Random.value, row * .414213562 % 1 - row * .732050808 % 1); // as much due as in the middle of a night
            return new RunStart { Special = fight, Hits = hits, Health = Math.Max(1, quarters * PlayerMaximumHealth / 4) };
        }

        private sealed class BareRuns
        {
            public int kit, runs, falls;
            public RunStart carried;
        }

        private readonly Dictionary<(DungeonDefinition dungeon, string style, string ammo), BareRuns> bareRuns = new();
        private const int TriedBareRuns = 100;

        /// <summary>In a dungeon without a potion: the time until a run is lost on average, by runs that are tried out a few with every picture.</summary>
        private double SecondsByBareRuns()
        {
            int kit = KitOf(ActiveSkillId, null);
            var ammo = RunAmmo(activeDungeon, ActiveSkillId, true);
            var key = (activeDungeon, ActiveSkillId, ammo?.Id ?? "");
            if (!bareRuns.TryGetValue(key, out var tried) || tried.kit != kit)
                bareRuns[key] = tried = new BareRuns { kit = kit, carried = new RunStart { Special = StartOf(ActiveSkillId, 0).Special, Health = PlayerHealth } };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (tried.runs < TriedBareRuns && (tried.runs == 0 || watch.Elapsed.TotalMilliseconds < Patience))
                if (PlayWith(ammo, activeDungeon, ActiveSkillId, null, ++tried.runs, out _, tried.carried).CanFall) tried.falls++;
            return tried.falls == 0 ? double.PositiveInfinity : Pace.seconds * tried.runs / tried.falls;
        }

        // What changes how a dungeon goes.
        private int KitOf(string style, ItemDefinition potion) => HashCode.Combine(GearOf(style, potion), skills.GetLevel(style), skills.GetLevel("defence"));

        // The same without the levels. The arrows or runes of a run are asked for beside it (RunAmmo), and here only the points or the element that is chosen for them.
        private int GearOf(string style, ItemDefinition potion) => HashCode.Combine(equipment?.Version ?? 0,
            Specials.Version, StanceOf(style), UsesAmmo(style) ? Chosen(style) : DamageTypeOf(style), SteadySpeed(style), potion != null ? PotionHealing(potion) : 0, AutoPotionPercent, IsOldRule(style));

        /// <summary>The potions that are drunk next are too weak for the fight that runs: the player can fall at any time.</summary>
        public bool PotionTooWeak => CurrentEnemy != null && NextPotion is { } potion && !(activeDungeon == null
            ? IsStrongEnough(potion, CurrentEnemy, ActiveSkillId)
            // After a new level the runs are tried out again; until then the answer from before stands.
            : IsStrongEnoughSoon(potion, activeDungeon, ActiveSkillId, true) ?? trials[(activeDungeon, ActiveSkillId, potion.Id, RunAmmo(activeDungeon, ActiveSkillId, true)?.Id ?? "")].before ?? true);

        /// <summary>For the fight that runs. A better kind that lies in the bank is named.</summary>
        private string TooWeakNow() => TooWeakWith(NextPotion, p =>
            activeDungeon != null ? IsStrongEnoughSoon(p, activeDungeon, ActiveSkillId, true) == true : IsStrongEnough(p, CurrentEnemy, ActiveSkillId),
            activeDungeon != null ? IsArmourTooOld(activeDungeon, ActiveSkillId) : IsArmourTooOld(CurrentEnemy, ActiveSkillId), activeDungeon != null);

        private string TooWeakWith(ItemDefinition potion, Func<ItemDefinition, bool> isStrong, bool oldArmour, bool inDungeon)
        {
            var better = PotionKinds.FirstOrDefault(p => p != potion && inventory.Count(p.Id) > 0 && isStrong(p));
            // Where a kind that the player does not have would do, new armour is not the shortest way.
            if (better == null && inDungeon && PotionKinds.FirstOrDefault(p => p.HealingAmount > potion.HealingAmount && isStrong(p)) is { } other)
                return $"{potion.DisplayName}s are too weak here: you can fall at any time. {other.DisplayName}s are strong enough{WaysTo(other)}.";
            return better == null ? oldArmour ? $"{potion.DisplayName}s are too weak here: you can fall at any time. {OldArmourText} {NewSetText}" : TooWeakText(potion)
                : $"{potion.DisplayName}s are too weak here: you can fall at any time. Put your {better.DisplayName}s in the potion slot.";
        }

        /// <summary>Where a potion comes from, in words: "brew them at Alchemy 88, or trade marks with Garrick".</summary>
        internal Func<ItemDefinition, string> PotionWays;
        private string WaysTo(ItemDefinition potion) => PotionWays?.Invoke(potion) is { Length: > 0 } ways ? $": {ways}" : "";

        public const string OldArmourText = "Your armor is too old for this fight.", NewSetText = "A set for your own level helps most.";

        /// <summary>
        /// The one judgement whether old armour is why this fight is lost: the enemy cuts through it, and neither the potion that is next
        /// nor one that lies in the bank makes up for that. The cards ask it before the fight, the fight page during it and the window after a fall.
        /// </summary>
        public bool IsLostByOldArmour(CombatEnemyDefinition enemy, string styleId)
        {
            string style = ValidStyle(styleId);
            if (enemy == null || !IsArmourTooOld(enemy, style) || CanBeCrushed(enemy, style)) return false;
            return InArea(enemy, style, () => NextPotion is { } next
                ? !IsStrongEnough(next, enemy, style) && !PotionKinds.Any(p => p != next && inventory.Count(p.Id) > 0 && IsStrongEnough(p, enemy, style))
                : SecondsByPotions(PlayerMaximumHealth) < HeldSeconds);
        }

        private bool IsLostByOldArmour(DungeonDefinition dungeon, string style) => IsArmourTooOld(dungeon, style) && !CanBeCrushed(dungeon, style)
            && (NextPotion is not { } next || !IsStrongEnough(next, dungeon, style) && !PotionKinds.Any(p => p != next && inventory.Count(p.Id) > 0 && IsStrongEnough(p, dungeon, style)));

        /// <summary>The same for the last fight that was begun.</summary>
        public bool IsLastFightLostByOldArmour =>
            LastFight.dungeon != null ? IsLostByOldArmour(LastFight.dungeon, LastFight.style) : IsLostByOldArmour(LastFight.enemy, LastFight.style);


        // Reads a number of a fight in an area, whatever goes on now.
        private T InArea<T>(CombatEnemyDefinition enemy, string style, Func<T> read)
        {
            var dungeon = activeDungeon;
            activeDungeon = null;
            try { return As(enemy, style, read); }
            finally { activeDungeon = dungeon; }
        }

        private bool IsArmourTooOld(CombatEnemyDefinition enemy, string style) => OldArmourOf(enemy, style) > 1;
        private bool IsArmourTooOld(DungeonDefinition dungeon, string style) => dungeon.Waves.Any(w => IsArmourTooOld(w.Enemy, style));

        /// <summary>
        /// The kind that would be drunk next in the last fight, when it is too weak there and the bank has none that is strong
        /// enough. Going back into that fight would end in a sure fall. Null when all is well, or when there is no potion at all.
        /// </summary>
        public ItemDefinition OnlyWeakPotion =>
            NextPotion is { } next && !SuitsLastFight(next) && !PotionsInOrder().Any(p => SuitsLastFight(p.potion)) ? next : null;

        /// <summary>What a dungeon's card says before the player goes in alone: how well prepared they are and what the weak point is, in words. It never says how
        /// many potions the fight takes; "well prepared" is only said when nobody falls.</summary>
        public (string text, bool isReady) WhatToBring(DungeonDefinition dungeon, string styleId) =>
            WhatToBring(dungeon, ValidStyle(styleId), p => IsStrongEnough(p, dungeon, styleId));

        /// <summary>The same for the card on the screen, which must not stand still for it: ask again with the next picture until it is known.</summary>
        public (string text, bool isReady) WhatToBringSoon(DungeonDefinition dungeon, string styleId, out bool isKnown)
        {
            string style = ValidStyle(styleId);
            bool known = true;
            var bring = WhatToBring(dungeon, style, p => known && (IsStrongEnoughSoon(p, dungeon, style) is { } strong ? strong : known = false));
            isKnown = known;
            return known ? bring : (TryingOutText, true);
        }

        private (string text, bool isReady) WhatToBring(DungeonDefinition dungeon, string style, Func<ItemDefinition, bool> isStrong)
        {
            if (dungeon == null) return ("", true);
            var need = NeedOf(dungeon, style);
            bool crushed = CanBeCrushed(dungeon, style);
            if (crushed && need.CanFinish) return (CrushingTextFor(dungeon, style), false);
            // It is judged with makeshift arrows or weak spells then, so whatever is wrong the arrows and runes come first.
            if (!need.IsHarmless && LacksAmmo(dungeon, style) && !IsReadyWithoutAmmo(dungeon, style, need, isStrong))
                return (InWords(AmmoFor(style) == null ? $"Do not go in there like this: you have no {AmmoWord(style)}, so you do half the damage."
                    : $"Your {AmmoWord(style)} will not last for this dungeon. Bring more: without them you do half the damage.", style), false);
            if (!need.CanFinish) return ("Your hits are too weak to win here. Get a better weapon first.", false);
            if (need.IsHarmless) return ("You are stronger than everything in there.", true);
            if (RunPotion is not { } potion) return (IsHarmlessWhenWhole(dungeon, style) ? TooHurtText : "Do not go in there like this: your potion slot is empty.", false);
            if (!isStrong(potion)) return (TooWeakWith(potion, isStrong, IsArmourTooOld(dungeon, style), true) + ElementAdvice(dungeon, style), false);
            long held = PotionsFor(dungeon);
            string guard = GuardAdvice(style, dungeon.Waves.Select(w => w.Enemy).ToArray()) is { Length: > 0 } advice ? " " + advice : "", element = ElementAdvice(dungeon, style);
            if (held < need.Potions * FarTooFew) return ($"Do not go in there like this: you have far too few potions.{MoreOf(potion)}{element}{guard}", false);
            if (held < need.Potions) return ($"This will be close. Bring more potions, or stronger ones.{MoreOf(potion)}{element}{guard}", false);
            string ammo = AmmoWarning(dungeon, style) is { Length: > 0 } warning ? " " + warning : "";
            return (need.CanFall ? $"You look prepared, but with very bad luck you can still fall.{ammo}{guard}" : $"You look well prepared.{ammo}", true);
        }

        /// <summary>
        /// The second sentence of <see cref="WhatToBring(DungeonDefinition, string)"/> for whoever is prepared but will run out of arrows or runes. The card shows it as a warning. Empty when they last.
        /// </summary>
        public string AmmoWarning(DungeonDefinition dungeon, string styleId) => !LacksAmmo(dungeon, styleId) ? ""
            : AmmoFor(ValidStyle(styleId)) == null ? InWords($"But you have no {AmmoWord(ValidStyle(styleId))}, so you do half the damage.", styleId) : $"But your {AmmoWord(ValidStyle(styleId))} will not last for all of it.";

        /// <summary>This archer or mage has not enough arrows or runes for a whole run of the dungeon.</summary>
        public bool LacksAmmo(DungeonDefinition dungeon, string styleId) =>
            dungeon != null && ValidStyle(styleId) is var style && UsesAmmo(style) && !IsOldRule(style) && HasRequiredWeapon(style) && RunAmmo(dungeon, style) == null;

        // Strong enough for it even so.
        private bool IsReadyWithoutAmmo(DungeonDefinition dungeon, string style, RunNeed need, Func<ItemDefinition, bool> isStrong) =>
            need.CanFinish && RunPotion is { } potion && PotionsFor(dungeon) >= need.Potions && isStrong(potion);

        public const string TooHurtText = "You are too hurt for this. Rest first, or bring a potion.";

        // Only the health of now is in the way.
        private bool IsHarmlessWhenWhole(DungeonDefinition dungeon, string style) =>
            PlayerHealth < PlayerMaximumHealth && PlayOut(dungeon, style, null, null, out _).IsHarmless;

        /// <summary>The weak point of somebody who is not ready for this dungeon are the potions, not the weapon or an armour that a blow goes through.</summary>
        public bool LacksPotions(DungeonDefinition dungeon, string styleId) =>
            dungeon != null && NeedOf(dungeon, ValidStyle(styleId)).CanFinish && !CanBeCrushed(dungeon, ValidStyle(styleId));

        /// <summary>With less than this share of the potions a run can take it is hopeless, not close.</summary>
        private const double FarTooFew = .4;

        private string MoreOf(ItemDefinition potion) => PotionWays?.Invoke(potion) is { Length: > 0 } ways ? $" For more, {ways}." : "";

        /// <summary>How long a raid takes, and the chance to fall in it at which a potion is called too weak for its boss.</summary>
        private const double RaidSeconds = 600, RaidRisk = .25;

        private static readonly FightShape[] LongFight = { new() { Seconds = RaidSeconds } };

        /// <summary>The same question for the normal blows of a raid boss, or of the enemies of a dungeon done together, as hard as they are at the end of the fight.</summary>
        public bool IsStrongEnoughInGroup(ItemDefinition potion, RaidBoss boss, string styleId, int players) => FallsInGroup(potion, boss, styleId, players) <= RaidRisk;

        /// <summary>How often this player falls in a fight of ten minutes, in its worst part.</summary>
        internal double FallsInGroup(ItemDefinition potion, RaidBoss boss, string styleId, int players)
        {
            if (potion == null || boss == null || CanBeCrushed(boss, styleId)) return double.PositiveInfinity;
            double worst = 0;
            string style = ValidStyle(styleId);
            double strength = RaidCatalog.BlowStrength(boss, RaidTemper.Furious, RaidSeconds, players); // whoever is called ready stands its worst mood too
            for (int phase = 0; phase < boss.Phases; phase++)
            {
                var foe = boss.Foe(phase, BestStyleLevel);
                int blow = Math.Max(1, (int)Math.Round(IncomingDamageFrom(foe, style) * strength));
                if (blow * BossMoves.HardestBlow(foe, HeavyThrough(style)) >= PlayerMaximumHealth) return double.PositiveInfinity; // no potion helps against that
                var fight = new FallRisk
                {
                    Health = PlayerMaximumHealth, DrinkAt = AutoPotionHealth, Heal = PotionHealing(potion, style), Blow = blow, BlowWhenLow = AtLowHealth(blow, style, 1),
                    Barrier = MaximumBarrierFor(style), Avoid = Math.Min(1, (BlockChanceFor(style) + EvasionFor(style)) / 100.0),
                    Interval = foe.AttackInterval, Fights = LongFight,
                };
                worst = Math.Max(worst, RiskOf(fight) * RaidSeconds / 3600);
            }
            return worst;
        }

        public static string TooWeakText(ItemDefinition potion, string where = "here") =>
            $"{potion.DisplayName}s are too weak {where}: you can fall at any time. Better armor or a stronger potion helps.";
    }
}
