using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The same ring is worn once. Nothing gets lost in a save that has it twice.</summary>
    public class OneRingTests
    {
        [Test]
        public void TheSameRingIsWornOnce()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex();
            var rings = database.AllItems.Where(i => i != null && i.IsFighterGear && ItemDefinition.IsRingSlot(i.EquipmentSlot)).Take(2).ToList();
            var session = GameSession.CreateNew(0, "Ring", DateTime.UtcNow, database);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(99));
            foreach (var ring in rings) session.Inventory.Set(ring.Id, 2);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Ring1, rings[0]), session.Combat.LastMessage);
            Assert.IsFalse(session.Combat.TryEquipItem("melee", EquipmentSlot.Ring2, rings[0]));
            StringAssert.Contains("Each ring is worn once", session.Combat.LastMessage);
            Assert.AreEqual(1, session.Inventory.Count(rings[0].Id));
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Ring2, rings[1]), "another one");

            var data = session.ToSaveData(DateTime.UtcNow);
            int at = data.equipment.FindIndex(e => e.slot == EquipmentSlot.Ring2);
            data.equipment[at] = new EquipmentEntry { skillId = data.equipment[at].skillId, slot = EquipmentSlot.Ring2, itemId = rings[0].Id };
            var loaded = GameSession.FromSave(0, data, database);
            Assert.AreEqual(2, loaded.Inventory.Count(rings[0].Id));
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("Each ring is worn once now")));
        }

        private static GameSession Fighter(SkillDatabase database, out ItemDefinition[] rings)
        {
            rings = database.AllItems.Where(i => i != null && i.IsFighterGear && ItemDefinition.IsRingSlot(i.EquipmentSlot)).Take(3).ToArray();
            var session = GameSession.CreateNew(0, "Ring", DateTime.UtcNow, database);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(99));
            return session;
        }

        private static (string, string) Worn(GameSession s) => (s.Equipment.GetItemId("melee", EquipmentSlot.Ring1), s.Equipment.GetItemId("melee", EquipmentSlot.Ring2));
        private static long Owned(GameSession s, string id) => s.Inventory.Count(id) + s.Equipment.All.Count(e => e.itemId == id);
        private static EquipmentEntry Entry(EquipmentSlot slot, string id, string skill = "melee") => new() { skillId = skill, slot = slot, itemId = id };

        [Test]
        public void AGearSetNeverPutsTheSameRingOnTwice()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex();
            var session = Fighter(database, out var r);
            foreach (var ring in r) session.Inventory.Set(ring.Id, 3);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.gearSets = new() // one from the time when a ring could be worn twice, and one for another hand
            {
                new() { name = "Old", style = "melee", pieces = new() { Entry(EquipmentSlot.Ring1, r[0].Id), Entry(EquipmentSlot.Ring2, r[0].Id) } },
                new() { name = "Gone", style = "melee", pieces = new() { Entry(EquipmentSlot.Ring1, r[1].Id), Entry(EquipmentSlot.Ring2, r[0].Id) } },
            };
            session = GameSession.FromSave(0, data, database);
            var (old, gone) = (session.GearSets.All[0], session.GearSets.All[1]);
            void Wear(ItemDefinition first, ItemDefinition second)
            {
                foreach (var slot in new[] { EquipmentSlot.Ring1, EquipmentSlot.Ring2 }) session.Combat.TryUnequipItem("melee", slot);
                Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Ring1, first) && session.Combat.TryEquipItem("melee", EquipmentSlot.Ring2, second), session.Combat.LastMessage);
            }

            Wear(r[0], r[1]);
            Assert.IsTrue(session.GearSets.Wear(old).Complete);
            Assert.AreEqual((r[0].Id, (string)null), Worn(session), "the second place is empty");
            Assert.IsTrue(session.GearSets.IsWorn(old));

            // The ring for the first place is sold, and the one for the second is on the first hand.
            Wear(r[0], r[2]);
            session.Inventory.Set(r[1].Id, 0);
            var report = session.GearSets.Wear(gone);
            Assert.AreEqual((r[0].Id, r[2].Id), Worn(session));
            StringAssert.Contains("Each ring is worn once", report.Text);
            // Both places change hands at once.
            session.Inventory.Set(r[1].Id, 1);
            Wear(r[0], r[1]);
            Assert.IsTrue(session.GearSets.Wear(gone).Complete);
            Assert.AreEqual((r[1].Id, r[0].Id), Worn(session));
            Assert.AreEqual((3L, 1L, 3L), (Owned(session, r[0].Id), Owned(session, r[1].Id), Owned(session, r[2].Id)), "nothing lost, nothing doubled");
        }

        [Test]
        public void AnOldSaveWithDoubleRingsKeepsThemAllAndGetsOneNote()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex();
            var session = Fighter(database, out var fight);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            var works = database.Skills.Where(s => s.Group != SkillGroup.Combat).Select(s => (s.Id, ring: database.AllItems.FirstOrDefault(i => i != null && i.Fits(s.Id, EquipmentSlot.Ring1)))).Where(w => w.ring != null).Take(4).ToList();
            var data = session.ToSaveData(DateTime.UtcNow);
            data.version = 30;
            data.equipment.RemoveAll(e => ItemDefinition.IsRingSlot(e.slot));
            foreach (var (skill, ring) in works.Append(("melee", fight[0])))
                foreach (var slot in new[] { EquipmentSlot.Ring1, EquipmentSlot.Ring2 }) data.equipment.Add(Entry(slot, ring.Id, skill));
            foreach (var item in database.AllItems.Where(i => i != null && !i.IsEquipment)) // a bank as full as it can be
                if (data.items.Count < session.Inventory.Capacity && data.items.All(e => e.id != item.Id)) data.items.Add(new ItemCountEntry { id = item.Id, count = 1 });
            var loaded = GameSession.FromSave(0, data, database);
            foreach (string id in works.Select(w => w.ring.Id).Append(fight[0].Id).Distinct())
                Assert.AreEqual(data.equipment.Count(e => e.itemId == id) + data.items.Where(e => e.id == id).Sum(e => e.count), Owned(loaded, id), id);
            foreach (var worn in loaded.Equipment.All.Where(e => e.slot == EquipmentSlot.Ring2))
                Assert.AreNotEqual(loaded.Equipment.GetItemId(worn.skillId, EquipmentSlot.Ring1), worn.itemId, worn.skillId);
            string note = loaded.LoadNotes.Single(n => n.Contains("Each ring is worn once now"));
            StringAssert.Contains(fight[0].DisplayName, note);
        }
    }
}
