using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a special attack is good at.</summary>
    public enum SpecialKind { Heavy, Quick, Wound, Guard, Heal, Boss, Crowd }

    /// <summary>One special attack: it charges while its style fights and goes off by itself with the next hit.</summary>
    public sealed class SpecialAttack
    {
        private readonly string name;

        public string Id { get; }
        public string Style { get; }
        public int Level { get; }
        public SpecialKind Kind { get; }
        /// <summary>Seconds of fighting until it is full.</summary>
        public int ChargeSeconds { get; }
        public string Name => PachariLocalization.Get($"special.{Id}", name);
        /// <summary>Where its picture is in Resources.</summary>
        public string Picture => "Pachari/Specials/" + Id;

        internal SpecialAttack(string id, string name, string style, int level, SpecialKind kind, int charge)
        { Id = id; this.name = name; Style = style; Level = level; Kind = kind; ChargeSeconds = charge; }

        /// <summary>
        /// Its damage as a share of what the player does in the time it charges. So every attack is worth about the same on
        /// average, with a quick weapon and with a slow one, and the long ones hit hardest.
        /// </summary>
        public double Share(bool boss) => Kind switch
        {
            SpecialKind.Wound => SpecialAttacks.UsualShare * 1.1, // some of it is lost when the enemy falls first
            SpecialKind.Guard => SpecialAttacks.UsualShare * .5,
            SpecialKind.Heal => SpecialAttacks.UsualShare * .7,
            SpecialKind.Boss => SpecialAttacks.UsualShare * (boss ? 1.5 : .6),
            SpecialKind.Crowd => SpecialAttacks.UsualShare * (boss ? .6 : 1.3),
            _ => SpecialAttacks.UsualShare
        };

        /// <summary>The same as seconds of normal hits.</summary>
        public double WorthSeconds(bool boss) => Share(boss) * ChargeSeconds;

        /// <summary>How many numbers it shows: the quick ones hit several times at once.</summary>
        public int Hits => Kind == SpecialKind.Quick ? SpecialAttacks.QuickHits : 1;

        /// <summary>What it does, in one sentence.</summary>
        public string Text
        {
            get
            {
                string Worth(bool boss) => $"{Math.Round(WorthSeconds(boss), 1):0.#} seconds";
                return Kind switch
                {
                    SpecialKind.Heavy => $"One heavy hit, worth {Worth(false)} of fighting.",
                    SpecialKind.Quick => $"{SpecialAttacks.QuickHits} quick hits at once, worth {Worth(false)} of fighting.",
                    SpecialKind.Wound => $"{WoundWord} the enemy for {SpecialAttacks.WoundSeconds} seconds, worth {Worth(false)} of fighting.",
                    SpecialKind.Guard => $"A light hit, and the next {SpecialAttacks.GuardedBlows} blows do nothing to you.",
                    SpecialKind.Heal => $"A hit worth {Worth(false)} of fighting that heals {SpecialAttacks.HealPercent}% of your health.",
                    SpecialKind.Boss => $"Best against bosses: worth {Worth(true)} of fighting there, {Worth(false)} elsewhere.",
                    _ => $"Best against normal enemies: worth {Worth(false)} of fighting, {Worth(true)} against bosses.",
                };
            }
        }

        private string WoundWord => Style == "melee" ? "Bleeds" : Style == "ranged" ? "Poisons" : "Burns";
    }

    /// <summary>The 18 special attacks and the numbers they share.</summary>
    public static class SpecialAttacks
    {
        public const int Slots = 2;
        /// <summary>What one attack adds to the damage over time. Two of them make the 10 to 15% (measured with crafted gear).</summary>
        public const double UsualShare = .08;
        public const int QuickHits = 4, WoundSeconds = 6, GuardedBlows = 2, HealPercent = 4;
        /// <summary>With one attack and an empty slot beside it, it charges this much faster. So the first one is worth nearly as much as two.</summary>
        public const double AloneFaster = 1.6;

        private static SpecialAttack New(string id, string name, string style, int level, SpecialKind kind, int charge) => new(id, name, style, level, kind, charge);

        public static readonly IReadOnlyList<SpecialAttack> All = new[]
        {
            New("heavy_blow", "Heavy Blow", "melee", 5, SpecialKind.Heavy, 22),
            New("deep_cut", "Deep Cut", "melee", 20, SpecialKind.Wound, 16),
            New("shield_wall", "Shield Wall", "melee", 35, SpecialKind.Guard, 30),
            New("flurry", "Flurry", "melee", 50, SpecialKind.Quick, 14),
            New("second_wind", "Second Wind", "melee", 70, SpecialKind.Heal, 25),
            New("giant_slayer", "Giant Slayer", "melee", 90, SpecialKind.Boss, 38),

            New("aimed_shot", "Aimed Shot", "ranged", 5, SpecialKind.Heavy, 24),
            New("arrow_rain", "Arrow Rain", "ranged", 20, SpecialKind.Quick, 13),
            New("smoke_step", "Smoke Step", "ranged", 35, SpecialKind.Guard, 28),
            New("poison_arrow", "Poison Arrow", "ranged", 50, SpecialKind.Wound, 18),
            New("thin_the_herd", "Thin the Herd", "ranged", 70, SpecialKind.Crowd, 20),
            New("dragon_piercer", "Dragon Piercer", "ranged", 90, SpecialKind.Boss, 40),

            New("firebrand", "Firebrand", "magic", 5, SpecialKind.Wound, 17),
            New("spark_storm", "Spark Storm", "magic", 20, SpecialKind.Quick, 12),
            New("mirror_ward", "Mirror Ward", "magic", 35, SpecialKind.Guard, 32),
            New("soul_sip", "Soul Sip", "magic", 50, SpecialKind.Heal, 24),
            New("falling_star", "Falling Star", "magic", 70, SpecialKind.Heavy, 34),
            New("banishing_light", "Banishing Light", "magic", 90, SpecialKind.Boss, 40),
        };

        private static readonly Dictionary<string, SpecialAttack> byId = All.ToDictionary(a => a.Id, StringComparer.Ordinal);
        private static readonly Dictionary<string, SpecialAttack[]> byStyle = All.GroupBy(a => a.Style).ToDictionary(g => g.Key, g => g.OrderBy(a => a.Level).ToArray());

        public static SpecialAttack Find(string id) => id != null && byId.TryGetValue(id, out var attack) ? attack : null;
        public static IReadOnlyList<SpecialAttack> Of(string style) => byStyle.TryGetValue(style ?? "", out var list) ? list : Array.Empty<SpecialAttack>();

        /// <summary>The most any two attacks add to the damage over time: the host of a raid allows for it.</summary>
        public static readonly double MostShare = All.GroupBy(a => a.Style).Max(g => g.Select(a => a.Share(true)).OrderByDescending(s => s).Take(Slots).Sum());

        /// <summary>The pair for a player who never chose: the two newest that are good in any fight.</summary>
        public static (SpecialAttack first, SpecialAttack second) Usual(string style, int level)
        {
            SpecialAttack newest = null, before = null;
            foreach (var attack in Of(style))
            {
                if (attack.Level > level || attack.Kind is SpecialKind.Guard or SpecialKind.Boss or SpecialKind.Crowd) continue;
                before = newest;
                newest = attack;
            }
            return before == null ? (newest, null) : (before, newest);
        }
    }

    /// <summary>
    /// Which two special attacks the player brings in each style. Without a choice of their own they get a good pair, that
    /// moves on as better ones open. A second set, for dungeons, raids and the tower, can be bought with contract marks.
    /// </summary>
    public sealed class SpecialLoadout
    {
        private readonly PlayerSkills skills;
        private readonly Dictionary<(string style, bool big), string[]> picks = new();

        public SpecialLoadout(PlayerSkills skills) => this.skills = skills;

        /// <summary>The player has a set of their own for dungeons, raids and the tower.</summary>
        public bool HasSecondSet { get; internal set; }
        public event Action Changed;
        /// <summary>Goes up with every change, so a running fight knows when to look again.</summary>
        public int Version { get; private set; }

        public bool IsOpen(SpecialAttack attack) => attack != null && skills.GetLevel(attack.Style) >= attack.Level;

        private (string, bool) Key(string style, bool big) => (style, big && HasSecondSet);

        /// <summary>True when the player chose this set; otherwise the game picks.</summary>
        public bool IsChosen(string style, bool big) => picks.ContainsKey(Key(style, big));

        /// <param name="big">In a dungeon, a raid or the tower.</param>
        public (SpecialAttack first, SpecialAttack second) For(string style, bool big)
        {
            if (!picks.TryGetValue(Key(style, big), out var chosen)) return SpecialAttacks.Usual(style, skills.GetLevel(style));
            SpecialAttack Open(string id) => SpecialAttacks.Find(id) is { } attack && attack.Style == style && IsOpen(attack) ? attack : null; // a fall can cost a level
            return (Open(chosen[0]), Open(chosen[1]));
        }

        /// <summary>Puts an attack into a slot; null empties it. One that is already in the other slot changes places.</summary>
        public bool Choose(string style, bool big, int slot, SpecialAttack attack)
        {
            if (slot < 0 || slot >= SpecialAttacks.Slots || attack != null && (attack.Style != style || !IsOpen(attack))) return false;
            var (first, second) = For(style, big);
            var now = new[] { first?.Id ?? "", second?.Id ?? "" };
            string id = attack?.Id ?? "";
            if (id.Length > 0 && now[1 - slot] == id) now[1 - slot] = now[slot];
            now[slot] = id;
            picks[Key(style, big)] = now;
            Tell();
            return true;
        }

        /// <summary>Back to the pair the game picks.</summary>
        public void UseUsual(string style, bool big)
        {
            if (picks.Remove(Key(style, big))) Tell();
        }

        internal void Tell() { Version++; Changed?.Invoke(); }

        // "melee:heavy_blow,deep_cut", with a ! in front for the second set.
        public void Save(SaveData data)
        {
            foreach (var pick in picks.OrderBy(p => p.Key.style, StringComparer.Ordinal).ThenBy(p => p.Key.big))
                data.specialPicks.Add($"{(pick.Key.big ? "!" : "")}{pick.Key.style}:{pick.Value[0]},{pick.Value[1]}");
        }

        public void Restore(SaveData data)
        {
            picks.Clear();
            foreach (string line in data?.specialPicks ?? new List<string>())
            {
                var parts = (line ?? "").TrimStart('!').Split(':', ',');
                if (parts.Length != 3 || SpecialAttacks.Of(parts[0]).Count == 0) continue;
                string Known(string id) => SpecialAttacks.Find(id)?.Style == parts[0] ? id : "";
                string first = Known(parts[1]), second = Known(parts[2]);
                picks[(parts[0], line[0] == '!')] = new[] { first, second == first ? "" : second };
            }
            Version++;
        }
    }

    /// <summary>
    /// The two special attacks in a running fight: how full they are, the wound on the enemy and the blows still guarded
    /// against. The normal fight and the raids (dungeons together, the tower) both use this one. Everything goes by the
    /// player's own hits, so a fight played in long steps while the game is closed is the same as one that is watched.
    /// </summary>
    public sealed class SpecialFight
    {
        private readonly SpecialLoadout loadout;
        private readonly bool big;
        private readonly Dictionary<string, double> charge = new(StringComparer.Ordinal);
        private SpecialAttack first, second;
        private string style;
        private int version = -1, level = -1;
        private double woundDamage, woundTimer, woundLeft;
        private int woundTicks;

        /// <summary>An attack went off: which, its whole damage, and the health it gave back.</summary>
        public event Action<SpecialAttack, int, int> Used;
        /// <summary>The wound took this much.</summary>
        public event Action<SpecialAttack, int> Wounded;

        public SpecialFight(SpecialLoadout loadout, bool big) { this.loadout = loadout; this.big = big; }

        /// <summary>Set while the fight is in a dungeon, when one object serves both (the normal fight).</summary>
        public Func<bool> IsBig;

        /// <summary>As full as another one, and with its guard: to try out what comes next in that fight.</summary>
        internal void ChargeLike(SpecialFight other)
        {
            charge.Clear();
            foreach (var (id, full) in other.charge) charge[id] = full;
            GuardsLeft = other.GuardsLeft;
        }

        /// <summary>The two of this style this full, from 0 to 1.</summary>
        internal void ChargeTo(string forStyle, int styleLevel, double firstFull, double secondFull)
        {
            var (a, b) = Pair(forStyle, styleLevel);
            if (a != null) charge[a.Id] = firstFull;
            if (b != null) charge[b.Id] = secondFull;
        }

        public int GuardsLeft { get; private set; }
        public SpecialAttack WoundFrom { get; private set; }

        public (SpecialAttack first, SpecialAttack second) Pair(string forStyle, int styleLevel)
        {
            bool bigNow = IsBig?.Invoke() ?? big;
            int key = loadout.Version * 2 + (bigNow ? 1 : 0);
            if (version == key && level == styleLevel && style == forStyle) return (first, second);
            (version, level, style) = (key, styleLevel, forStyle);
            (first, second) = loadout.For(forStyle, bigNow);
            return (first, second);
        }

        /// <summary>From 0 to 1.</summary>
        public double ChargeOf(SpecialAttack attack) => attack != null && charge.TryGetValue(attack.Id, out double full) ? Math.Min(1, full) : 0;

        private double Speed => first == null || second == null ? SpecialAttacks.AloneFaster : 1;

        /// <summary>How full it is between two hits, for showing it.</summary>
        public double ShownCharge(SpecialAttack attack, double secondsSinceHit) =>
            attack == null ? 0 : Math.Min(1, ChargeOf(attack) + secondsSinceHit * Speed / attack.ChargeSeconds);

        /// <summary>Another enemy: the wound was on the last one. The charge and the guard stay.</summary>
        public void NewEnemy() => woundTicks = 0;

        /// <summary>One of the attacks is ready after this many seconds more, so the next <see cref="Strike"/> needs to know how hard the player hits.</summary>
        public bool IsReadyIn(string forStyle, int styleLevel, double seconds)
        {
            var (a, b) = Pair(forStyle, styleLevel);
            return IsReady(a) || IsReady(b);

            bool IsReady(SpecialAttack attack) => attack != null && ChargeOf(attack) + seconds * Speed / attack.ChargeSeconds >= 1;
        }

        /// <summary>
        /// The player hit. Full attacks go off with it, unless the hit alone was enough. Returns their damage.
        /// </summary>
        /// <param name="seconds">The time since the last hit.</param>
        /// <param name="perSecond">The player's normal damage a second, with the luck of their gear on average.</param>
        /// <param name="enemyHealth">What the normal hit left of the enemy.</param>
        /// <param name="sinceHit">How long ago the hit was, in a long step.</param>
        public int Strike(string forStyle, int styleLevel, double seconds, double perSecond, bool boss, int enemyHealth, int maximumHealth, double sinceHit, out int healed)
        {
            var (a, b) = Pair(forStyle, styleLevel);
            healed = 0;
            int done = Strike(a, ref healed, 0);
            return done + Strike(b, ref healed, done);

            int Strike(SpecialAttack attack, ref int heal, int before)
            {
                if (attack == null) return 0;
                double full = ChargeOf(attack) + seconds * Speed / attack.ChargeSeconds;
                if (full < 1 || enemyHealth - before <= 0) { charge[attack.Id] = Math.Min(1, full); return 0; }
                charge[attack.Id] = 0;
                int damage = Math.Max(1, (int)Math.Round(attack.WorthSeconds(boss) * perSecond));
                int given = 0;
                switch (attack.Kind)
                {
                    case SpecialKind.Wound:
                        // It bites once a second from now on; a new wound takes the place of an old one.
                        WoundFrom = attack;
                        woundDamage = damage / (double)SpecialAttacks.WoundSeconds;
                        woundTicks = SpecialAttacks.WoundSeconds;
                        woundTimer = sinceHit;
                        woundLeft = 0;
                        Used?.Invoke(attack, 0, 0);
                        return 0;
                    case SpecialKind.Guard: GuardsLeft = SpecialAttacks.GuardedBlows; break;
                    case SpecialKind.Heal: heal += given = Math.Max(1, maximumHealth * SpecialAttacks.HealPercent / 100); break;
                }
                Used?.Invoke(attack, damage, given);
                return damage;
            }
        }

        /// <summary>Time for the wound.</summary>
        public void Wait(double seconds) { if (woundTicks > 0) woundTimer += seconds; }

        /// <summary>How long ago the next bite of the wound was due; below zero when it is still to come.</summary>
        public double WoundDue => woundTicks > 0 ? woundTimer - 1 : double.NegativeInfinity;

        /// <summary>The wound bites: its damage now.</summary>
        public int Bite()
        {
            woundTimer -= 1;
            woundTicks--;
            woundLeft += woundDamage;
            int damage = (int)Math.Round(woundLeft);
            woundLeft -= damage;
            if (damage > 0) Wounded?.Invoke(WoundFrom, damage);
            return damage;
        }

        /// <summary>True when a special attack keeps this blow away.</summary>
        public bool Guard()
        {
            if (GuardsLeft <= 0) return false;
            GuardsLeft--;
            return true;
        }
    }
}
