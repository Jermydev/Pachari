using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Skills;
using static Pachari.Skills.CombatDamageType;

namespace Pachari.Game
{
    /// <summary>How a boss feels in one part of a raid. The host rolls it, so it is the same luck for the whole group.</summary>
    public enum RaidTemper { Steady, Hardened, Weary, Furious }

    /// <summary>Something the camp has to give before a raid, for each player who goes.</summary>
    public readonly struct RaidSupply
    {
        public readonly string ItemId;
        public readonly int PerPlayer;
        public RaidSupply(string itemId, int perPlayer) { ItemId = itemId; PerPlayer = perPlayer; }
    }

    /// <summary>What is right and wrong in the parts of a fight with a boss: with enemies that dodge, and while they do not (<see cref="EnemiesDodge"/>).</summary>
    internal sealed class RaidParts
    {
        internal static readonly RaidParts None = new(new[] { WeakSpot.None }, new[] { WeakSpot.None });
        private readonly WeakSpot[] dodging, before;

        internal RaidParts(WeakSpot[] dodging, WeakSpot[] before) => (this.dodging, this.before) = (dodging, before);

        internal int Count => dodging.Length;
        internal WeakSpot this[int part] => (EnemiesDodge.IsOn ? dodging : before)[part];
    }

    /// <summary>One raid boss: its numbers, what it needs, and what it pays.</summary>
    public sealed partial class RaidBoss
    {
        private readonly string name, description;
        private readonly int attack, armour, ward;
        private readonly RaidParts parts;
        private readonly int health, healthWithMisses;
        private readonly Dictionary<(int level, int phase, bool dodges), CombatEnemyDefinition> foes = new();

        public string Id { get; }
        public string Name => PachariLocalization.Get($"raid.{Id}", name);
        public string Description => PachariLocalization.Get($"raid.{Id}.description", Dungeon?.Description ?? description);
        /// <summary>The level a group should have. The giant has none of its own (0): it fights each player at their level.</summary>
        public int Level { get; }
        public bool IsGiant => Level == 0;
        /// <summary>What one player has to bring down. The boss has this much for everyone in the group.</summary>
        public int HealthPerPlayer => EnemiesDodge.IsOn ? healthWithMisses : health;
        /// <summary>A raid is lost after so many minutes. Long enough that a group of knights, who are the slowest and see the weakness only in a part of the fight,
        /// wins far more often than not (RaidBalanceTests); Cinderhorn stands the longest.</summary>
        public int Minutes => Id == "cinderhorn" ? 16 : 15;
        public float AttackSeconds { get; }
        public int Gold { get; }
        /// <summary>XP for the styles used; Defence gets its part by the stance, as in any fight. It goes with what the enemies of this level pay (<see cref="FightPay.LateShare"/>),
        /// so a raid keeps its place beside them.</summary>
        public int Xp => (int)Math.Round(writtenXp * FightPay.LateShare(Level) / 100) * 100;
        private readonly int writtenXp;
        public string ShardId { get; }
        /// <summary>A melee, ranged and magic weapon, a shield or charm, and for some a second weapon of a style.</summary>
        public IReadOnlyList<string> GearIds => NewMauls.IsOn ? gear : gearNow;
        private readonly string[] gear, gearNow; // gearNow: without what waits (see NewMauls)
        /// <summary>The chance, in percent, that a win brings one of the pieces. Every piece adds its own part, so one more never makes the others rarer.</summary>
        public double GearDropPercent => RaidCatalog.PieceDropPercent * GearIds.Count;
        public IReadOnlyList<RaidSupply> Supplies { get; }
        public int Phases => IsDungeon ? waves.Length : parts.Count;
        /// <summary>Nobody below this level can go along: that of the boss, for the Duskwyrm a little less.</summary>
        public int MinimumLevel => IsGiant ? RaidCatalog.GiantMinimumLevel : openFrom > 0 ? openFrom : Level;
        private int openFrom;
        internal RaidBoss OpenFrom(int level) { openFrom = level; return this; }

        /// <param name="health">For one player, while nothing misses (<see cref="EnemiesDodge"/>).</param>
        /// <param name="healthWithMisses">The same when the boss dodges.</param>
        internal RaidBoss(string id, string name, string description, int level, int health, int healthWithMisses, int attack, int armour,
            int ward, float attackSeconds, RaidParts parts, int gold, int xp, string shardId, string[] gear, params RaidSupply[] supplies)
        {
            Id = id; this.name = name; this.description = description; Level = level; (this.health, this.healthWithMisses) = (health, healthWithMisses);
            this.attack = attack; this.armour = armour; this.ward = ward; AttackSeconds = attackSeconds;
            this.parts = parts; Gold = gold; writtenXp = xp; ShardId = shardId; Supplies = supplies;
            this.gear = gear; gearNow = gear.Where(id => !id.EndsWith("_maul", StringComparison.Ordinal)).ToArray();
        }

