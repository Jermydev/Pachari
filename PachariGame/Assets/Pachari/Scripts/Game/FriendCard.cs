using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What a friend may see of a player: name, title, class, skill levels, worn gear, companions, achievements and what they
    /// do now. Only facts of the game. It travels as one line of text, and nothing in it is believed that is not in this
    /// game's own lists. There is no account, no Steam number and nothing about the computer in it.
    /// </summary>
    public sealed class FriendCard
    {
        public const int LongestText = 12_000;
        private const string Edition = "1";

        public string Profile = "", Name = "", Title = "", Style = "melee", Look = "";
        public readonly Dictionary<string, int> Levels = new();
        /// <summary>Worn while fighting, and for the skill they work on now (<see cref="WorkSkill"/>). Only for games from before <see cref="ShownSkill"/>.</summary>
        public readonly List<ItemDefinition> FightGear = new(), WorkGear = new();
        public string WorkSkill = "";
        /// <summary>The one skill they show, and what they wear for it by its place: the name of the slot, or <see cref="ShieldPlace"/>.</summary>
        public string ShownSkill = "";
        public readonly Dictionary<string, ItemDefinition> ShownGear = new();
        /// <summary>A shield is worn as the "tool" of Defence, but has its own place beside the weapon.</summary>
        public const string ShieldPlace = "Shield";
        public readonly List<string> Pets = new(), Achievements = new();
        /// <summary>The pet of the skill they work on now, or empty.</summary>
        public string ActivePet = "";
        /// <summary>How far the companions have grown; a small one is not in it.</summary>
        public readonly Dictionary<string, int> PetStages = new();
        public int StageOf(string petId) => PetStages.TryGetValue(petId ?? "", out int stage) ? stage : CompanionGrowth.Small;
        /// <summary>What they do now: a kind and an id, see <see cref="DoingText"/>.</summary>
        public string Doing = "", DoingId = "";

        public int StyleLevel => Levels.TryGetValue(Style, out int level) ? level : XpTable.MinLevel;
        public int TotalLevel => Levels.Values.Sum();

        /// <summary>The card of an open profile.</summary>
        public static FriendCard Of(GameSession session, SkillDatabase database)
        {
            var card = new FriendCard { Profile = session.ProfileId ?? "", Name = Clean(session.ProfileName), Title = session.Titles.Shown ?? "", Style = session.CampStyle, Look = session.Wardrobe.Look ?? "" };
            if (card.Name.Length == 0) card.Name = "Player";
            foreach (var skill in database.Skills) if (skill != null) card.Levels[skill.Id] = session.Skills.GetLevel(skill.Id);
            Gear(card.Style, card.FightGear);
            string work = session.ActiveSkillId;
            if (!string.IsNullOrEmpty(work) && !IsFighting(work)) Gear(card.WorkSkill = work, card.WorkGear);
            ShowGear(card, session, database);
            card.Pets.AddRange(session.Companions.FoundIds);
            foreach (string id in card.Pets) if (session.Companions.StageOf(id) is > CompanionGrowth.Small and var stage) card.PetStages[id] = stage;
            card.ActivePet = session.Companions.HelperIn(session.ActiveSkillId)?.Id ?? "";
            card.Achievements.AddRange(session.Achievements.Earned);
            (card.Doing, card.DoingId) = DoingOf(session, database);
            return card;

            void Gear(string skillId, List<ItemDefinition> list)
            {
                foreach (var slot in EquipmentLoadout.AllSlots)
                    if (database.FindItem(session.Equipment.GetItemId(skillId, slot)) is { } item) list.Add(item);
            }
        }

        /// <summary>What the player chose to show; before that their highest skill, which does not change from minute to minute.</summary>
        private static void ShowGear(FriendCard card, GameSession session, SkillDatabase database)
        {
            card.ShownSkill = database.Get(session.CardSkill)?.Id
                ?? database.Skills.Where(s => s != null).OrderByDescending(s => session.Skills.GetXp(s.Id)).FirstOrDefault()?.Id ?? "";
            foreach (var slot in EquipmentLoadout.AllSlots)
                if (OwnerOf(card.ShownSkill, slot.ToString()) is { } owner && database.FindItem(session.Equipment.GetItemId(owner, slot)) is { } item) card.ShownGear[slot.ToString()] = item;
            if (OwnerOf(card.ShownSkill, ShieldPlace) is { } knight && database.FindItem(session.Equipment.GetItemId(knight, EquipmentSlot.Tool)) is { } shield) card.ShownGear[ShieldPlace] = shield;
        }

        /// <summary>Whose gear is worn at a place while doing this skill; null when the skill has no such place. Defence is shown as the knight who holds the shield.</summary>
        private static string OwnerOf(string skillId, string place)
        {
            string style = skillId == "defence" ? "melee" : skillId;
            if (place == ShieldPlace) return style == "melee" ? "defence" : null;
            if (!Enum.TryParse(place, out EquipmentSlot slot) || !Enum.IsDefined(typeof(EquipmentSlot), slot)) return null;
            if (!IsFighting(style)) return skillId;
            return slot == EquipmentSlot.Ammo && style != "ranged" ? null : CombatManager.EquipmentOwner(slot, style);
        }

        private static bool FitsAt(string skillId, string place, ItemDefinition item) =>
            item != null && OwnerOf(skillId, place) is { } owner
            && (place == ShieldPlace ? item.Fits(owner, EquipmentSlot.Tool) : Enum.Parse<EquipmentSlot>(place) is var slot && (slot == EquipmentSlot.Potion ? item.HealingAmount > 0 : item.Fits(owner, slot)));

        /// <summary>The skill on show and its gear by place. The card of an older game has none: then what it said they work on, or their fighting gear.</summary>
        public (string skill, IReadOnlyDictionary<string, ItemDefinition> gear) OnShow()
        {
            if (ShownSkill.Length > 0) return (ShownSkill, ShownGear);
            var gear = new Dictionary<string, ItemDefinition>();
            foreach (var item in WorkSkill.Length > 0 ? WorkGear : FightGear)
                gear.TryAdd(item.EquipmentSlot == EquipmentSlot.Ring1 && gear.ContainsKey(nameof(EquipmentSlot.Ring1)) ? nameof(EquipmentSlot.Ring2) : item.EquipmentSlot.ToString(), item);
            return (WorkSkill.Length > 0 ? WorkSkill : Style, gear);
        }

        private static bool IsFighting(string skillId) => skillId is "melee" or "ranged" or "magic" or "defence";

        private static (string, string) DoingOf(GameSession session, SkillDatabase database)
        {
            if (session.Raids.Fighter is { } raid) return ("raid", raid.Boss.Id);
            if (session.Tower.IsRunning) return ("tower", Math.Max(1, session.Tower.Floor?.Number ?? 1).ToString());
            if (session.Combat.IsActive)
            {
                if (session.Combat.DungeonWaveCount > 0 && database.Dungeons.FirstOrDefault(d => d != null && d.DisplayName == session.Combat.ActiveLocationName) is { } dungeon) return ("dungeon", dungeon.Id);
                return session.Combat.CurrentEnemy != null ? ("fight", session.Combat.CurrentEnemy.Id) : ("", "");
            }
            if (session.Runner.Current is { } action) return ("work", action.Id);
            return session.ActiveSkillId is { Length: > 0 } skill ? ("skill", skill) : ("", "");
        }

        /// <summary>"Now: Mine Iron Ore" in plain words; an id this game does not know says nothing.</summary>
        public string DoingText(SkillDatabase database, Func<string, string> bossName)
        {
            switch (Doing)
            {
                case "raid": return bossName?.Invoke(DoingId) is { } boss ? $"Fighting with friends: {boss}" : "Fighting with friends";
                case "tower": return $"On floor {DoingId} of the Endless Tower";
                case "dungeon": return $"In a dungeon: {database.Dungeons.FirstOrDefault(d => d != null && d.Id == DoingId)?.DisplayName}";
                case "fight": return $"Fighting: {EnemyOf(database, DoingId)?.DisplayName}";
                case "work": return ActionOf(database, DoingId) is { } action ? action.Ingredients.Count > 0 ? $"{action.Skill.DisplayName}: {action.DisplayName}" : action.DisplayName : "";
                case "skill": return database.Get(DoingId)?.DisplayName ?? "";
                default: return "Resting by the fire";
            }
        }

        private static CombatEnemyDefinition EnemyOf(SkillDatabase database, string id) =>
            database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy)).FirstOrDefault(e => e != null && e.Id == id);

        private static SkillAction ActionOf(SkillDatabase database, string id) =>
            database.Skills.Where(s => s != null).SelectMany(s => s.Actions).FirstOrDefault(a => a?.Skill != null && a.Id == id);

        // ---- As text: fields with "|" between them, lists with commas ----
        // An older game only reads a card with exactly these fields, but leaves out of a list what it does not know. So what is
        // newer goes into the list of achievements: "show:mining" and "wear:Tool:iron_pickaxe".

        private const string ShowMark = "show:", WearMark = "wear:";

        public string Write() => string.Join("|", Edition, Profile, Name, Title.Replace("|", ""), Style, Look.Replace("|", ""),
            string.Join(",", Levels.Select(l => l.Key + ":" + l.Value)), Ids(FightGear), WorkSkill, Ids(WorkGear),
            string.Join(",", Pets.Select(p => PetStages.TryGetValue(p, out int stage) ? p + ":" + stage : p)), ActivePet,
            string.Join(",", Achievements.Concat(ShownSkill.Length > 0 ? ShownGear.Select(g => WearMark + g.Key + ":" + g.Value.Id).Prepend(ShowMark + ShownSkill) : Enumerable.Empty<string>())), Doing, DoingId);

        private static string Ids(List<ItemDefinition> items) => string.Join(",", items.Select(i => i.Id));

        /// <summary>Reads a card from another player. Null for nonsense and for another edition; unknown things in it are left out.</summary>
        public static FriendCard Read(string text, SkillDatabase database)
        {
            if (text == null || text.Length > LongestText || database == null) return null;
            var f = text.Split('|');
            if (f.Length != 15 || f[0] != Edition || f[1].Length is 0 or > 40 || !f[1].All(char.IsLetterOrDigit)) return null;
            var card = new FriendCard { Profile = f[1], Name = Clean(f[2]), Title = f[3].Length <= TitleCatalog.LongestText ? f[3] : "", Style = f[4] is "ranged" or "magic" ? f[4] : "melee", Look = f[5].Length <= 200 ? f[5] : "" };
            if (card.Name.Length == 0) return null;
            foreach (string part in f[6].Split(','))
            {
                int at = part.IndexOf(':');
                if (at > 0 && database.Get(part.Substring(0, at)) is { } skill && int.TryParse(part.Substring(at + 1), out int level)) card.Levels[skill.Id] = Math.Clamp(level, XpTable.MinLevel, XpTable.MaxLevel);
            }
            Gear(f[7], card.FightGear);
            if (database.Get(f[8]) != null) { card.WorkSkill = f[8]; Gear(f[9], card.WorkGear); }
            foreach (string part in f[10].Split(','))
            {
                var pet = part.Split(':');
                if (CompanionCatalog.Find(pet[0]) == null || card.Pets.Contains(pet[0])) continue;
                card.Pets.Add(pet[0]);
                if (pet.Length == 2 && int.TryParse(pet[1], out int stage) && stage is CompanionGrowth.Young or CompanionGrowth.Grown) card.PetStages[pet[0]] = stage;
            }
            if (card.Pets.Contains(f[11])) card.ActivePet = f[11];
            card.Achievements.AddRange(f[12].Split(',').Distinct().Where(id => AchievementCatalog.Find(id) != null));
            foreach (string part in f[12].Split(','))
                if (part.StartsWith(ShowMark, StringComparison.Ordinal)) card.ShownSkill = database.Get(part.Substring(ShowMark.Length))?.Id ?? "";
                else if (card.ShownSkill.Length > 0 && part.StartsWith(WearMark, StringComparison.Ordinal) && part.Split(':') is { Length: 3 } worn
                    && database.FindItem(worn[2]) is { } item && FitsAt(card.ShownSkill, worn[1], item)) card.ShownGear[worn[1]] = item;
            bool known = f[13] switch
            {
                "raid" => f[14].Length <= 60,
                "tower" => int.TryParse(f[14], out int floor) && floor is > 0 and < 100_000,
                "dungeon" => database.Dungeons.Any(d => d != null && d.Id == f[14]),
                "fight" => EnemyOf(database, f[14]) != null,
                "work" => ActionOf(database, f[14]) != null,
                "skill" => database.Get(f[14]) != null,
                _ => false,
            };
            if (known) (card.Doing, card.DoingId) = (f[13], f[14]);
            return card;

            void Gear(string ids, List<ItemDefinition> list)
            {
                foreach (string id in ids.Split(','))
                    if (list.Count < EquipmentLoadout.AllSlots.Count && database.FindItem(id) is { } item && item.IsEquipment) list.Add(item);
            }
        }

        private static string Clean(string name)
        {
            name = new string((name ?? "").Where(c => !char.IsControl(c) && c is not ('|' or '<' or '>')).ToArray()).Trim();
            return name.Length > 24 ? name.Substring(0, 24) : name;
        }
    }

    /// <summary>A friend as they were when last seen, kept in the profile.</summary>
    [Serializable]
    public sealed class FriendCardEntry
    {
        public string card;
        public long seenUtcTicks;
    }

    /// <summary>The friends this profile sat at a fire with, as they were last seen. The newest few are kept.</summary>
    public sealed class FriendBook
    {
        public const int Most = 8;

        private readonly SkillDatabase database;
        private readonly List<(FriendCard card, DateTime seen)> cards = new();

        public FriendBook(SkillDatabase database) => this.database = database;

        /// <summary>The last seen first.</summary>
        public IReadOnlyList<(FriendCard card, DateTime seen)> Cards => cards;

        public void Remember(FriendCard card, DateTime nowUtc)
        {
            if (card == null) return;
            cards.RemoveAll(c => c.card.Profile == card.Profile);
            cards.Insert(0, (card, nowUtc));
            if (cards.Count > Most) cards.RemoveRange(Most, cards.Count - Most);
        }

        public void Forget(string profile) => cards.RemoveAll(c => c.card.Profile == profile);

        public void Save(SaveData data) => data.friendCards = cards.Select(c => new FriendCardEntry { card = c.card.Write(), seenUtcTicks = c.seen.Ticks }).ToList();

        public void Restore(SaveData data)
        {
            cards.Clear();
            foreach (var entry in data?.friendCards ?? new())
                if (entry != null && cards.Count < Most && FriendCard.Read(entry.card, database) is { } card && cards.All(c => c.card.Profile != card.Profile))
                    cards.Add((card, new DateTime(Math.Clamp(entry.seenUtcTicks, 0, DateTime.MaxValue.Ticks), DateTimeKind.Utc)));
        }

        /// <summary>"today", "yesterday", "5 days ago".</summary>
        public static string Ago(DateTime seenUtc, DateTime nowUtc)
        {
            int days = Math.Max(0, (nowUtc.ToLocalTime().Date - seenUtc.ToLocalTime().Date).Days);
            return days == 0 ? "today" : days == 1 ? "yesterday" : $"{days:N0} days ago";
        }
    }
}
