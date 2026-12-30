using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// What an empty place for gear shows: a grey picture on a phone, and on a computer the shape of what belongs there, drawn on the wood with chalk.
    /// </summary>
    public static class EquipmentSlotIcons
    {
        private static readonly Dictionary<string, Texture2D> Cache = new();

        public static Texture2D For(EquipmentSlot slot, bool combat = false)
        {
            string file = ItemDefinition.IsRingSlot(slot) ? "ring" : slot.ToString().ToLowerInvariant();
            if (combat && slot == EquipmentSlot.Tool) file = "weapon";
            return Load(file);
        }

        public static Texture2D Shield => Load("shield");

        /// <summary>A tool is drawn as the one the skill works with.</summary>
        public static Texture2D Chalk(EquipmentSlot slot, string skill = null, bool combat = false, bool shield = false)
        {
            string file = shield ? "shield" : ItemDefinition.IsRingSlot(slot) ? "ring" : slot != EquipmentSlot.Tool ? slot.ToString().ToLowerInvariant()
                : combat ? "weapon" : "tool_" + (skill == "leatherworking" ? "weaving" : skill);
            return Load("Chalk/" + file) ?? (shield ? Shield : For(slot, combat));
        }

        private static Texture2D Load(string file)
        {
            if (Cache.TryGetValue(file, out var texture) && texture != null) return texture;
            texture = Resources.Load<Texture2D>("Pachari/EquipmentSlots/" + file);
            return texture != null ? Cache[file] = texture : null;
        }
    }
}
