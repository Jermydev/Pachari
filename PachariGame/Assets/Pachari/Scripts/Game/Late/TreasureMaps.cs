using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum TreasureKind { Area, Water, Skill }

    /// <summary>One place a map can lead to: a combat area, a water or the page of a skill.</summary>
    public sealed class TreasurePlace
    {
        /// <summary>Also the name of its drawing in Resources/Pachari/Maps.</summary>
        public string Id { get; }
        public TreasureKind Kind { get; }
        /// <summary>The area, the fishing spot or the skill.</summary>
        public string Target { get; }
        public string Riddle { get; }

        public TreasurePlace(string id, TreasureKind kind, string target, string riddle)
        { Id = id; Kind = kind; Target = target; Riddle = riddle; }

        public string NameIn(SkillDatabase database) => Kind switch
        {
            TreasureKind.Area => database?.CombatAreas.FirstOrDefault(a => a?.Id == Target)?.DisplayName,
            TreasureKind.Water => database?.FindAction(Target)?.WaterName,
            _ => database?.Get(Target)?.DisplayName,
        } ?? Target;
    }

    /// <summary>What came out of the ground.</summary>
    public sealed class Treasure
    {
        public TreasurePlace Place;
        public long Gold;
        /// <summary>The gold on top for the right place on the first try; 0 after a wrong one.</summary>
        public long FirstTryGold;
        public ItemDefinition Item;
        public long Count;
        /// <summary>The bank was full: the item waits for a free slot.</summary>
        public bool Waits;
        /// <summary>A secret recipe or a story page that lay in the chest too, in words; or empty.</summary>
        public string Extra = "";
    }

    public enum DigResult { NoMap, WrongPlace, Found }

    /// <summary>
    /// Treasure maps. Gathering and fighting turn up a torn piece of a map now and then, by the hours worked and never by the
    /// action, so a slow skill finds as many as a quick one. Four pieces are a map. It shows a place and a riddle; the player
    /// says where that is and digs. The right answer on the first try pays more; a wrong one costs nothing and nothing ever runs out. Pieces also come while the game
    /// is closed, and more than one map can wait.
    /// </summary>
    public sealed class TreasureMaps
    {
        public const int PiecesPerMap = 4, Choices = 6;
        /// <summary>Hours of work for one piece on average: a whole map in seven hours.</summary>
        public const double HoursPerPiece = 1.75;

        public static readonly IReadOnlyList<TreasurePlace> Places = new[]
        {
            new TreasurePlace("goblin_forest", TreasureKind.Area, "goblin_forest", "Small green hands hang lanterns in the trees. Dig where the path is bright at night."),
            new TreasurePlace("blight_acres", TreasureKind.Area, "blight_acres", "Once this was a farm. Now the birds are as big as the barn door."),
            new TreasurePlace("bandit_trail", TreasureKind.Area, "bandit_trail", "On this muddy road your purse gets lighter. Dig beside the broken wagon."),
            new TreasurePlace("misty_marsh", TreasureKind.Area, "misty_marsh", "The ground is wet and the fog never lifts. Little flames dance here, but nobody lit them."),
            new TreasurePlace("ancient_caves", TreasureKind.Area, "ancient_caves", "Here the stone stands up and walks, and your own voice answers you."),
            new TreasurePlace("ember_crater", TreasureKind.Area, "ember_crater", "Nobody needs a campfire here. The ground glows, and the smoke has wings."),
            new TreasurePlace("sunken_ruins", TreasureKind.Area, "sunken_ruins", "People prayed here once. Today the crabs ring the bells."),
            new TreasurePlace("spiritwood", TreasureKind.Area, "spiritwood", "The roots are older than any king. A stag as pale as the moon knows the spot."),
            new TreasurePlace("obsidian_citadel", TreasureKind.Area, "obsidian_citadel", "Black walls, black gates, black armor. Even the statues keep watch."),
            new TreasurePlace("voidreach", TreasureKind.Area, "voidreach", "The sky has a crack, and something looks back at you through it."),
            new TreasurePlace("starfall_summit", TreasureKind.Area, "starfall_summit", "Stand above the clouds, where the oldest dragon sleeps beside the stars."),
            new TreasurePlace("willow_creek", TreasureKind.Water, "fishing.creek", "The water is small and slow, and a tree hangs its hair in it."),
            new TreasurePlace("misty_falls", TreasureKind.Water, "fishing.falls", "The river jumps and never gets hurt. It rains here, even in the sun."),
            new TreasurePlace("glowmoss_grotto", TreasureKind.Water, "fishing.grotto", "This lake has a roof. You need no lamp, the walls shine green."),
            new TreasurePlace("starfall_lagoon", TreasureKind.Water, "fishing.lagoon", "At night there are as many stars in this water as in the sky."),
            new TreasurePlace("pine_stand", TreasureKind.Skill, "woodcutting", "Count the rings and you know how old they were. Dig between the stumps."),
            new TreasurePlace("forge", TreasureKind.Skill, "smithing", "Hard things turn soft here. Follow the sound of the hammer."),
            new TreasurePlace("kitchen", TreasureKind.Skill, "cooking", "It smells good, and something is always boiling. Dig under the big kettle."),
            new TreasurePlace("garden", TreasureKind.Skill, "farming", "A man of straw stands guard here, and nobody pays him."),
            new TreasurePlace("alchemist", TreasureKind.Skill, "alchemy", "Bubbles in glass, leaves on a string. One sip, and the wound is gone."),
        };
        public static TreasurePlace FindPlace(string id) => Places.FirstOrDefault(p => p.Id == id);

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly Action<long> awardGold;
        /// <summary>Tests can swap in seeded dice.</summary>
        public Random Dice { get; set; } = new();

        private double nextPieceIn;
        private string placeId = "";
        private readonly HashSet<string> wrong = new(StringComparer.Ordinal);

        /// <summary>All pieces held. Every four are a whole map.</summary>
        public int Pieces { get; private set; }
        public int Dug { get; private set; }
        public int WholeMaps => Pieces / PiecesPerMap;
        public bool HasMap => WholeMaps > 0;
        /// <summary>How many quarters of the map on top are there.</summary>
        public int PiecesShown => Math.Min(PiecesPerMap, Pieces);
        /// <summary>Where the map on top leads, or null without a single piece. The screen never says its name.</summary>
        public TreasurePlace Place => Pieces > 0 ? FindPlace(placeId) : null;
        public Treasure LastFound { get; private set; }
        /// <summary>No wrong place was dug up for this map yet: the right one still pays the extra gold.</summary>
        public bool IsFirstTry => wrong.Count == 0;
        public bool WasWrong(string id) => wrong.Contains(id ?? "");

        public event Action Changed;
        /// <summary>A piece turned up.</summary>
        public event Action PieceFound;
        public event Action<Treasure> Found;

        public TreasureMaps(GameSession session, SkillDatabase database, Action<long> awardGold)
        {
            this.session = session; this.database = database; this.awardGold = awardGold;
            nextPieceIn = -1;
        }

        // ---- Finding pieces ----

        /// <summary>True for work that turns up pieces: gathering and fighting. Crops grow by themselves and find none.</summary>
        public bool Counts(string skillId) =>
            RaidFighter.Styles.Contains(skillId) || skillId != "farming" && database?.Get(skillId)?.Group == SkillGroup.Gathering;

        /// <summary>The wait for the next piece lies between half and one and a half times the average, so nobody waits forever.</summary>
        private double NewWait() => HoursPerPiece * 3600 * (.5 + Dice.NextDouble());

        public void Work(string skillId, double seconds)
        {
            if (seconds <= 0 || !Counts(skillId)) return;
            if (nextPieceIn < 0) nextPieceIn = NewWait();
            nextPieceIn -= seconds;
            while (nextPieceIn <= 0)
            {
                nextPieceIn += NewWait();
                AddPiece();
            }
        }

        internal void AddPiece()
        {
            if (Pieces == 0) PickPlace();
            Pieces++;
            PieceFound?.Invoke();
            Changed?.Invoke();
        }

        // A place the player can go to, never the same twice in a row.
        private void PickPlace()
        {
            var open = Places.Where(p => p.Id != placeId && IsOpen(p)).ToList();
            placeId = open[Dice.Next(open.Count)].Id;
            wrong.Clear();
        }

        private bool IsOpen(TreasurePlace place) => place.Kind switch
        {
            TreasureKind.Area => database?.CombatAreas.FirstOrDefault(a => a?.Id == place.Target) is { } area
                && session.Combat.CanEnter(area.RequiredLevel, session.Contracts.BestStyle) && session.Combat.Gate(area.Id).Length == 0,
            TreasureKind.Water => database?.FindAction(place.Target)?.IsUnlocked(session.Skills) == true,
            _ => true,
        };

        // ---- Digging ----

        /// <summary>The places to choose from: the right one and five others. Always the same ones for the same map, so closing the window gives nothing away.</summary>
        public List<TreasurePlace> Answers()
        {
            var right = Place;
            if (right == null) return new List<TreasurePlace>();
            uint seed = 2166136261;
            foreach (char c in right.Id + Dug) seed = (seed ^ c) * 16777619;
            uint Roll(string id) { uint n = seed; foreach (char c in id) n = (n ^ c) * 16777619; n ^= n >> 15; return n * 2246822519; }
            // Places the player can go to come first: one that is still closed would be too easy to rule out.
            return Places.Where(p => p != right).OrderBy(p => IsOpen(p) ? 0 : 1).ThenBy(p => Roll(p.Id)).Take(Choices - 1).Append(right).OrderBy(p => Roll(p.Id + "?")).ToList();
        }

        public DigResult Dig(string id)
        {
            if (!HasMap || Place == null) return DigResult.NoMap;
            if (id != placeId)
            {
                wrong.Add(id ?? "");
                Changed?.Invoke();
                return DigResult.WrongPlace;
            }
            var treasure = OpenChest(Place);
            Pieces -= PiecesPerMap;
            Dug++;
            session.Stats.Add(GameStats.Treasures, 1);
            if (Pieces > 0) PickPlace();
            wrong.Clear();
            LastFound = treasure;
            Found?.Invoke(treasure);
            Changed?.Invoke();
            return DigResult.Found;
        }

        // ---- What is in the chest ----

        /// <summary>The highest level among the skills that find pieces: what the player could earn in that time.</summary>
        public int Level => database == null ? 1 : database.Skills.Where(s => s != null && Counts(s.Id)).Select(s => session.Skills.GetLevel(s.Id)).DefaultIfEmpty(1).Max();

        /// <summary>The gold in a chest: about 3% to 4% of what the seven hours for a map bring in (TreasureMapTests).</summary>
        public static long GoldAt(int level) => 14L * level * level + 220;
        /// <summary>
        /// What the first try pays on top, in percent of the chest's gold. The gold alone is then about 4.5% of the seven hours for a map
        /// instead of 3.6%, and the whole chest about 5% instead of 4.4% (TreasureMapTests): a reason to read the riddle, no loss to be cross about.
        /// </summary>
        public const int FirstTryPercent = 25;
        /// <summary>The worth of a heap of materials in a chest.</summary>
        public static long GoodsAt(int level) => 9L * level * level + 130;
        /// <summary>Half of the chests hold a piece of gear, the others a heap of materials. Never a legendary one.</summary>
        public static readonly GearOdds Gear = new(45, 5, 0);
        public const int MostGoods = 300;

        private Treasure OpenChest(TreasurePlace place)
        {
            int level = Level;
            var treasure = new Treasure { Place = place, Gold = GoldAt(level) * Dice.Next(80, 121) / 100 };
            if (IsFirstTry) treasure.FirstTryGold = treasure.Gold * FirstTryPercent / 100;
            awardGold?.Invoke(treasure.Gold + treasure.FirstTryGold);
            if (session.FindGear(Gear, GearFinds.AnyWork) is { } piece) { treasure.Item = piece; treasure.Count = 1; }
            else if (PickGoods() is { } goods)
            {
                treasure.Item = goods;
                treasure.Count = Math.Clamp(GoodsAt(level) / Math.Max(1, goods.BaseValue), 10, MostGoods);
                treasure.Waits = !session.Inventory.CanAdd(goods.Id) || !session.Inventory.Add(goods.Id, treasure.Count);
                if (treasure.Waits) session.Trade.GiveBack(goods.Id, treasure.Count);
            }
            treasure.Extra = session.TreasureExtra();
            return treasure;
        }

        /// <summary>The best material the player can gather, from a gathering skill they have really trained.</summary>
        private ItemDefinition PickGoods()
        {
            var skills = database.Skills.Where(s => s != null && s.Group == SkillGroup.Gathering && s.Id != "farming").ToList();
            int best = skills.Max(s => session.Skills.GetLevel(s.Id));
            var goods = skills.Where(s => session.Skills.GetLevel(s.Id) * 2 >= best)
                .Select(s => s.Actions.Where(a => a?.Item != null && a.IsUnlocked(session.Skills) && a.Item.BaseValue > 0 && !a.Item.IsChest)
                    .OrderByDescending(a => a.RequiredLevel).FirstOrDefault()?.Item)
                .Where(i => i != null).Distinct().ToList();
            return goods.Count == 0 ? null : goods[Dice.Next(goods.Count)];
        }

        // ---- Saving ----

        public void Save(SaveData data)
        {
            data.mapPieces = Pieces;
            data.mapPlace = placeId;
            data.mapNextPiece = nextPieceIn;
            data.mapsDug = Dug;
            data.mapWrong = wrong.ToList();
        }

        public void Restore(SaveData data)
        {
            if (data == null) return;
            Dug = Math.Max(0, data.mapsDug);
            Pieces = Math.Max(0, data.mapPieces);
            placeId = data.mapPlace ?? "";
            // 0 is what an older save has: the first wait is picked with the first work.
            nextPieceIn = data.mapNextPiece > 0 ? data.mapNextPiece : -1;
            wrong.Clear();
            // A guess that was used up stays used up: closing the game is no second first try.
            if (Pieces > 0 && data.mapWrong != null) wrong.UnionWith(data.mapWrong.Where(id => id != placeId && FindPlace(id) != null));
            if (Pieces > 0 && FindPlace(placeId) == null) PickPlace();
        }
    }
}
