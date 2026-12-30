using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>
    /// A player who did all the main story asked for before one of its bosses, and nothing more: the armour that can be made with the levels
    /// behind the goods of the quests before, a necklace of these levels, and the strongest potion of them, or a stronger one that is handed out right before the boss.
    /// </summary>
    public sealed class StoryFighter
    {

        private static readonly EquipmentSlot[] Armour = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };

        public readonly SkillDatabase Database;
        public readonly QuestDefinition Quest;
        public readonly DungeonDefinition Dungeon;
        public readonly string Style;
        /// <summary>How they stood all the way, and stand now.</summary>
        public readonly Stance Stance;
        /// <summary>The crafting and gathering levels the story asked for, and Defence. A test can try others.</summary>
        public readonly Dictionary<string, int> Asked = new();
        /// <summary>A knight who fights with a greatsword instead of a shield, as soon as one can be forged.</summary>
        public bool BothHands;
        /// <summary>With both hands on a spear, not on a greatsword.</summary>
        public bool Spear;
        public ItemDefinition Potion;
        public readonly List<string> Worn = new();

        /// <param name="withItsStop">Also what is asked beside this fight: for a hunt that goes on for days.</param>
        /// <param name="stance">In the attack stance Defence learns least: whoever wins like that wins in every way.</param>
        public StoryFighter(SkillDatabase database, IReadOnlyList<QuestDefinition> story, QuestDefinition boss, string style, bool withItsStop = false, Stance stance = Stance.Attack)
        {
            (Database, Quest, Style, Stance) = (database, boss, style, stance);
            Dungeon = DungeonOf(database, boss);
            var before = story.Where(q => q.Stop < boss.Stop).ToList();
            foreach (var quest in withItsStop ? story.Where(q => q.Stop <= boss.Stop) : before)
            {
                if (quest.RequiredSkillId != null && database.Get(quest.RequiredSkillId) is { Group: not SkillGroup.Combat }) Want(quest.RequiredSkillId, quest.RequiredSkillLevel);
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Bring) foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId)) Want(skill, level);
                    else if (part.Kind == QuestPartKind.Level) Want(part.TargetId, part.Count);
            }
            Want("defence", StyleLevel - Behind(stance, StyleLevel));
            var shown = before.Where(q => q.Stop == boss.Stop - 1).SelectMany(q => q.ItemRewards).Where(r => r.Brews == null).SelectMany(r => r.ItemIds).ToList();
            Potion = database.HealingItems.Where(i => i.Id.EndsWith("_health_potion") && (CanMake(i) || shown.Contains(i.Id))).OrderBy(i => i.HealingAmount).Last();
        }

        /// <summary>To try out other levels.</summary>
        public StoryFighter With(params (string skill, int level)[] other)
        {
            foreach (var (skill, level) in other) Asked[skill] = level;
            return this;
        }

        /// <summary>
        /// Defence comes along with the wins: so many levels behind the style that a player used all the way in this stance (FightClimb), without the XP
        /// of quests and gear. Before level 20 guarding heavy blows only is not open yet.
        /// </summary>
        public static int Behind(Stance stance, int level) => stance switch { Stance.Guard => 0, Stance.HeavyBlows => level < 20 ? 5 : 2, _ => level < 20 ? 5 : 7 };

        private int StyleLevel => Quest.RequiredSkillLevel;
        private void Want(string skill, int level) => Asked[skill] = Math.Max(Asked.GetValueOrDefault(skill, 1), level);

        /// <summary>The quests of the story that end with the boss of a dungeon.</summary>
        public static IEnumerable<QuestDefinition> Bosses(SkillDatabase database, IEnumerable<QuestDefinition> story) => story.Where(q => (q.IsActFinal || q.Id == TownHallEndsActOne.After) && DungeonOf(database, q) != null);
        private static DungeonDefinition DungeonOf(SkillDatabase database, QuestDefinition quest) =>
            quest.TargetEnemyId == null ? null : database.Dungeons.FirstOrDefault(d => d != null && d.Waves.Last().Enemy.Id == quest.TargetEnemyId);

        private bool CanMake(ItemDefinition item) => QuestGoods.MakerOf(Database, item.Id) != null
            && QuestGoods.LevelsBehind(Database, item.Id).All(l => Database.Get(l.Key).Group == SkillGroup.Gathering || Asked.GetValueOrDefault(l.Key, 1) >= l.Value);

        /// <summary>Rested, in this gear, with many of the potion and every dungeon open.</summary>
        public GameSession Ready(long potions = 5000)
        {
            var session = GameSession.CreateNew(0, "Story", DateTime.UtcNow, Database).WithoutPetLuck();
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(id == "defence" ? Asked["defence"] : StyleLevel));
            foreach (string old in session.Inventory.Slots.ToList()) session.Inventory.Set(old, 0);
            foreach (var worn in session.Equipment.All.ToList()) { session.Equipment.Unequip(worn.skillId, worn.slot, session.Inventory); session.Inventory.Set(worn.itemId, 0); }
            Worn.Clear();
            if (!BothHands || !Wear(session, Style, EquipmentSlot.Tool, i => Spear ? i.IsSpear() : i.IsHeavy())) Wear(session, Style, EquipmentSlot.Tool, i => !i.IsHeavy() && !i.IsSpear() && (Style != "magic" || i.IsStaff()));
            foreach (var slot in Armour) Wear(session, Style, slot);
            if (Style == "ranged") Wear(session, Style, EquipmentSlot.Ammo);
            if (Style == "magic")
            {
                RaidSimulation.GiveRunes(session, Database, StyleLevel, 100_000);
                var hunted = Database.CombatAreas.SelectMany(a => a.Enemies).FirstOrDefault(e => e.Id == Quest.TargetEnemyId);
                if (Dungeon != null || hunted != null) // the card names it, and the signs of an enemy
                    session.Combat.TakeType(DamageTypes.Elements.Where(session.Combat.IsOpen).OrderBy(e => Dungeon != null ? CombatManager.HitsToClear(Dungeon, e) : -hunted.Spot.Bonus(e) - hunted.Spot.HitChance(e)).First());
            }
            if (Style == "melee" && !session.Combat.BothHandsTaken("melee")) Wear(session, "defence", EquipmentSlot.Tool);
            Wear(session, "combat", EquipmentSlot.Charm, i => i.Id.EndsWith("_necklace"));
            GearPath.KeepWholeSet(session, Database, Style, Database.AllItems.Where(i => i != null && ItemDefinition.IsBodyArmour(i.EquipmentSlot) && CanMake(i)));
            foreach (var enemy in Database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in Database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Note(LastAct.DungeonOpenRecord);
            Put(session, "combat", EquipmentSlot.Potion, Potion);
            session.Inventory.Set(Potion.Id, potions);
            session.Combat.SetStance(Style, Stance);
            session.Combat.FillHealth();
            return session;
        }

        private bool Wear(GameSession session, string owner, EquipmentSlot slot, Func<ItemDefinition, bool> suits = null)
        {
            var best = Database.AllItems.Where(i => i != null && i.Fits(owner, slot) && !i.IsBoltAmmo && !i.IsCrossbow && i.RequiredSkillLevel <= StyleLevel && !i.Id.StartsWith("elite_")
                    && CanMake(i) && suits?.Invoke(i) != false)
                .OrderByDescending(i => i.RequiredSkillLevel).ThenByDescending(i => i.CombatPower + i.CombatGuard).FirstOrDefault();
            if (best != null) Put(session, owner, slot, best);
            return best != null;
        }

        private void Put(GameSession session, string owner, EquipmentSlot slot, ItemDefinition item)
        {
            session.Inventory.Set(item.Id, item.IsAmmo ? 100_000 : 1);
            if (!session.Combat.TryEquipItem(owner, slot, item)) throw new InvalidOperationException($"{item.Id}: {session.Combat.LastMessage}");
            Worn.Add(item.Id);
        }

        /// <summary>Really fights the dungeon from start to end, as the open game does, in steps of this many seconds.</summary>
        public (bool won, long potions) Fight(int luck, float step = .25f)
        {
            const long plenty = 5000;
            var session = Ready(plenty);
            UnityEngine.Random.InitState(luck);
            long cleared = session.Combat.DefeatedCount(Dungeon.Id);
            if (!session.EnterOnce(Dungeon, Style)) throw new InvalidOperationException(session.Combat.LastMessage);
            for (double t = 0; t < 7200 && session.Combat.IsActive; t += step) session.Combat.Tick(step);
            return (session.Combat.DefeatedCount(Dungeon.Id) > cleared, plenty - session.Inventory.Count(Potion.Id));
        }

        /// <summary>One line for a table: how many of these fights were lost, the potions they took, what the card says and what was worn.</summary>
        public string Line(int fights, float step = .25f)
        {
            int fell = 0;
            long most = 0;
            for (int i = 0; i < fights; i++) { var (won, potions) = Fight(1000 + i, step); if (!won) fell++; most = Math.Max(most, potions); }
            var card = Ready().Combat.WhatToBring(Dungeon, Style);
            return $"stop {Quest.Stop} {Dungeon.Id} {Style}: fell {fell} of {fights}, {Potion.Id} at most {most} | {(card.isReady ? "SAFE" : "WARNS")} {card.text} | defence {Asked["defence"]} {string.Join(" ", Worn)}";
        }
    }
}
