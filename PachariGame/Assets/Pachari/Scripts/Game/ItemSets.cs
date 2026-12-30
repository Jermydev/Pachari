using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What the pieces of a set are: items, companions, story pages, secret recipes or monsters.</summary>
    public enum SetKind { Items, Companions, Pages, Recipes, Monsters }

    /// <summary>A theme of things to find (all logs, a tier of armour, the pages of a story). Finishing it gives a reward to claim once.</summary>
    public sealed class ItemSet
    {
        /// <summary>Item sets of at least this many pieces also give a small title.</summary>
        public const int TitleSize = 10;

        public string Id { get; }
        public string Name { get; }
        public SetKind Kind { get; }
        /// <summary>The button it is under in the journal (see ItemSetCatalog.Groups).</summary>
        public string Group { get; }
        public int Level { get; }
        /// <summary>The ids of what belongs to it.</summary>
        public IReadOnlyList<string> Pieces { get; }
        public long GoldReward => Pieces.Count * GoldEach(Level);
        public string Title => Kind == SetKind.Items && Pieces.Count >= TitleSize ? Name + " collector" : null;

        /// <summary>
        /// The gold for one piece. A set of twelve pays about what ten to fifteen minutes of fighting bring in at its level,
        /// from level 30 to 95 (ItemSetTests); all sets together about eleven hours of it at level 95.
        /// </summary>
        public static long GoldEach(int level) => EarlierGoldEach(level) + 6L * level * level / 10;
        /// <summary>What a piece paid when finished sets still paid by themselves.</summary>
        internal static long EarlierGoldEach(int level) => 25 + 10L * level;

        public ItemSet(string id, string name, string group, int level, IEnumerable<string> pieces, SetKind kind = SetKind.Items)
        { Id = id; Name = name; Group = group; Level = Math.Max(1, level); Pieces = pieces.Distinct().ToList(); Kind = kind; }
    }

    /// <summary>
    /// Makes the sets from the game data, so a new log, ore or armour piece joins its set without a list to
    /// keep. Everything a set holds is something a player can get: the tests check each one against the item library.
    /// </summary>
    public static class ItemSetCatalog
    {
        public const string Gathering = "Gathering", Crafting = "Crafting", Gear = "Gear", Fights = "Fights", Adventure = "Adventure";
        public static readonly string[] Groups = { Gathering, Crafting, Gear, Fights, Adventure };

        /// <summary>The staffs and wands moved from Woodworking to Runecarving, and their two sets with them. An older save names them as before.</summary>
        internal static string IdNow(string id) => id switch { "woodworking.Staves" => "runecarving.Staves", "woodworking.Wands" => "runecarving.Wands", _ => id };

        // The sets hang on the game data only, so all profiles share them. The list of all items is another object as soon as the data is read anew.
        private static (object items, IReadOnlyList<ItemSet> sets) last;

        public static IReadOnlyList<ItemSet> Build(SkillDatabase database)
        {
            if (database == null) return Array.Empty<ItemSet>();
            object items = database.AllItems;
            if (last.items != items) last = (items, Make(database));
            return last.sets;
        }

        private static List<ItemSet> Make(SkillDatabase database)
        {
            var sets = new List<ItemSet>();
            var levels = SourceLevels(database);
            void Add(string group, string id, string name, IEnumerable<ItemDefinition> items, int level = 0)
            {
                var ids = items.Where(i => i != null).Select(i => i.Id).Distinct().ToList();
                if (ids.Count < 2) return;
                // A set that only repeats a bigger one adds nothing.
                if (sets.Any(s => ids.All(s.Pieces.Contains) && s.Pieces.Count >= ids.Count)) return;
                if (level <= 0) level = ids.Max(i => levels.TryGetValue(i, out int l) ? l : 1);
                sets.Add(new ItemSet(id, name, group, level, ids));
            }

            foreach (var skill in database.Skills.Where(s => s != null))
            {
                if (skill.Group == SkillGroup.Combat) continue;
                var actions = skill.Actions.Where(a => a != null).ToList();
                if (skill.Group == SkillGroup.Gathering) AddGathering(skill, actions, (id, name, items, level) => Add(Gathering, id, name, items, level));
                else
                    foreach (var group in actions.Where(a => !a.CatchesFromTool && a.Item != null && a.Category != "Armor" && !a.MakesSpecialGear).GroupBy(a => a.Category))
                        Add(Crafting, $"{skill.Id}.{group.Key}", string.IsNullOrEmpty(group.Key) ? skill.DisplayName : $"{skill.DisplayName}: {group.Key}", group.Select(a => a.Item));
            }

            // A tier of armour: every body slot the defence skill wears, at one level (metal, leather and cloth together).
            var worn = new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
            foreach (var tier in database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == "defence" && worn.Contains(i.EquipmentSlot))
                         .GroupBy(i => i.GearLevel).OrderBy(g => g.Key))
                Add(Gear, $"armour.{tier.Key}", $"Level {tier.Key} armor", tier.OrderBy(i => i.Id), tier.Key);

            foreach (var area in database.CombatAreas.Where(a => a != null))
                Add(Fights, $"drops.{area.Id}", $"Drops of {area.DisplayName}", area.Enemies.Where(e => e != null).SelectMany(e => e.Drops).Select(d => d?.Item), area.RequiredLevel);
            foreach (var dungeon in database.Dungeons.Where(d => d != null))
                Add(Fights, $"dungeon.{dungeon.Id}", $"Treasure of {ItemCatalog.DungeonInText(dungeon.DisplayName)}",
                    dungeon.ChestDrops.Select(d => d?.Item).Prepend(dungeon.Chest).Concat(dungeon.Waves.Where(w => w?.Enemy != null).SelectMany(w => w.Enemy.Drops).Select(d => d?.Item)),
                    dungeon.RecommendedLevel);
            foreach (var boss in RaidCatalog.Bosses)
                Add(Fights, $"raid.{boss.Id}", $"Raid gear of {ItemCatalog.InText(boss.Name)}", boss.GearIds.Prepend(boss.ShardId).Select(database.FindItem), boss.Level);
            foreach (var set in SkillSets.All.Where(s => !s.IsLegendary))
                Add(Gear, $"gear.{set.Id}", $"{set.Name} gear", database.AllItems.Where(i => i.GearSetId == set.Id).OrderBy(i => i.Id));
            foreach (string rarity in new[] { "Valuable", "Rare", "Trophy" })
                Add(Adventure, $"rarity.{rarity}", rarity switch { "Valuable" => "Valuables", "Rare" => "Rare finds", _ => "Trophies" },
                    database.AllItems.Where(i => i.Rarity == rarity && i.GearRarity == GearRarity.None).OrderBy(i => i.Id));
            Add(Crafting, "heals", "Everything that heals", database.HealingItems.OrderBy(i => i.HealingAmount));
            AddOthers(database, sets);
            return InOrder(sets);
        }

        /// <summary>
        /// The order of the journal: the groups one after the other, and in each what belongs together. Work comes in the order of the
        /// skill menu, armor by level and then the work gear of each skill, and fights in the order the places open: the sets are made
        /// that way above, except for fights, whose areas, dungeons and raids are mixed by level.
        /// </summary>
        private static List<ItemSet> InOrder(List<ItemSet> sets) =>
            sets.OrderBy(s => Array.IndexOf(Groups, s.Group)).ThenBy(s => s.Group != Fights ? 0 : s.Kind == SetKind.Items ? s.Level : int.MaxValue).ToList();

        // The collections that are no items. Their levels only set the reward: about where most players finish them.
        private static void AddOthers(SkillDatabase database, List<ItemSet> sets)
        {
            foreach (var story in Stories.All)
                sets.Add(new ItemSet("story." + story.Id, "Story: " + story.Name, Adventure, 60, story.Pages.Select(p => p.Id), SetKind.Pages));
            sets.Add(new ItemSet("recipes.secret", "Every secret recipe", Adventure, 75, SecretRecipes.All.Where(r => database.FindAction(r.Id)?.Item != null).Select(r => r.Id), SetKind.Recipes));
            sets.Add(new ItemSet("companions", "Every companion", Adventure, 99, CompanionCatalog.All.Select(c => c.Id), SetKind.Companions));
            var enemies = new MonsterBook(database, null).Places.SelectMany(p => p.Enemies).GroupBy(e => CombatManager.CountsAs(e.Id)).Select(g => g.First()).OrderBy(e => e.Level).ToList();
            if (enemies.Count > 0) sets.Add(new ItemSet("monsters", "Every monster beaten", Fights, (int)enemies.Average(e => e.Level), enemies.Select(e => e.Id), SetKind.Monsters));
        }

        private static void AddGathering(SkillDefinition skill, List<SkillAction> actions, Action<string, string, IEnumerable<ItemDefinition>, int> add)
        {
            string name = skill.DisplayName;
            if (skill.Id == "fishing")
            {
                // Every water has its own catch (shallow and deep spots together). Junk is its own small set.
                foreach (var water in actions.Where(a => a.CatchesFromTool).GroupBy(a => a.Id.Replace(".deep", "")).OrderBy(g => g.Min(a => a.RequiredLevel)))
                    add("fishing." + water.Key, "Fish of " + water.First(a => !a.IsDeepSpot).WaterName,
                        water.SelectMany(a => a.RodTables).SelectMany(t => t.catches).Where(c => !c.junk).Select(c => c.item), water.Min(a => a.RequiredLevel));
                var catches = actions.SelectMany(a => a.RodTables).SelectMany(t => t.catches).ToList();
                add("fishing.all", "Every fish", catches.Where(c => !c.junk).Select(c => c.item), 0);
                add("fishing.junk", "Fishing junk", catches.Where(c => c.junk).Select(c => c.item), 0);
                return;
            }
            var main = actions.Where(a => a.Item != null).Select(a => a.Item).ToList();
            if (skill.Id == "mining")
            {
                add("mining.ores", "Ores and stone", main.Where(i => !i.Id.StartsWith("uncut_", StringComparison.Ordinal)), 0);
                add("mining.gems", "Uncut gems", main.Where(i => i.Id.StartsWith("uncut_", StringComparison.Ordinal)), 0);
            }
            else add(skill.Id + ".main", skill.Id == "woodcutting" ? "Logs" : skill.Id == "hunting" ? NewAnimals.IsOn ? "Leathers and other goods" : "Leathers" : name + " finds", main, 0);
            add(skill.Id + ".bonus", skill.Id == "hunting" ? "Raw meat and feathers" : name + ": bonus finds",
                actions.SelectMany(a => a.ChanceDrops.Select(d => d.item).Concat(a.Byproducts.Select(b => b.item))), 0);
            if (skill.Crops.Count > 0)
            {
                add("farming.crops", "Crops", skill.Crops.Where(c => c != null).Select(c => c.ProduceItem), 0);
                add("farming.seeds", "Seeds", skill.Crops.Where(c => c != null).Select(c => c.SeedItem), 0);
            }
        }

        /// <summary>The lowest level at which each item can be got: from a gather or craft, or the level to wear it.</summary>
        private static Dictionary<string, int> SourceLevels(SkillDatabase database)
        {
            var levels = new Dictionary<string, int>();
            void Note(ItemDefinition item, int level)
            {
                if (item == null) return;
                levels[item.Id] = levels.TryGetValue(item.Id, out int known) ? Math.Min(known, level) : level;
            }
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    Note(action.Item, action.RequiredLevel);
                    foreach (var b in action.Byproducts) Note(b.item, action.RequiredLevel);
                    foreach (var d in action.ChanceDrops) Note(d.item, action.RequiredLevel);
                    foreach (var t in action.RodTables) foreach (var c in t.catches) Note(c.item, action.RequiredLevel);
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) { Note(crop.ProduceItem, crop.RequiredLevel); Note(crop.SeedItem, crop.RequiredLevel); }
            }
            foreach (var item in database.AllItems.Where(i => i.IsEquipment && !levels.ContainsKey(i.Id))) levels[item.Id] = item.GearLevel;
            return levels;
        }
    }

    /// <summary>
    /// A profile's sets. Checked about once a second; a finished one waits in the journal until its reward is claimed. The
    /// first check after a profile opens is quiet: whatever is finished by then is told in one line.
    /// </summary>
    public sealed class ItemSets
    {
        private readonly GameSession session;
        private readonly Action<long> awardGold;
        // What is claimed is saved; what is finished is seen again from what the player has found.
        private readonly HashSet<string> finished = new(StringComparer.Ordinal), claimed = new(StringComparer.Ordinal);
        private bool caughtUp;
        // Rewards that were taken for sets this game does not know. They stay noted, or a later game would pay them once more.
        private readonly HashSet<string> claimedLater = new(StringComparer.Ordinal);
        // Finished in the save, with the reward still waiting: that stays so when a set grows later.
        private readonly HashSet<string> ready = new(StringComparer.Ordinal);
        // The save is from before finished sets were named in it: its first check asks for the treasure of that time only.
        private bool onlyFirstTreasure;
        private readonly SkillDatabase database;

        public IReadOnlyList<ItemSet> All { get; }
        public int FinishedCount => finished.Count;
        /// <summary>Finished sets whose reward is still waiting.</summary>
        public int ReadyCount => finished.Count - claimed.Count;
        public bool IsFinished(string id) => finished.Contains(id ?? "");
        public bool IsClaimed(string id) => claimed.Contains(id ?? "");
        public bool CanClaim(string id) => IsFinished(id) && !IsClaimed(id);

        /// <summary>Sets finished by one check while playing.</summary>
        public event Action<IReadOnlyList<ItemSet>> Finished;
        /// <summary>How many rewards were waiting when the profile opened; not raised for none.</summary>
        public event Action<int> Waiting;
        public event Action Changed;

        public ItemSets(GameSession session, SkillDatabase database, Action<long> awardGold)
        { this.session = session; this.database = database; this.awardGold = awardGold; All = ItemSetCatalog.Build(database); }

        public ItemSet Find(string id) => All.FirstOrDefault(s => s.Id == id);

        /// <summary>True for an item found at any time, or held or worn now (an old profile may not have it noted).</summary>
        public bool HasItem(string itemId) =>
            session.Statistics.HasFound(itemId) || session.Inventory.Count(itemId) > 0 || session.Equipment.Wears(itemId);

        public bool Has(ItemSet set, string piece) => set.Kind switch
        {
            SetKind.Companions => session.Companions.Has(piece),
            SetKind.Pages => session.Stories.Has(Stories.FindPage(piece)),
            SetKind.Recipes => session.Secrets.Knows(piece),
            SetKind.Monsters => session.Book.Kills(piece) > 0,
            _ => HasItem(piece),
        };

        // Asked every second for every unfinished set, so plain loops: nothing here may make garbage.
        private bool IsComplete(ItemSet set)
        {
            if (ready.Contains(set.Id)) return true;
            bool hasOne = false;
            for (int i = 0; i < set.Pieces.Count; i++)
            {
                if (Has(set, set.Pieces[i])) hasOne = true;
                else if (!onlyFirstTreasure || !IsLaterTreasure(set, set.Pieces[i]) && !IsLaterGood(set.Pieces[i])) return false;
            }
            return hasOne;
        }

        // What came with version 33 (NewTrees, NewJewelry, NewMaces) and what only the new animals bring (NewAnimals): the goods and what is made of them.
        // An older recipe that takes one of them now is not new. A save from before version 33 does not say which of its sets were finished, so every list of
        // goods that came after it belongs here, a later one as well.
        private HashSet<string> laterGoods;
        private bool IsLaterGood(string piece)
        {
            if (laterGoods == null)
            {
                var skills = database?.Skills.Where(s => s != null).ToList() ?? new List<SkillDefinition>();
                static IEnumerable<string> From(IEnumerable<SkillAction> actions) => actions.Where(a => a != null)
                    .SelectMany(a => a.Byproducts.Select(b => b.item).Concat(a.ChanceDrops.Select(d => d.item)).Append(a.Item)).Where(i => i != null).Select(i => i.Id);
                var later = skills.SelectMany(s => s.LaterActions.Concat(s.LaterJewelry).Concat(s.LaterMaces).Concat(s.LaterAnimals)).ToHashSet();
                laterGoods = From(later).ToHashSet();
                laterGoods.ExceptWith(From(skills.SelectMany(s => s.Actions).Where(a => !later.Contains(a))));
            }
            return laterGoods.Contains(piece);
        }

        private bool IsLaterTreasure(ItemSet set, string piece) =>
            (set.Id.StartsWith("dungeon.", StringComparison.Ordinal) || set.Id.StartsWith("raid.", StringComparison.Ordinal))
            && !FirstTreasure.Contains(piece) && database?.FindItem(piece)?.IsEquipment == true;

        public int FoundIn(ItemSet set) => set.Pieces.Count(p => Has(set, p));

        public void Check()
        {
            List<ItemSet> fresh = null;
            for (int i = 0; i < All.Count; i++)
                if (!finished.Contains(All[i].Id) && IsComplete(All[i])) (fresh ??= new List<ItemSet>()).Add(All[i]);
            onlyFirstTreasure = false;
            bool quiet = !caughtUp;
            caughtUp = true;
            if (fresh == null) return;
            foreach (var set in fresh)
            {
                finished.Add(set.Id);
                // Noted for good, so selling a piece does not take the finished set away again.
                if (set.Kind == SetKind.Items) foreach (string piece in set.Pieces) if (HasItem(piece)) session.Statistics.RecordFound(piece);
            }
            if (quiet) Waiting?.Invoke(ReadyCount);
            else Finished?.Invoke(fresh);
            Changed?.Invoke();
        }

        /// <summary>Takes the reward of a finished set, once. Returns the gold, 0 if there was nothing to take.</summary>
        public long Claim(string id)
        {
            if (!CanClaim(id)) return 0;
            claimed.Add(id);
            long gold = Find(id).GoldReward;
            awardGold?.Invoke(gold);
            Changed?.Invoke();
            return gold;
        }

        public void Save(SaveData data)
        {
            data.itemSetsDone = claimed.Concat(claimedLater).ToList();
            data.setRewardsRaised = true;
            data.itemSetsReady = finished.Union(ready).Where(id => !claimed.Contains(id)).ToList();
            data.setsKnowSecondWeapons = !onlyFirstTreasure;
        }

        public void Restore(SaveData data)
        {
            finished.Clear();
            claimed.Clear();
            claimedLater.Clear();
            ready.Clear();
            caughtUp = false;
            onlyFirstTreasure = data is { setsKnowSecondWeapons: false };
            if (data?.itemSetsDone == null) return;
            foreach (string id in data.itemSetsDone.Select(ItemSetCatalog.IdNow)) if (!string.IsNullOrEmpty(id)) (Find(id) != null ? claimed : claimedLater).Add(id);
            finished.UnionWith(claimed);
            if (data.itemSetsReady != null) ready.UnionWith(data.itemSetsReady.Select(ItemSetCatalog.IdNow));
            if (Find(RetiredItems.BookSet) == null && ready.Remove(RetiredItems.BookSet) && claimedLater.Add(RetiredItems.BookSet)) session.PayForTheBookSet();
            if (!data.setRewardsRaised) PayTheDifference();
        }

        // Finished sets used to pay by themselves, and less. Who had some then gets the rest now.
        private void PayTheDifference()
        {
            long more = claimed.Select(Find).Sum(s => s.GoldReward - s.Pieces.Count * ItemSet.EarlierGoldEach(s.Level));
            if (more <= 0) return;
            awardGold?.Invoke(more);
            session.LoadNotes.Add($"Finished sets pay more now, so you got {more:N0} gold for the ones you had. You claim new ones in your Journal.");
        }
    }
}