        /// <summary>The same boss with other numbers, to try them out (RaidSimulation).</summary>
        public RaidBoss With(int health, int newAttack) => new(Id, name, description, Level, health, health, newAttack, armour, ward,
            AttackSeconds, parts, Gold, writtenXp, ShardId, gear, Supplies.ToArray()) { openFrom = openFrom };

        /// <summary>What is right and wrong in this part of the fight, and how well the boss dodges.</summary>
        public WeakSpot SpotIn(int phase) => IsDungeon ? waves[PartOf(phase)].Enemy.Spot : parts[PartOf(phase)];
        public IReadOnlyList<CombatDamageType> WeakIn(int phase) => SpotIn(phase).Right;
        private int PartOf(int phase) => ((phase % Phases) + Phases) % Phases;

        /// <summary>The part of the fight it is in with this share of its health left (1 is full).</summary>
        public int PhaseAt(double healthShare) => IsDungeon ? WaveAt(healthShare) : Math.Clamp((int)Math.Floor((1.0 - healthShare) * Phases + 1e-9), 0, Phases - 1);

        /// <summary>The boss as the fighting rules see it. Its health is kept by the raid, not here.</summary>
        public CombatEnemyDefinition Foe(int phase, int playerLevel)
        {
            if (IsDungeon) return waves[Math.Clamp(phase, 0, waves.Length - 1)].Enemy;
            int level = IsGiant ? Math.Clamp(playerLevel, 1, XpTable.MaxLevel) : Level;
            var key = (level, PartOf(phase), EnemiesDodge.IsOn);
            if (!foes.TryGetValue(key, out var foe))
                foes[key] = foe = new CombatEnemyDefinition(Id, name, level, 1, attack, armour, ward,
                    CombatDamageType.Neutral, AttackSeconds, 0, null, null, true, parts[key.Item2]);
            return foe;
        }
    }

    /// <summary>The six raid bosses, the weekend giant and the rules they share.</summary>
    public static class RaidCatalog
    {
        public const int MinimumPlayers = 2, MaximumPlayers = 4;
        public const int GiantMinimumLevel = 15;

        /// <summary>The boss hits this much harder for every minute the fight lasts.</summary>
        public const double RagePerMinute = .03;
        /// <summary>How much a Hardened or Weary boss changes the damage it takes, and a Furious one the damage it does.</summary>
        public const double TemperStrength = .2;

        /// <summary>Fewer than two living players who hit it within this time: the boss gets its breath back.</summary>
        public const float HitMemorySeconds = 10f;
        /// <summary>Share of its full health the boss gets back each second then. Far more than one player can take off.</summary>
        public const double RecoverPerSecond = .02;

        /// <summary>Seconds without hitting while a player changes fighting style.</summary>
        public const float StyleSwitchSeconds = 4f;
        /// <summary>At the giant, a player who falls is back after this long.</summary>
        public const float GiantPauseSeconds = 60f;

        /// <summary>How many potions each player should bring for the fight itself (the camp supplies only open the raid).</summary>
        public const int PotionsLow = 30, PotionsHigh = 60;

        public const int ShardsForGear = 20;
        public const int MinimumShards = 1, MaximumShards = 3;
        /// <summary>The chance of one certain piece for a win, in percent.</summary>
        public const double PieceDropPercent = 1.25;
        /// <summary>The share of an even part a player has to do for the whole reward.</summary>
        public const double FairPart = .25;
        /// <summary>A lost raid pays this share of the gold and XP at most, by damage done: a little for the effort, far below fighting normally.</summary>
        public const double LostShare = .1;
        public const int TrophyXpPercent = 1;

