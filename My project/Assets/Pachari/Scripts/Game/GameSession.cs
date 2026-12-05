using System;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Live state for one profile and its save conversion.</summary>
    public class GameSession
    {
        public int Slot { get; }
        public string ProfileName { get; }
        public DateTime CreatedUtc { get; }
        public PlayerSkills Skills { get; } = new();
        public Inventory Inventory { get; } = new();
        public EquipmentLoadout Equipment { get; } = new();
        public ActionRunner Runner { get; }

        private GameSession(int slot, string profileName, DateTime createdUtc, SkillDatabase database)
        {
            Slot = slot; ProfileName = profileName; CreatedUtc = createdUtc;
            Runner = new ActionRunner(Skills, Inventory, Equipment, database);
        }
        public static GameSession CreateNew(int slot, string profileName, DateTime nowUtc, SkillDatabase database = null) =>
            new(slot, profileName, nowUtc, database);

        public static GameSession FromSave(int slot, SaveData data, SkillDatabase database)
        {
            var session = new GameSession(slot, data.profileName, data.CreatedUtc, database);
            if (data.skills != null) foreach (var entry in data.skills) session.Skills.SetXp(entry.id, entry.xp);
            if (data.items != null) foreach (var entry in data.items) session.Inventory.Set(entry.id, entry.count);
            if (data.equipment != null)
                foreach (var entry in data.equipment) session.Equipment.Restore(entry.skillId, entry.slot, entry.itemId, database);
            var action = database != null ? database.FindAction(data.currentActionId) : null;
            if (action != null) session.Runner.TryResume(action, data.actionElapsed);
            return session;
        }

        public SaveData ToSaveData(DateTime nowUtc)
        {
            var data = new SaveData { profileName = ProfileName, createdUtcTicks = CreatedUtc.Ticks,
                lastSavedUtcTicks = nowUtc.Ticks, currentActionId = Runner.Current != null ? Runner.Current.Id : "",
                actionElapsed = Runner.Elapsed };
            foreach (var (id, xp) in Skills.All) data.skills.Add(new SkillXpEntry { id = id, xp = xp });
            foreach (var (id, count) in Inventory.All) data.items.Add(new ItemCountEntry { id = id, count = count });
            foreach (var entry in Equipment.All) data.equipment.Add(entry);
            return data;
        }
    }
}
