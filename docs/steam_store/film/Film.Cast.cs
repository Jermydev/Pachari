// Test copy only. Who is in the pictures: a filled profile for the player, and pretend friends that are whole second games
// behind the real lobby messages. The kept copy is docs/steam_store/film/Film.Cast.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

public static partial class Film
{
    static IEnumerable<ItemDefinition> AllItems() => Db.AllItems.Where(i => i != null);
    static readonly string[] Styles = { "melee", "ranged", "magic" };
    static Dictionary<string, long> RecordsOf(GameSession s) => (Dictionary<string, long>)Member(s.Combat, "Records");
    static readonly MethodInfo found = typeof(ProfileStatistics).GetMethod("RecordFound", All);
    static void Found(GameSession s, string id, string skill) => found.Invoke(s.Statistics, found.GetParameters().Select((p, i) => i == 0 ? id : i == 1 ? (object)skill : p.DefaultValue).ToArray());

    /// The best things a crafter can make for these levels, worn.
    internal static void Dress(GameSession s, Func<string, int> levelOf)
    {
        var made = new HashSet<ItemDefinition>(Db.Skills.Where(k => k != null).SelectMany(k => k.Actions).Where(a => a?.Item != null && a.Category != "Relics" && !a.Item.Id.StartsWith("elite_")).Select(a => a.Item));
        foreach (string old in s.Inventory.Slots.ToList()) s.Inventory.Set(old, 0); s.Equipment.Unequip("combat", EquipmentSlot.Potion, s.Inventory);
        void Wear(string skill, EquipmentSlot slot, Func<ItemDefinition, double> worth, int level)
        {
            var best = made.Where(i => i.Fits(skill, slot) && i.RequiredSkillLevel <= level && !i.IsBoltAmmo && !i.IsCrossbow).OrderByDescending(worth).ThenByDescending(i => i.RequiredSkillLevel).FirstOrDefault();
            if (best == null || worth(best) <= 0) return; s.Equipment.Restore(skill, slot, best.Id, Db, level); if (best.IsAmmo) s.Inventory.Set(best.Id, 2431); if (slot == EquipmentSlot.Bait) s.Inventory.Set(best.Id, 618);
        }
        foreach (var style in Styles)
        {
            Wear(style, EquipmentSlot.Tool, i => i.CombatPower, levelOf(style));
            foreach (var slot in new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots }) Wear(style, slot, i => i.CombatGuard + i.CombatPower, levelOf(style));
        }
        Wear("ranged", EquipmentSlot.Ammo, i => i.AmmoDamagePercent, levelOf("ranged")); Wear("defence", EquipmentSlot.Tool, i => i.CombatGuard, levelOf("defence")); Wear("combat", EquipmentSlot.Charm, i => i.CombatPower, levelOf("defence"));
        foreach (var k in Db.Skills.Where(k => k != null && !CombatSkills.Ids.Contains(k.Id))) foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot))) if (slot != EquipmentSlot.Potion) Wear(k.Id, slot, i => i.RequiredSkillLevel, levelOf(k.Id));
        int alchemy = levelOf("alchemy"); var potion = made.Where(i => i.HealingAmount > 0 && Db.Get("alchemy").Actions.Any(a => a.Item == i && a.RequiredLevel <= alchemy)).OrderByDescending(i => i.HealingAmount).FirstOrDefault();
        if (potion != null) { s.Inventory.Set(potion.Id, 362); s.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, s.Inventory); }
    }

    /// hero <slot> <name> <style> <level> <gold> [skill=level ...] [town=n] [stop=n] [look=outfit] [dye=dye] [title=id]: makes the profile, saves it in this copy's own folder and opens it.
    static string Hero(string[] a)
    {
        int slot = int.Parse(a[0]) - 1, level = int.Parse(a[3]); string style = a[2]; var dice = new System.Random(7);
        var said = a.Skip(5).Select(x => x.Split('=')).ToDictionary(x => x[0], x => x[1]); var levels = new Dictionary<string, int>();
        foreach (var k in Db.Skills.Where(k => k != null))
            levels[k.Id] = said.TryGetValue(k.Id, out var l) ? int.Parse(l) : k.Id == style ? level : k.Id == "defence" ? Math.Min(99, level + 1) : Styles.Contains(k.Id) ? level - 9 - dice.Next(8) : Math.Max(5, level - 4 - dice.Next(14));
        var s = GameSession.CreateNew(slot, a[1], DateTime.UtcNow.AddDays(-74), Db); s.Guide.Restore(false, 0); s.AddTestGold(long.Parse(a[4]));
        foreach (var k in levels) { long from = XpTable.XpForLevel(k.Value), to = k.Value < 99 ? XpTable.XpForLevel(k.Value + 1) : from; s.Skills.SetXp(k.Key, from + (long)((to - from) * (.2 + .6 * dice.NextDouble()))); }
        Dress(s, id => levels.TryGetValue(id, out int l) ? l : 1);
        // Places and enemies a player of this level has been through, and what they picked up on the way.
        foreach (var area in Db.CombatAreas) foreach (var e in area.Enemies) if (e != null && e.Level <= level) RecordsOf(s)[e.Id] = 40 + dice.Next(400);
        foreach (var d in Db.Dungeons) if (d.RecommendedLevel <= level + 5) { RecordsOf(s)[d.Id] = 3 + dice.Next(12); foreach (var w in d.Waves) if (w.Enemy != null) RecordsOf(s)[w.Enemy.Id] = 5 + dice.Next(40); }
        foreach (var area in Db.CombatAreas) foreach (var e in area.Enemies) if (e != null && !RecordsOf(s).ContainsKey(e.Id) && area.RequiredLevel <= level) RecordsOf(s)[e.Id] = 12;
        s.Combat.Note("summit_map"); s.Combat.Note(LastAct.DungeonOpenRecord);
        var data = s.ToSaveData(DateTime.UtcNow);
        foreach (var u in ToolUpgrades.All(Db)) if (levels.TryGetValue(u.SkillId, out int ul) && u.RequiredLevel <= ul - 4) data.toolUpgradeIds.Add(u.Id);
        var items = data.items.ToDictionary(i => i.id, i => i.count);
        foreach (var k in Db.Skills.Where(k => k != null))
        {
            int mine = levels[k.Id];
            foreach (var act in k.Actions.Where(x => x?.Item != null && x.RequiredLevel <= mine && x.Category != "Relics"))
            {
                Found(s, act.Item.Id, k.Id); if (items.ContainsKey(act.Item.Id)) continue;
                if (act.Item.IsEquipment) { if (act.Item.GearRarity == GearRarity.None && act.RequiredLevel < mine - 12 && act.RequiredLevel > mine - 34 && dice.Next(7) == 0) items[act.Item.Id] = 1 + dice.Next(2); continue; }
                bool fresh = act.RequiredLevel > mine - 30; if (fresh || dice.Next(3) == 0) items[act.Item.Id] = fresh ? 120 + dice.Next(2100) : 20 + dice.Next(260);
                foreach (var d in act.ChanceDrops) if (d.item != null && !d.item.IsEquipment) { items[d.item.Id] = 2 + dice.Next(40); Found(s, d.item.Id, k.Id); }
            }
            foreach (var crop in k.Crops.Where(c => c != null && c.RequiredLevel <= mine)) { if (crop.SeedItem != null) items[crop.SeedItem.Id] = 4 + dice.Next(60); if (crop.ProduceItem != null) items[crop.ProduceItem.Id] = 30 + dice.Next(700); }
        }
        data.statistics = s.ToSaveData(DateTime.UtcNow).statistics; data.statistics.playtimeSeconds = 3600 * (4.2 * level); data.items = items.Select(i => new ItemCountEntry { id = i.Key, count = i.Value }).ToList();
        int town = said.TryGetValue("town", out var tw) ? int.Parse(tw) : 2; data.town = TownCatalog.Buildings.Select((b, i) => new TownBuildingEntry { id = b.Id, level = Math.Max(b.StartLevel, Math.Min(5, town + (i * 7 + 3) % 3 - 1)) }).ToList();
        if (said.TryGetValue("look", out var look)) { data.ownedLooks.Add(look); data.wornOutfit = look; } if (said.TryGetValue("dye", out var dye)) { data.ownedLooks.Add(dye); data.wornDye = dye; }
        if (said.TryGetValue("title", out var title)) { data.titlesEarned.Add(title); data.titleShown = title; }
        data.guideOn = false; foreach (var ach in AchievementCatalog.All) data.achievementsEarned.Add(ach.Id); foreach (var t in TitleCatalog.For(Db).All) if (!data.titlesEarned.Contains(t.Id)) data.titlesEarned.Add(t.Id); // or they all pop up at the first hit
        // The story stands at stop=n: everything before it is done, and of its own quests each is a different part of the way.
        // Without a word: the first stop this fighter has no level for yet; one after the last one: all told.
        int stop = said.TryGetValue("stop", out var st) ? int.Parse(st) : s.Quests.Definitions.Where(q => q.RequiredSkillLevel > level).Select(q => q.Stop).DefaultIfEmpty(s.Quests.Definitions.Max(q => q.Stop) + 1).Min(), going = 0;
        data.quests = new List<QuestProgressEntry>(); data.storyFrom = 0; data.storyPlan = QuestJournal.StoryPlan;
        foreach (var q in s.Quests.Definitions.Where(q => q.Stop <= stop))
        {
            var entry = new QuestProgressEntry { id = q.Id, accepted = true, claimed = q.Stop < stop, progress = q.Goal }; data.quests.Add(entry); if (entry.claimed) continue;
            double share = new[] { .6, .72, .5 }[going++ % 3]; int part = 0;
            foreach (var x in q.Parts) entry.parts.Add(new QuestPartEntry { key = x.Key, count = Math.Min(x.Count - 1, (int)Math.Ceiling(x.Count * Math.Min(1, share + .2 * part++))) });
            entry.progress = q.Parts.Count == 0 ? (int)(q.Goal * share) : q.Parts.Count == 1 ? entry.parts[0].count : 0;
        }
        if (GM.Current != null) GM.ExitToProfiles();
        if (System.IO.Directory.Exists(SaveSystem.DefaultDirectory)) foreach (var f in System.IO.Directory.GetFiles(SaveSystem.DefaultDirectory, $"slot{slot + 1}*", System.IO.SearchOption.AllDirectories)) System.IO.File.Delete(f);
        data.lastSavedUtcTicks = DateTime.UtcNow.Ticks; GM.Saves.Save(slot, data); GM.Play(slot); GM.ExitToProfiles(); bool ok = GM.Play(slot); // twice: the first time what is already done is only counted
        TakeSets(); Set("s.Gold", a[4]);
        return $"{a[1]} open: {ok}, bank {S?.Inventory.UsedSlots}/{S?.Inventory.Capacity}, style {S?.CampStyle}, " + string.Join(", ", levels.Select(l => l.Key + " " + l.Value));
    }

    /// Rewards of sets that wait for a click are taken, so "What next" says what comes now; the purse stays as it was.
    static string TakeSets()
    {
        long gold = S.Gold; S.ItemSets.Check(); int n = 0; foreach (var set in S.ItemSets.All.Where(x => S.ItemSets.CanClaim(x.Id)).ToList()) { S.ItemSets.Claim(set.Id); n++; }
        Set("s.Gold", gold.ToString()); return n + " set rewards taken, left " + S.ItemSets.ReadyCount;
    }

    /// The game was closed for this many hours: back to the title, with the save as old as that.
    static string Sleep(float hours)
    {
        int slot = S.Slot; GM.ExitToProfiles(); var d = GM.Saves.Load(slot); long back = TimeSpan.FromHours(hours).Ticks; d.lastSavedUtcTicks -= back; d.clockMarkUtcTicks = Math.Min(d.clockMarkUtcTicks, d.lastSavedUtcTicks); GM.Saves.Save(slot, d); return "closed for " + hours + " hours";
    }
}