        // A boss changes its element in each part, and the kind of hit that is right. What will be right in the next part is wrong in this one: the elements follow the
        // circle that way by themselves. So every kind of hit is right once, wrong once and plain once in the first three parts, and no class has a better raid than
        // another. RaidSimulation counts on it. The last list is for a boss that does not dodge: one kind of hit and two elements in each part.
        private static RaidParts Parts((CombatDamageType hit, CombatDamageType element)[] now, params CombatDamageType[][] before) => Parts(WeakSpots.Heavy, now, before);
        private static RaidParts Parts(int dodge, (CombatDamageType hit, CombatDamageType element)[] now, params CombatDamageType[][] before) =>
            new(before.Select((kinds, i) => kinds == Everything ? new WeakSpot(dodge, kinds, Array.Empty<CombatDamageType>())
                    : WeakSpot.With(now[i % now.Length].element, dodge, new[] { now[i % now.Length].hit }, new[] { now[(i + 1) % now.Length].hit })).ToArray(),
                before.Select(kinds => WeakSpots.StrongTo(kinds)).ToArray());
        private static CombatDamageType[] Part(CombatDamageType hit, CombatDamageType one, CombatDamageType two) => new[] { hit, one, two };
        // The last part of the Duskwyrm: everything is right.
        private static readonly CombatDamageType[] Everything = DamageTypes.Hits.Concat(DamageTypes.Elements).ToArray();

        // The health is reckoned for groups in which nobody changes anything after the start. Until December 26, 2026 everybody could change class in the fight, so
        // the bosses had a seventh more, the Duskwyrm a twelfth: it takes as long as it did then. The second number is for bosses that dodge, a fifth less: again
        // it takes as long.
        public static readonly IReadOnlyList<RaidBoss> Bosses = new[]
        {
            new RaidBoss("mirejaw", "Mirejaw", "It ate what the carts left behind, and then it ate the carts. Plated in mud, bone and wagon boards.", 30, 20700, 16500, 19, 8, 8, 4.5f,
                Parts(new[] { (Blunt, Earth), (Slashing, Water), (Piercing, Ice) }, Part(Blunt, Fire, Earth), Part(Slashing, Lightning, Wind), Part(Piercing, Water, Ice)), 7400, 36000, "mirejaw_shard",
                new[] { "mirejaw_cleaver", "mirejaw_bow", "mirejaw_staff", "mirejaw_shield", "mirejaw_greatsword", "mirejaw_crossbow" },
                new RaidSupply("medium_health_potion", 50), new RaidSupply("cooked_bass", 50),
                new RaidSupply("steel_bar", 40), new RaidSupply("yew_logs", 150)),
            new RaidBoss("tidemother", "The Tidemother", "The bells of the ruins once rang for her. She comes up to look for her people.", 50, 34700, 27500, 34, 9, 9, 4.5f,
                Parts(new[] { (Piercing, Water), (Blunt, Ice), (Slashing, Earth) }, Part(Piercing, Lightning, Earth), Part(Blunt, Fire, Wind), Part(Slashing, Water, Ice)), 15000, 61000, "tidemother_shard",
                new[] { "tidemother_sabre", "tidemother_bow", "tidemother_staff", "tidemother_charm", "tidemother_wand", "tidemother_shield", "tidemother_maul" },
                new RaidSupply("greater_health_potion", 47), new RaidSupply("cooked_pike", 50),
                new RaidSupply("moonweave_cloth", 65), new RaidSupply("bear_leather", 150)),
            new RaidBoss("galeshriek", "Galeshriek", "The storm bird of the sea cliffs. It collects ships, because one of them had a lamp on it.", 60, 48700, 38500, 39, 10, 10, 4.5f,
                Parts(new[] { (Blunt, Wind), (Piercing, Lightning), (Slashing, Fire) }, Part(Blunt, Ice, Earth), Part(Piercing, Water, Lightning), Part(Slashing, Fire, Wind)), 25000, 122000, "galeshriek_shard",
                new[] { "galeshriek_spear", "galeshriek_bow", "galeshriek_staff", "galeshriek_shield", "galeshriek_crossbow", "galeshriek_wand" },
                new RaidSupply("superior_health_potion", 43), new RaidSupply("moonpetal_roast", 30),
                new RaidSupply("bloodstone_bar", 65), new RaidSupply("redwood_logs", 150)),
            new RaidBoss("cinderhorn", "Cinderhorn", "A giant of black glass, with a furnace for a heart. It was Karn's porter and is still waiting for its shift to end.", 70, 60400, 47700, 44, 12, 12, 4.5f,
                Parts(new[] { (Slashing, Fire), (Blunt, Wind), (Piercing, Lightning) }, Part(Slashing, Water, Lightning), Part(Blunt, Ice, Earth), Part(Piercing, Fire, Wind)), 33000, 240000, "cinderhorn_shard",
                new[] { "cinderhorn_greatsword", "cinderhorn_bow", "cinderhorn_staff", "cinderhorn_shield", "cinderhorn_spear", "cinderhorn_crossbow" },
                new RaidSupply("grand_health_potion", 43), new RaidSupply("wayfarers_stew", 15),
                new RaidSupply("cobalt_bar", 65), new RaidSupply("cedar_arrows", 1500)),
            new RaidBoss("nightmaw", "Nightmaw", "It swallowed a lamp once. Light doesn't fill you up, so it's still hungry.", 90, 77000, 61300, 58, 15, 15, 4.5f,
                Parts(new[] { (Piercing, Ice), (Slashing, Earth), (Blunt, Water) }, Part(Piercing, Fire, Earth), Part(Slashing, Ice, Wind), Part(Blunt, Water, Lightning)), 62000, 3300000, "nightmaw_shard",
                new[] { "nightmaw_blade", "nightmaw_bow", "nightmaw_staff", "nightmaw_charm", "nightmaw_crossbow", "nightmaw_shield" },
                new RaidSupply("divine_health_potion", 36), new RaidSupply("phoenix_supper", 40),
                new RaidSupply("aetherite_bar", 65), new RaidSupply("starsilk_cloth", 45)),
            new RaidBoss("duskwyrm", "Duskwyrm", "A dragon made of night. It sleeps where the dark is deepest, and morning comes late there.", 99, 103400, 82500, 64, 14, 14, 4.5f,
                Parts(new[] { (Slashing, Lightning), (Piercing, Fire), (Blunt, Wind) }, Part(Slashing, Water, Ice), Part(Piercing, Lightning, Wind), Part(Blunt, Fire, Earth), Everything), 80000, 4000000, "duskwyrm_shard",
                new[] { "duskwyrm_greatsword", "duskwyrm_bow", "duskwyrm_staff", "duskwyrm_shield", "duskwyrm_spear", "duskwyrm_crossbow", "duskwyrm_wand" },
                new RaidSupply("divine_health_potion", 36), new RaidSupply("thunderbird_supper", 45),
                new RaidSupply("worldheart_bar", 65), new RaidSupply("worldheart_arrows", 1500))
                .OpenFrom(95), // at 99, the last level, nobody could use its combat XP
        };

