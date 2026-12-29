using System;
using System.Collections.Generic;
using Pachari.Localization;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a boss move does.</summary>
    public enum MoveKind
    {
        /// <summary>One hard blow; the boss needs a breath after it, so its next one is light.</summary>
        Crush,
        /// <summary>Three light blows at once.</summary>
        Flurry,
        /// <summary>A light blow that leaves a cloud: it hurts once a second for a while.</summary>
        Cloud,
        /// <summary>It hardens: the player's next hits do less.</summary>
        Harden,
        /// <summary>The player's next hit comes later.</summary>
        Daze
    }

    /// <summary>What a move looks like: colours and shapes made in code (BossMoveFx).</summary>
    public enum MoveLook { Quake, Fire, Poison, Frost, Water, Sand, Night, Stars, Light, Thorns, Stone, Gears }

    /// <summary>A named move of one boss.</summary>
    public sealed class BossMove
    {
        private readonly string name;
        public string Id { get; }
        public MoveKind Kind { get; }
        public MoveLook Look { get; }
        public string Name => PachariLocalization.Get($"move.{Id}", name);
        /// <summary>The heavy blow of a strong enemy, not the move of a boss: just the blow, no help from the warning for the class.</summary>
        public bool IsOfStrong { get; }
        internal BossMove(string name, MoveKind kind, MoveLook look, bool isOfStrong = false)
        { IsOfStrong = isOfStrong; Id = name.ToLowerInvariant().Replace(' ', '_').Replace("'", ""); this.name = name; Kind = kind; Look = look; }

        /// <summary>What it does, in one short sentence.</summary>
        public string Text => Kind switch
        {
            MoveKind.Crush => "One hard blow, then a light one.",
            MoveKind.Flurry => "Three light blows at once.",
            MoveKind.Cloud => $"A light blow that goes on hurting for {BossMoves.CloudSeconds} seconds.",
            MoveKind.Harden => $"Your next {BossMoves.HardHits} hits do {BossMoves.HardPercent}% less.",
            _ => "Your next hit comes later."
        };
    }

    /// <summary>
    /// The moves of every boss. They take the place of normal blows and add up to the same damage, so a boss is not
    /// stronger than before: it is more to see, and the player's own defence has something to answer. FairFightTests plays
    /// out the worst luck of every one of them.
    /// </summary>
    public static class BossMoves
    {
        /// <summary>The warning fills for this long before the move. Longer than the wait between two potions: whoever is too
        /// weak for the move has time to drink first.</summary>
        public const double WarnSeconds = 3.5;
        /// <summary>At least this long between two moves, and before the first one.</summary>
        private const double BetweenSeconds = 11, FirstSeconds = 5;
        public const int CloudSeconds = 4, HardHits = 3, HardPercent = 25;
        internal const double DazeBlow = .8, DazeWait = .5;
        // The whole damage of a move in normal blows; what is more than one is taken off the next blow.
        private const double CrushTotal = 1.5, SpreadTotal = 1.2;
        /// <summary>The part of a cloud that lands at once. The rest comes in the seconds after it.</summary>
        internal const double CloudAtOnce = 1 / 3.0;
        internal const int FlurryHits = 3;
        /// <summary>The warning helps: a knight is this much more likely to block the move, an archer to dodge it (in points), and a
        /// mage gets this share of the barrier back just before it.</summary>
        public const int WarnedBlock = 20, WarnedEvasion = 12;
        public const double WarnedBarrier = .25;
        /// <summary>With the warning a move is blocked or dodged this often at most, in percent: one in ten always gets through.</summary>
        public const int MostWarned = 90;

        internal static BossMove Move(string name, MoveKind kind, MoveLook look) => new(name, kind, look);

        private static readonly Dictionary<string, BossMove[]> Book = new(StringComparer.Ordinal)
        {
            // Dungeons
            ["hobgoblin_chief"] = new[] { Move("Skull Splitter", MoveKind.Crush, MoveLook.Quake), Move("War Cry", MoveKind.Daze, MoveLook.Fire) },
            ["geode_warden"] = new[] { Move("Lantern Flare", MoveKind.Daze, MoveLook.Light), Move("Rock Fall", MoveKind.Crush, MoveLook.Stone), Move("Crystal Shell", MoveKind.Harden, MoveLook.Frost) },
            ["kiln_king"] = new[] { Move("Furnace Breath", MoveKind.Cloud, MoveLook.Fire), Move("Molten Hammer", MoveKind.Crush, MoveLook.Quake) },
            ["drowned_crown"] = new[] { Move("Drowning Tide", MoveKind.Cloud, MoveLook.Water), Move("Crown of Spray", MoveKind.Flurry, MoveLook.Water), Move("Deep Pull", MoveKind.Daze, MoveLook.Night) },
            ["antler_saint"] = new[] { Move("Over the Shoulder", MoveKind.Crush, MoveLook.Quake), Move("Half a Breath Early", MoveKind.Flurry, MoveLook.Light), Move("Closed Guard", MoveKind.Harden, MoveLook.Stone) },
            ["eclipse_queen"] = new[] { Move("Warm Hands", MoveKind.Cloud, MoveLook.Fire), Move("Burning Curtain", MoveKind.Flurry, MoveLook.Fire), Move("Is Everybody Warm", MoveKind.Daze, MoveLook.Light) },
            ["astral_hydra"] = new[] { Move("Five Heads", MoveKind.Flurry, MoveLook.Quake), Move("Starfire", MoveKind.Cloud, MoveLook.Stars), Move("Tail Sweep", MoveKind.Crush, MoveLook.Quake) },
            ["hollow_sovereign"] = new[] { Move("Like an Umbrella", MoveKind.Crush, MoveLook.Night), Move("Once More", MoveKind.Flurry, MoveLook.Light), Move("Do Sit Down", MoveKind.Daze, MoveLook.Night) },
            ["clock_king"] = new[] { Move("Twelve Strikes", MoveKind.Flurry, MoveLook.Gears), Move("Stopped Clock", MoveKind.Daze, MoveLook.Light), Move("Falling Weight", MoveKind.Crush, MoveLook.Gears) },
            ["winter_king"] = new[] { Move("Axe of Winter", MoveKind.Crush, MoveLook.Frost), Move("Blizzard", MoveKind.Cloud, MoveLook.Frost), Move("Ice Armor", MoveKind.Harden, MoveLook.Frost) },
            ["sun_queen"] = new[] { Move("Burning Gaze", MoveKind.Cloud, MoveLook.Fire), Move("Sandstorm", MoveKind.Daze, MoveLook.Sand), Move("Sunspear", MoveKind.Crush, MoveLook.Light) },
            [TowerCatalog.KingId] = new[] { Move("Hush", MoveKind.Daze, MoveLook.Night), Move("A Cold Hand", MoveKind.Crush, MoveLook.Frost) },
            // Areas
            ["star_tyrant"] = new[] { Move("Star Hammer", MoveKind.Crush, MoveLook.Stars), Move("Cold Orbit", MoveKind.Daze, MoveLook.Stars) },
            ["ancient_dragon"] = new[] { Move("Dragon Breath", MoveKind.Cloud, MoveLook.Fire), Move("Wing Storm", MoveKind.Flurry, MoveLook.Sand), Move("Iron Scales", MoveKind.Harden, MoveLook.Stone) },
            // Raids
            ["mirejaw"] = new[] { Move("Mud Breath", MoveKind.Cloud, MoveLook.Poison), Move("Death Roll", MoveKind.Flurry, MoveLook.Water), Move("Tail Slam", MoveKind.Crush, MoveLook.Quake) },
            ["tidemother"] = new[] { Move("Flood Wave", MoveKind.Crush, MoveLook.Water), Move("Salt Mist", MoveKind.Cloud, MoveLook.Water), Move("Song of the Deep", MoveKind.Daze, MoveLook.Night) },
            ["galeshriek"] = new[] { Move("Cliff Dive", MoveKind.Crush, MoveLook.Quake), Move("Thunder Cry", MoveKind.Daze, MoveLook.Light), Move("Storm of Feathers", MoveKind.Flurry, MoveLook.Sand) },
            ["cinderhorn"] = new[] { Move("Horn Charge", MoveKind.Crush, MoveLook.Quake), Move("Black Glass Skin", MoveKind.Harden, MoveLook.Stone), Move("Heart of the Furnace", MoveKind.Cloud, MoveLook.Fire) },
            ["nightmaw"] = new[] { Move("Bite of Night", MoveKind.Crush, MoveLook.Night), Move("Swallowed Light", MoveKind.Daze, MoveLook.Night), Move("Falling Stars", MoveKind.Flurry, MoveLook.Stars) },
            ["duskwyrm"] = new[] { Move("Dusk Breath", MoveKind.Cloud, MoveLook.Night), Move("Midnight Claws", MoveKind.Flurry, MoveLook.Stars), Move("Scales of Night", MoveKind.Harden, MoveLook.Night) },
            ["weekend_giant"] = new[] { Move("Boulder Throw", MoveKind.Crush, MoveLook.Stone), Move("Stone Skin", MoveKind.Harden, MoveLook.Stone), Move("Ground Stomp", MoveKind.Daze, MoveLook.Quake) },
        };

        public static IReadOnlyList<BossMove> Of(string enemyId) => enemyId != null && Book.TryGetValue(enemyId, out var moves) ? moves : Array.Empty<BossMove>();
        /// <summary>The last boss hits so hard and so often that a move cannot be harder than a normal blow: it only looks so.</summary>
        private const string HardestBoss = "hollow_sovereign";

        /// <summary>The whole damage of a move, as a multiple of a normal blow.</summary>
        internal static double TotalOf(string enemyId, BossMove move) =>
            move.Kind is MoveKind.Harden or MoveKind.Daze || enemyId == HardestBoss ? 1 : move.Kind == MoveKind.Crush ? CrushTotal : SpreadTotal;
        public static IEnumerable<string> Bosses => Book.Keys;

        /// <summary>Big, slow enemies that are no bosses and wind up for one heavy blow. The one before it is lighter by as much, so at no
        /// moment have they done more damage than with even blows.</summary>
        private static readonly Dictionary<string, BossMove[]> StrongBook = new(StringComparer.Ordinal)
        {
            ["boglurker"] = Strong("Bog Slam", MoveLook.Water),
            ["cave_troll"] = Strong("Troll Fist", MoveLook.Quake),
            ["crystal_golem"] = Strong("Crystal Fist", MoveLook.Frost),
            ["ash_drake"] = Strong("Ember Tail", MoveLook.Fire),
            ["reef_marauder"] = Strong("Anchor Swing", MoveLook.Water),
            ["thorn_treant"] = Strong("Falling Bough", MoveLook.Thorns),
            ["obsidian_golem"] = Strong("Black Glass Fist", MoveLook.Stone),
            ["blackguard"] = Strong("Gate Blow", MoveLook.Night),
            ["glacier_golem"] = Strong("Ice Fist", MoveLook.Frost),
            ["night_drake"] = Strong("Night Dive", MoveLook.Night),
            ["linen_guardian"] = Strong("Tomb Door", MoveLook.Sand),
            ["stellar_colossus"] = Strong("Star Step", MoveLook.Stars),
        };
        private static BossMove[] Strong(string name, MoveLook look) => new[] { new BossMove(name, MoveKind.Crush, look, true) };
        public static IEnumerable<string> StrongEnemies => StrongBook.Keys;
        /// <summary>The heavy blow of a strong enemy and the one before it, as multiples of a normal blow.</summary>
        internal const double StrongBlow = CrushTotal, LightBefore = 2 - CrushTotal;

        /// <summary>The heavy blows of this enemy, whether it is a boss or just strong; none for all the others.</summary>
        public static IReadOnlyList<BossMove> HeavyOf(CombatEnemyDefinition foe) =>
            foe == null ? Array.Empty<BossMove>() : foe.IsBoss && Of(foe.Id).Count > 0 ? Of(foe.Id) : IsStrong(foe) ? StrongBook[foe.Id] : Array.Empty<BossMove>();

        /// <summary>One of the strong enemies: no moves of a boss, but a heavy blow of its own.</summary>
        public static bool IsStrong(CombatEnemyDefinition foe) => foe?.Id != null && StrongBook.ContainsKey(foe.Id);

        /// <summary>This many first blows of a fight in normal ones: less when some of them are withstood, and for a strong enemy that falls before its heavy blow.</summary>
        /// <param name="through">The part of a heavy blow that gets through the guard.</param>
        public static double DamageOf(CombatEnemyDefinition foe, double blows, double through)
        {
            if (!IsStrong(foe)) return blows * (1 - HeavyShare(foe, blows) * (1 - through));
            var (first, every) = RhythmOf(foe.AttackInterval);
            bool IsHeavy(int blow) => blow >= first && (blow - first) % every == 0;
            double done = 0;
            for (int blow = 1; blow < blows + 1; blow++)
                done += Math.Min(1, blows - blow + 1) * (IsHeavy(blow) ? StrongBlow * through : IsHeavy(blow + 1) ? LightBefore : 1);
            return done;
        }

        /// <summary>How many of this many first blows of a fight are heavy.</summary>
        public static double HeavyBlows(CombatEnemyDefinition foe, double blows)
        {
            if (HeavyOf(foe).Count == 0) return 0;
            var (first, every) = RhythmOf(foe.AttackInterval);
            return blows < first ? 0 : 1 + Math.Floor((blows - first) / every);
        }

        /// <summary>The part of the damage of these blows that comes in heavy ones, from 0 to 1.</summary>
        public static double HeavyShare(CombatEnemyDefinition foe, double blows)
        {
            var moves = HeavyOf(foe);
            if (moves.Count == 0 || blows <= 0) return 0;
            var (first, every) = RhythmOf(foe.AttackInterval);
            int all = Math.Clamp((int)Math.Round(blows), 1, 600), number = 0;
            double heavy = 0;
            for (int blow = first; blow <= all; blow += every) heavy += TotalOf(foe.Id, moves[number++ % moves.Count]);
            return Math.Min(1, heavy / all);
        }

        /// <summary>The most a move takes before a potion can help, as a multiple of a normal blow.</summary>
        public static double WorstOf(string enemyId, BossMove move) => TotalOf(enemyId, move);

        /// <summary>The hardest blow of this enemy, as a multiple of a normal one.</summary>
        /// <param name="through">The part of a heavy blow that gets through the guard.</param>
        public static double HardestBlow(CombatEnemyDefinition foe, double through)
        {
            double hardest = 1;
            var moves = HeavyOf(foe);
            for (int i = 0; i < moves.Count; i++) hardest = Math.Max(hardest, TotalOf(foe.Id, moves[i]) * through);
            return hardest;
        }

        /// <summary>One of how many blows is a move, and which one is the first, for a boss that hits this often.</summary>
        internal static (int first, int every) RhythmOf(double interval) =>
            (Math.Max(2, (int)Math.Ceiling(FirstSeconds / interval)), Math.Max(3, (int)Math.Ceiling(BetweenSeconds / interval)));
    }

    /// <summary>One blow of a boss as it lands: how hard, and the move it is part of.</summary>
    public readonly struct BossBlow
    {
        public readonly BossMove Move;
        /// <summary>A multiple of the normal blow, for each of its hits.</summary>
        public readonly double Strength;
        public readonly int Hits;
        public BossBlow(BossMove move, double strength, int hits = 1) { Move = move; Strength = strength; Hits = hits; }
    }

    /// <summary>
    /// Counts the blows of the boss that is being fought and says which are moves. Both fights use it (the normal one and the
    /// raids). It goes by blows, not by a clock of its own, so a fight while the game is closed has the same moves.
    /// </summary>
    public sealed class BossMoveClock
    {
        private string enemyId;
        private BossMove[] moves = Array.Empty<BossMove>(); // asked several times for every blow, and a time for the potions goes through some 60,000 of them
        private double interval = 1, weaker;
        private int blow, first, every, hardHits, cloudTicks;
        private bool isLightBefore;
        private double cloudTimer, cloudTick;

        /// <summary>A move lands now. Comes before its blow.</summary>
        public event Action<BossMove> Landed;

        /// <summary>A new enemy, with its moves from the start.</summary>
        public void Start(CombatEnemyDefinition foe)
        {
            enemyId = foe?.Id;
            moves = ArrayOf(BossMoves.HeavyOf(foe));
            isLightBefore = BossMoves.IsStrong(foe);
            interval = foe?.AttackInterval ?? 1;
            (first, every) = BossMoves.RhythmOf(interval);
            blow = hardHits = cloudTicks = 0;
            weaker = 0;
        }

        /// <summary>The boss has changed. Its moves go on where they were, under other names: they are of the same kinds in the same order.</summary>
        public void Become(SecondForm form)
        {
            if (form != null && form.Moves.Count == moves.Length) moves = ArrayOf(form.Moves);
        }

        private static BossMove[] ArrayOf(IReadOnlyList<BossMove> list) => list as BossMove[] ?? System.Linq.Enumerable.ToArray(list);

        private bool IsMove(int number) => moves.Length > 0 && number >= first && (number - first) % every == 0;
        private BossMove MoveAt(int number) => moves[(number - first) / every % moves.Length];

        /// <summary>The move that comes next, and in how many seconds.</summary>
        /// <param name="sinceBlow">Seconds since the last blow.</param>
        public (BossMove move, double seconds) Coming(double sinceBlow)
        {
            if (moves.Length == 0) return (null, 0);
            int number = blow + 1 <= first ? first : first + ((blow - first) / every + 1) * every;
            return (MoveAt(number), Math.Max(0, (number - blow) * interval - sinceBlow));
        }

        /// <summary>The move being warned of, with how hard it can hit; null when none is near.</summary>
        /// <param name="through">The part of a heavy blow that gets through the guard; 1 without one.</param>
        public (BossMove move, double seconds, double worst) Warning(double sinceBlow, double through = 1)
        {
            if (moves.Length == 0) return (null, 0, 0);
            var (move, seconds) = Coming(sinceBlow);
            return seconds <= BossMoves.WarnSeconds ? (move, seconds, BossMoves.WorstOf(enemyId, move) * through) : (null, 0, 0);
        }

        /// <summary>The next blow.</summary>
        /// <param name="through">The part of a heavy blow that gets through the guard; 1 without one.</param>
        public BossBlow Next(double sinceBlow, double through = 1)
        {
            blow++;
            if (moves.Length == 0) return new BossBlow(null, 1);
            if (!IsMove(blow))
            {
                double strength = isLightBefore && IsMove(blow + 1) ? BossMoves.LightBefore : 1 - weaker;
                weaker = 0;
                return new BossBlow(null, strength);
            }
            var move = MoveAt(blow);
            Landed?.Invoke(move);
            double total = BossMoves.TotalOf(enemyId, move);
            switch (move.Kind)
            {
                case MoveKind.Crush:
                    weaker = isLightBefore ? 0 : total - 1;
                    return new BossBlow(move, total * through);
                case MoveKind.Flurry:
                    weaker = total - 1;
                    return new BossBlow(move, total * through / BossMoves.FlurryHits, BossMoves.FlurryHits);
                case MoveKind.Cloud:
                    weaker = total - 1;
                    cloudTick = total * through * (1 - BossMoves.CloudAtOnce) / BossMoves.CloudSeconds;
                    cloudTicks = BossMoves.CloudSeconds;
                    cloudTimer = sinceBlow;
                    return new BossBlow(move, total * through * BossMoves.CloudAtOnce);
                case MoveKind.Harden:
                    hardHits = BossMoves.HardHits;
                    return new BossBlow(move, through);
                default:
                    return new BossBlow(move, BossMoves.DazeBlow * through);
            }
        }

        public void Wait(double seconds) { if (cloudTicks > 0) cloudTimer += seconds; }
        public bool InCloud => cloudTicks > 0;
        /// <summary>How long ago the cloud should have hurt again; below zero when that is still to come.</summary>
        public double CloudDue => cloudTicks > 0 ? cloudTimer - 1 : double.NegativeInfinity;
        /// <summary>The cloud hurts once: a multiple of the normal blow.</summary>
        public double Cloud()
        {
            cloudTimer -= 1;
            cloudTicks--;
            return cloudTick;
        }

        public bool IsHard => hardHits > 0;
        /// <summary>What gets through of the player's next hit while the boss is hardened.</summary>
        public double HitThrough()
        {
            if (hardHits <= 0) return 1;
            hardHits--;
            return 1 - BossMoves.HardPercent / 100.0;
        }
    }
}
