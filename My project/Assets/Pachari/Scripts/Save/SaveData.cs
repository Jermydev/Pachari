using System;

namespace Pachari.Save
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 4;
        public int version = CurrentVersion;
        public string profileName;
        public long createdUtcTicks;
        public long lastSavedUtcTicks;
        public long gold;
        public System.Collections.Generic.List<SkillXpEntry> skills = new();
        public System.Collections.Generic.List<ItemCountEntry> items = new();
        public System.Collections.Generic.List<EquipmentEntry> equipment = new();
        public System.Collections.Generic.List<FarmingPlotEntry> farmingPlots = new();
        public string currentActionId;
        public double actionElapsed;
        public DateTime LastSavedUtc => new(lastSavedUtcTicks, DateTimeKind.Utc);
        public DateTime CreatedUtc => new(createdUtcTicks, DateTimeKind.Utc);
    }

    [Serializable] public struct SkillXpEntry { public string id; public long xp; }
    [Serializable] public struct ItemCountEntry { public string id; public long count; }
    [Serializable] public struct EquipmentEntry { public string skillId; public Pachari.Items.EquipmentSlot slot; public string itemId; }
    [Serializable] public struct FarmingPlotEntry { public int index; public string cropId; public long nextHarvestUtcTicks; public long growthDurationTicks; }
}