        // What the late bosses asked for until 21 December 2026, for each player, and what they ask for now.
        private static readonly (string boss, string before, int perPlayer, string now)[] Replaced =
        {
            ("cinderhorn", "cooked_tuna", 50, "wayfarers_stew"), ("cinderhorn", "bloodroot", 150, "cedar_arrows"),
            ("nightmaw", "cooked_swordfish", 50, "phoenix_supper"), ("nightmaw", "elderwood_logs", 150, "starsilk_cloth"),
            ("duskwyrm", "cooked_swordfish", 75, "thunderbird_supper"), ("duskwyrm", "starwood_logs", 150, "worldheart_arrows"),
        };

        /// <summary>
        /// Supplies from a save: those a boss no longer asks for count for the same part of what it asks for now. False when they
        /// are no supply of this boss at all.
        /// </summary>
        internal static bool BringUpToDate(string bossId, ref string itemId, ref int count)
        {
            string saved = itemId;
            var boss = Find(bossId);
            if (boss == null || count <= 0) return false;
            var old = Replaced.FirstOrDefault(r => r.boss == bossId && r.before == saved);
            if (old.now != null)
            {
                count = (int)Math.Ceiling(count * (double)boss.Supplies.First(s => s.ItemId == old.now).PerPlayer / old.perPlayer);
                itemId = old.now;
                return true;
            }
            return boss.Supplies.Any(s => s.ItemId == saved);
        }

        /// <summary>The three different parts of the giant; it goes through them twice.</summary>
        internal const int GiantParts = 3;

        /// <summary>
        /// The weekend giant: it meets each player at their own level, keeps its wounds until Sunday ends, and has
        /// health for each player who joined (see <see cref="GiantPool"/>). Gold is per level of the player.
        /// </summary>
        public static readonly RaidBoss Giant = new("weekend_giant", "Old Grumblestone", "A hill that woke up. He walks the valley every weekend and only wants to sleep again.", 0,
            0, 0, 8, 9, 9, 4.5f, Parts(WeakSpots.Rooted, new[] { (Slashing, Earth), (Piercing, Water), (Blunt, Ice) }, Part(Slashing, Fire, Wind), Part(Piercing, Lightning, Earth), Part(Blunt, Water, Ice),
                Part(Slashing, Fire, Wind), Part(Piercing, Lightning, Earth), Part(Blunt, Water, Ice)), 0, 0, "", Array.Empty<string>(),
            new RaidSupply("large_health_potion", 40), new RaidSupply("cooked_salmon", 45),
            new RaidSupply("silver_bar", 60), new RaidSupply("maple_logs", 130));

