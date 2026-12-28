using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// A profile that is saved, opened and saved again is the same profile, field by field, at any moment of the game. Nothing
    /// has to be listed here: a field that is new in SaveData is compared by itself.
    /// </summary>
    public class SaveRoundTripTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static SaveData Copy(SaveData data) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

        // They run down with the real time between two saves.
        private static readonly string[] RunDown = { "version", "lastSavedUtcTicks", "clockMarkUtcTicks", "foodBuffRemainingSeconds", "campGoalBonusSeconds", "writtenBy" };

        /// <summary>What is not the same in two saves; lists count as the same in another order.</summary>
        internal static List<string> Differences(SaveData before, SaveData after, params string[] except)
        {
            var found = new List<string>();
            foreach (var field in typeof(SaveData).GetFields().Where(f => !f.IsLiteral && !f.IsStatic && !RunDown.Contains(f.Name) && !except.Contains(f.Name)))
            {
                string a = Text(field, before), b = Text(field, after);
                if (a != b) found.Add($"{field.Name}: {a} -> {b}");
            }
            return found;
        }

        private static string Text(System.Reflection.FieldInfo field, SaveData data)
        {
            object value = field.GetValue(data);
            if (value is not IList list) return One(value);
            return string.Join(", ", list.Cast<object>().Select(One).OrderBy(t => t, StringComparer.Ordinal));
        }

        private static string One(object value) => value == null ? "" : value is string || value.GetType().IsPrimitive ? value.ToString() : JsonUtility.ToJson(value);

        [Test] public void AProfileIsTheSameAfterEverySaveInTheMiddleOfPlaying() => Cases.Run(this);
        private void AProfileIsTheSameAfterEverySaveInTheMiddleOfPlaying([NUnit.Framework.Range(1, 12)] int seed)
        {
            var database = Database();
            var dice = new System.Random(seed);
            UnityEngine.Random.InitState(seed);
            var session = RaidSimulation.Crafted(database, 20 + seed * 13 % 79, 500);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, Math.Max(session.Skills.GetXp(skill.Id), XpTable.XpForLevel(dice.Next(10, 99))));
            session.Inventory.AddSlots(400);
            foreach (var item in database.AllItems.OrderBy(_ => dice.Next()).Take(150)) if (!item.IsEquipment) session.Inventory.Add(item.Id, dice.Next(1, 400));
            // The simulation puts gear on without the bank; whoever plays has found all they wear, and a load would note it.
            foreach (var id in session.Equipment.All.Select(e => e.itemId).Concat(session.Inventory.All.Select(e => e.Key)).ToList()) session.Statistics.RecordFound(id);
            session.AddTestGold(5_000_000);
            session.Merchant.ForceAppear();
            for (int step = 0; step < 120; step++)
            {
                int what = dice.Next(Moves.Length);
                Moves[what](session, database, dice);
                session.TickContent(1f);
                if (step % 4 != 3) continue;
                var saved = Copy(session.ToSaveData(DateTime.UtcNow));
                var again = GameSession.FromSave(0, Copy(saved), database);
                CollectionAssert.IsEmpty(Differences(saved, again.ToSaveData(DateTime.UtcNow), NotKept(saved)), $"step {step}, after move {what}");
                if (step % 20 == 19) session = again; // and the game goes on from it
            }
        }

        // The wait for the next enemy is not kept: after loading it stands there at once and counts as fought. With a new wave that is another enemy. The wave says nothing outside of a dungeon.
        private static string[] NotKept(SaveData saved) => (saved.fightAwaitingRespawn ? new[] { "fightAwaitingRespawn", "statistics" } : new string[0])
            .Concat(saved.fightAwaitingRespawn && !string.IsNullOrEmpty(saved.fightDungeonId) ? new[] { "fightEnemyId" } : new string[0])
            .Concat(string.IsNullOrEmpty(saved.fightDungeonId) ? new[] { "fightWave" } : new string[0]).ToArray();

        private static T Any<T>(IEnumerable<T> all, System.Random dice) { var list = all.ToList(); return list.Count == 0 ? default : list[dice.Next(list.Count)]; }

        private static readonly Action<GameSession, SkillDatabase, System.Random>[] Moves =
        {
            (s, db, dice) => { s.Runner.TryStart(Any(db.Skills.SelectMany(k => k.Actions).Where(a => a != null && a.IsUnlocked(s.Skills)), dice)); s.Runner.Tick(dice.Next(1, 300)); },
            (s, db, dice) => { if (s.Runner.Current is { } a) s.WorkGoals.SetAmount(a.Id, a.Skill.Id, dice.Next(1, 200)); s.Runner.Tick(dice.Next(1, 100)); },
            (s, db, dice) => { var area = Any(db.CombatAreas, dice); s.Combat.StartAreaCombat(area, Any(area.Enemies, dice), Any(RaidFighter.Styles, dice)); Fight(s, dice); },
            (s, db, dice) => { var d = Any(db.Dungeons, dice); if (s.Combat.StartDungeon(d, Any(RaidFighter.Styles, dice))) s.WorkGoals.SetRunsAgain(WorkGoals.DungeonId(d.Id), s.Combat.ActiveSkillId, dice.Next(1, 5)); Fight(s, dice); },
            (s, db, dice) => Fight(s, dice),
            (s, db, dice) => { var (id, count) = Any(s.Inventory.All, dice); s.SellItem(id, Math.Max(1, count / dice.Next(1, 4)), db); },
            (s, db, dice) => { if (Any(s.SoldLately.All, dice) is { } sale) s.BuyBack(sale, dice.Next(1, 50)); },
            (s, db, dice) => s.PlantAllPlots(_ => Any(s.Farming.Crops, dice).Id, s.CropTimeUtc),
            (s, db, dice) => s.Farming.HarvestAll(s.CropTimeUtc.AddHours(dice.Next(20))),
            (s, db, dice) => s.Requests.Ask(Any(db.AllItems.Where(CampRequests.CanAskFor), dice).Id, dice.Next(1, 500)),
            (s, db, dice) => { s.Contracts.Look(); if (!s.Contracts.Take(Any(s.Contracts.Offered, dice))) s.Contracts.GiveBack(); },
            (s, db, dice) => s.Maps.Work("mining", dice.Next(1, 40_000)),
            (s, db, dice) => { if (Any(s.Maps.Answers(), dice) is { } place) s.Maps.Dig(place.Id); },
            (s, db, dice) => s.Choices.Choose(Any(MasteryChoiceCatalog.All, dice), dice.Next(1, 3)),
            (s, db, dice) => s.Trophies.Put(dice.Next(3), Any(s.Trophies.Catalog.All.Where(s.Trophies.IsEarned), dice)),
            (s, db, dice) => s.ItemSets.Claim(Any(s.ItemSets.All.Where(x => s.ItemSets.CanClaim(x.Id)), dice)?.Id),
            (s, db, dice) => { if (Any(s.Merchant.Offers, dice) is { } offer) s.Merchant.TryPurchase(offer.Item.Id, s); s.Merchant.Tick(dice.Next(1, 400)); },
            (s, db, dice) => s.Raids.UseRole(Any(GroupRoles.All, dice).Id),
            (s, db, dice) => { var tab = s.BankTabs.All.Count < 3 ? s.BankTabs.Add("Tab") : Any(s.BankTabs.All, dice); s.BankTabs.Move(Any(s.Inventory.All, dice).Key, tab); s.BankTabs.SetForgets(tab, dice.Next(2) == 0); },
            (s, db, dice) => s.Inventory.Marks.SetLocked(Any(s.Inventory.All, dice).Key, dice.Next(2) == 0),
            (s, db, dice) => s.BuyToolUpgrade(Any(ToolUpgrades.All(db), dice).Id),
            (s, db, dice) => s.LowCards.SetHidden(Any(db.Skills, dice).Id, dice.Next(2) == 0),
            (s, db, dice) => s.Companions.Add(Any(CompanionCatalog.All, dice)),
            (s, db, dice) => { var a = Any(SpecialAttacks.All, dice); s.Combat.Specials.Choose(a.Style, false, dice.Next(2), a); },
            (s, db, dice) => { var chest = Any(db.AllItems.Where(i => i.IsChest), dice); s.Inventory.Add(chest.Id, 3); s.Open(chest.Id, dice.Next(1, 4)); },
            (s, db, dice) => s.ConsumeFood(Any(db.AllItems.Where(i => i.HasSkillBuff && s.Inventory.Count(i.Id) > 0), dice)?.Id, db),
            (s, db, dice) => { var b = Any(TownCatalog.Buildings, dice); s.DonateToTown(b.Id, dice.Next(3), dice.Next(1, 5000)); },
            (s, db, dice) => { if (Any(db.AllItems.Where(i => i.IsEquipment), dice) is { } gear) { s.Inventory.Add(gear.Id, 1); s.Combat.TryEquipItem(gear.EquipmentSkillId, gear.EquipmentSlot, gear); } },
        };

        private static void Fight(GameSession session, System.Random dice)
        {
            int rounds = dice.Next(1, 2000);
            for (int i = 0; i < rounds && session.Combat.IsActive; i++) session.Combat.Tick(.25f);
        }

        [Test] public void ASaveOfAnOlderVersionIsTheSameFromTheSecondTimeOn() => Cases.Run(this);
        private void ASaveOfAnOlderVersionIsTheSameFromTheSecondTimeOn([Values("version10", "version11", "version12", "version13", "version14")] string file)
        {
            var database = Database();
            var old = JsonUtility.FromJson<SaveData>(AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Pachari/Tests/EditMode/OldSaves/{file}.json").text);
            var opened = GameSession.FromSave(0, old, database);
            opened.Bounties.Tick(DateTime.Now); // as the game does right after the time away, however old the save is
            var first = Copy(opened.ToSaveData(DateTime.UtcNow));
            var second = GameSession.FromSave(0, Copy(first), database).ToSaveData(DateTime.UtcNow);
            CollectionAssert.IsEmpty(Differences(first, second));
        }
    }
}
