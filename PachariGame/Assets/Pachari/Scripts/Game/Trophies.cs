using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Something to put up at the camp, earned once. Looks only: it changes no numbers.</summary>
    public sealed class Trophy
    {
        public string Id { get; }
        /// <summary>The boss of a dungeon has the name that the player may read now.</summary>
        public string Name => name();
        private readonly Func<string> name;
        /// <summary>How to earn it, for the list.</summary>
        public string How { get; }
        /// <summary>What there is to tell about it once it is earned; mostly empty.</summary>
        public string Told { get; }
        /// <summary>"enemy:", "trophy:", "skill:", "pet:", "journal:" or "item:" and an id.</summary>
        public string Picture { get; }
        internal readonly Func<GameSession, bool> IsEarned;

        internal Trophy(string id, string name, string how, string picture, Func<GameSession, bool> isEarned, string told = "") : this(id, () => name, how, picture, isEarned, told) { }
        internal Trophy(string id, Func<string> name, string how, string picture, Func<GameSession, bool> isEarned, string told = "")
        { Id = id; this.name = name; How = how; Picture = picture; IsEarned = isEarned; Told = told; }
    }

    /// <summary>
    /// Every trophy there is, made from what the game keeps already: beaten dungeon and raid bosses, skills at 99, finished sets
    /// and a few great deeds. Campmates only send ids, so what stands at a fire always comes from this list.
    /// </summary>
    public sealed class TrophyCatalog
    {
        // The big sets, with what stands at the camp for each. Without a picture it is the last piece of the set.
        private static readonly (string set, string name, string picture)[] SetTrophies =
        {
            ("woodcutting.main", "Every Kind of Wood", null), ("mining.ores", "Every Kind of Stone", null), ("fishing.all", "The Great Catch", null),
            ("herbalism.main", "The Herb Garland", null), ("farming.crops", "The Harvest Wreath", null), ("hunting.main", "The Hunter's Pride", null),
            ("heals", "The Healer's Shelf", null), ("armour.95", "The Finest Armor", null), ("rarity.Valuable", "The Treasure Shelf", null),
            ("monsters", "The Monster Wall", "item:ancient_dragon_scale"), ("companions", "Friends for Life", "pet:hunting"),
            ("recipes.secret", "The Secret Cookbook", "journal:secret_recipe"),
        };

        // Deeds that have a title: the trophy is earned with it.
        private static readonly (string title, string name, string picture)[] Deeds =
        {
            ("feat.act_4", "The Lamp in the Window", "item:sealkeepers_lantern"), ("tower.20", "Shard from Floor 20", null), ("tower.40", "Feather from Floor 40", null),
            ("feat.kills_10000", "Ten Thousand Battles", null), ("book.all", "The Monster Sage's Book", "journal:journal"), ("feat.total_1000", "A Life's Work", null),
            ("feat.town_all", "First Stone of the Town", "item:stone"), ("feat.gold_100m", "The Dragon's Hoard", null),
        };

        private static SkillDatabase builtFor;
        private static TrophyCatalog built;
        private readonly Dictionary<string, Trophy> byId = new(StringComparer.Ordinal);

        public IReadOnlyList<Trophy> All { get; }
        public Trophy Find(string id) => id != null && byId.TryGetValue(id, out var trophy) ? trophy : null;
        /// <summary>The trophy that comes with the reward of a set, or null.</summary>
        public Trophy ForSet(ItemSet set) => Find("set." + set?.Id);

        /// <summary>The list for this game data; made once.</summary>
        public static TrophyCatalog For(SkillDatabase database)
        {
            if (built == null || builtFor != database) { built = new TrophyCatalog(database); builtFor = database; }
            return built;
        }

        private TrophyCatalog(SkillDatabase database)
        {
            var all = new List<Trophy>();
            All = all;
            if (database == null) return;
            foreach (var dungeon in database.Dungeons.Where(d => d != null))
                if (dungeon.Waves.Select(w => w?.Enemy).LastOrDefault(e => e != null) is { } boss)
                {
                    string id = dungeon.Id;
                    all.Add(new Trophy("dungeon." + id, () => boss.DisplayName, $"Clear {ItemCatalog.DungeonInText(dungeon.DisplayName)}.", "enemy:" + boss.Id, s => s.Combat.DefeatedCount(id) > 0));
                }
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
            {
                string id = boss.Id;
                all.Add(new Trophy("raid." + id, boss.Name, boss.IsGiant ? $"Beat {boss.Name}, the weekend giant." : $"Win the weekend raid against {ItemCatalog.InText(boss.Name)}.", "trophy:" + id, s => s.Raids.HasTrophy(id)));
            }
            var titles = TitleCatalog.For(database);
            void FromTitle(string titleId, string name, string picture)
            {
                if (titles.Find(titleId) is { } title) all.Add(new Trophy(titleId, name ?? title.Name, title.How, picture ?? title.Picture, s => s.Titles.IsEarned(titleId), titleId == "tower.20" ? "It's a piece of a cup. It stood beside a bed, and the tea in it was never drunk." : ""));
            }
            foreach (var (title, name, picture) in Deeds) FromTitle(title, name, picture);

            var sets = ItemSetCatalog.Build(database);
            void FromSet(string setId, string name, string picture)
            {
                if (sets.FirstOrDefault(s => s.Id == setId) is { } set)
                    all.Add(new Trophy("set." + setId, name, $"Finish the set {set.Name} and claim it in your journal.", picture ?? "item:" + set.Pieces[^1], s => s.ItemSets.IsClaimed(setId)));
            }
            foreach (var (set, name, picture) in SetTrophies) FromSet(set, name, picture);
            foreach (var story in Stories.All) FromSet("story." + story.Id, story.Name, titles.Find("story." + story.Id)?.Picture ?? "journal:story_page");
            foreach (var skill in database.Skills.Where(s => s != null)) FromTitle("skill." + skill.Id, null, null);
            foreach (var trophy in all) byId[trophy.Id] = trophy;
        }

        // ---- What campmates send: one id for each place, "" for an empty one ----

        /// <summary>The most characters a message about trophies may have.</summary>
        public const int LongestText = 120;

        public static string Write(IReadOnlyList<Trophy> places) => places.All(t => t == null) ? "" : string.Join("|", places.Select(t => t?.Id));

        /// <summary>What stands at each place, null for nothing. Anything that is not in the list is left out.</summary>
        public Trophy[] Read(string text)
        {
            var parts = (text ?? "").Split('|');
            var places = new Trophy[Trophies.Places.Count];
            for (int i = 0; i < places.Length && i < parts.Length; i++) places[i] = Find(parts[i]);
            return places;
        }
    }

    /// <summary>
    /// The trophies a profile puts up at its camp. Nothing appears by itself: the player chooses one for each place, and can take
    /// it down again. Every trophy fits every place, but stands in one at a time.
    /// </summary>
    public sealed class Trophies
    {
        /// <summary>The places at the camp, in the order they are saved and sent.</summary>
        public static readonly IReadOnlyList<string> Places = new[] { "Banner", "Post", "Tree stump" };

        private readonly GameSession session;
        private readonly Trophy[] places = new Trophy[Places.Count];
        // Only to tell about new ones; what is earned is always worked out again.
        private readonly HashSet<string> known = new(StringComparer.Ordinal);
        private bool caughtUp;

        public TrophyCatalog Catalog { get; }
        public bool IsEarned(Trophy trophy) => trophy != null && trophy.IsEarned(session);
        public int EarnedCount => Catalog.All.Count(IsEarned);
        /// <summary>What stands at a place, or null.</summary>
        public Trophy At(int place) => places[place];
        /// <summary>The place a trophy stands at, or -1.</summary>
        public int PlaceOf(Trophy trophy) => trophy == null ? -1 : Array.IndexOf(places, trophy);
        /// <summary>What friends at this camp get to see (ids only); "" for nothing.</summary>
        public string Shown { get; private set; } = "";

        /// <summary>Trophies earned while playing.</summary>
        public event Action<IReadOnlyList<Trophy>> Earned;
        public event Action Changed;

        public Trophies(GameSession session, SkillDatabase database) { this.session = session; Catalog = TrophyCatalog.For(database); }

        /// <summary>Called about once a second. The first time is quiet.</summary>
        public void Check()
        {
            List<Trophy> fresh = null;
            for (int i = 0; i < Catalog.All.Count; i++)
                if (!known.Contains(Catalog.All[i].Id) && Catalog.All[i].IsEarned(session)) (fresh ??= new List<Trophy>()).Add(Catalog.All[i]);
            bool quiet = !caughtUp;
            caughtUp = true;
            if (fresh == null) return;
            foreach (var trophy in fresh) known.Add(trophy.Id);
            if (!quiet) Earned?.Invoke(fresh);
        }

        /// <summary>Puts an earned trophy at a place. One that stands somewhere else moves.</summary>
        public bool Put(int place, Trophy trophy)
        {
            if (place < 0 || place >= places.Length || !IsEarned(trophy) || places[place] == trophy) return false;
            if (PlaceOf(trophy) is >= 0 and var before) places[before] = null;
            places[place] = trophy;
            Refresh();
            return true;
        }

        public void TakeDown(int place)
        {
            if (places[place] == null) return;
            places[place] = null;
            Refresh();
        }

        /// <summary>Developer tool, after the titles: a trophy that is no longer earned comes down, and a new one is not announced.</summary>
        internal void FollowTheStory()
        {
            known.Clear();
            known.UnionWith(Catalog.All.Where(IsEarned).Select(t => t.Id));
            for (int i = 0; i < places.Length; i++) if (places[i] != null && !IsEarned(places[i])) places[i] = null;
            Refresh();
        }

        private void Refresh()
        {
            Shown = TrophyCatalog.Write(places);
            Changed?.Invoke();
        }

        public void Save(SaveData data) => data.campTrophies = Shown;

        public void Restore(SaveData data)
        {
            known.Clear();
            caughtUp = false;
            var saved = Catalog.Read(data?.campTrophies);
            for (int i = 0; i < places.Length; i++) places[i] = Array.IndexOf(saved, saved[i]) == i ? saved[i] : null;
            Shown = TrophyCatalog.Write(places);
        }
    }
}