        /// <summary>About this long a player fights to wear down their own part of the giant.</summary>
        public const double GiantHours = 5;
        /// <summary>The gold of the giant for a player of this level: about what those hours bring in elsewhere.</summary>
        public static long GiantGold(int level) => 95L * level * level;
        public const int GiantShards = 6;

        // Asked in every frame of a fight, so without LINQ and its garbage.
        public static RaidBoss Find(string id)
        {
            if (id == Giant.Id) return Giant;
            for (int i = 0; i < Bosses.Count; i++) if (Bosses[i].Id == id) return Bosses[i];
            return null;
        }

        public static RaidBoss ForShard(string itemId) => Bosses.FirstOrDefault(b => b.ShardId == itemId);
        public static RaidBoss ForGear(string itemId) => Bosses.FirstOrDefault(b => b.GearIds.Contains(itemId));

        /// <summary>Everything the raids can give, for the item library.</summary>
        public static IEnumerable<ItemDefinition> RewardItems(SkillDatabase database) =>
            database == null ? Array.Empty<ItemDefinition>() : Bosses.SelectMany(b => b.GearIds.Prepend(b.ShardId)).Select(database.FindItem).Where(i => i != null);

        /// <summary>Where a raid item comes from, one line each; empty for anything else.</summary>
        public static IEnumerable<string> SourcesOf(ItemDefinition item)
        {
            if (item == null) yield break;
            if (ForShard(item.Id) is { } shards)
            {
                yield return $"{shards.Name} (weekend raid, level {shards.Level}) · {MinimumShards} to {MaximumShards} for a win, if you did your part";
                yield return $"{Giant.Name} (weekend giant) · sometimes";
            }
            else if (ForGear(item.Id) is { } gear)
            {
                yield return $"{gear.Name} (weekend raid, level {gear.Level}) · {gear.GearDropPercent:0.##}% chance of one of its {gear.GearIds.Count} pieces";
                yield return $"Made from {ShardsForGear} {gear.Name} shards: click the shards in your bank";
            }
        }

        /// <summary>The giant's health for one player: what crafted gear of this level takes off it in <see cref="GiantHours"/>.</summary>
        public static double GiantPool(int level) => GiantHours * 3600 * GiantDamagePerSecond(level);

        // Measured with crafted gear (RaidSimulation): mostly one style, some potions, the pauses after falling included.
        private static double GiantDamagePerSecond(int level) => EnemiesDodge.IsOn ? 1.65 + .44 * level + .0078 * level * level : 2 + .533 * level + .00945 * level * level;

        public static string TemperText(RaidTemper temper) => temper switch
        {
            RaidTemper.Hardened => $"Hardened: your hits do {TemperStrength * 100:0}% less",
            RaidTemper.Weary => $"Weary: your hits do {TemperStrength * 100:0}% more",
            RaidTemper.Furious => $"Furious: it hits {TemperStrength * 100:0}% harder",
            _ => "Steady: nothing special"
        };

        /// <summary>How much of a player's hit gets through.</summary>
        public static double DamageTaken(RaidTemper temper) => temper switch
        {
            RaidTemper.Hardened => 1 - TemperStrength, RaidTemper.Weary => 1 + TemperStrength, _ => 1
        };

        /// <summary>How hard the boss hits now, as a multiple of the start of the fight. The giant never tires or rages.</summary>
        public static double BlowStrength(RaidBoss boss, RaidTemper temper, double elapsedSeconds, int players = 1) =>
            boss.IsDungeon ? 1 + (players > 1 ? DungeonBlowPerPlayer * players : 0) : boss.IsGiant ? 1 : (1 + RagePerMinute * Math.Max(0, elapsedSeconds) / 60) * (temper == RaidTemper.Furious ? 1 + TemperStrength : 1);

        /// <summary>
        /// When someone falls in a dungeon, the others hit as much harder as it takes to do that part too. So a group is never
        /// slower than one player, and one early fall doesn't lose the fight for everyone.
        /// </summary>
        public static double DungeonPush(int players, int standing) => (double)players / Math.Clamp(standing, 1, Math.Max(1, players));

        /// <summary>
        /// The enemies of a dungeon hit a group this much harder for each of its players. That makes up for the help above:
        /// without it four would win about three times as often as one player in the hardest dungeon.
        /// </summary>
        public const double DungeonBlowPerPlayer = .01;

    }
}
