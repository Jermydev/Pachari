using System;
using System.Collections.Generic;

namespace Pachari.Save
{
    /// <summary>Everything stored for one profile. Serialized with JsonUtility, so only lists, no dictionaries.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string profileName;
        public long createdUtcTicks;
        public long lastSavedUtcTicks;
        public List<SkillXpEntry> skills = new();
        public List<ItemCountEntry> items = new();
        /// <summary>Id of the action that was running, or empty.</summary>
        public string currentActionId;
        /// <summary>Seconds already spent on the running action's current completion.</summary>
        public double actionElapsed;

        public DateTime LastSavedUtc => new(lastSavedUtcTicks, DateTimeKind.Utc);
        public DateTime CreatedUtc => new(createdUtcTicks, DateTimeKind.Utc);
    }

    [Serializable]
    public struct SkillXpEntry
    {
        public string id;
        public long xp;
    }

    [Serializable]
    public struct ItemCountEntry
    {
        public string id;
        public long count;
    }
}
