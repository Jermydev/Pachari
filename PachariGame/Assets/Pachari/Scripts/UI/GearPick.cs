using System.Linq;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What the two windows to choose a piece of gear have in common on a computer: what is worn stands large at the left with the button that takes it off, and
    /// the choices stand beside it on shelves, each with what changes. A phone has a list instead (the styles hide this there).
    /// </summary>
    internal sealed class GearPick : VisualElement
    {
        private readonly Image picture = new() { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        private readonly Label itemName = Words("gear-pick__name"), about = Words("gear-pick__about");
        private readonly VisualElement takeOff = new();

        public GearPick()
        {
            AddToClassList("gear-pick__worn");
            picture.AddToClassList("gear-pick__picture");
            foreach (var part in new VisualElement[] { picture, itemName, about, takeOff }) Add(part);
        }

        private static Label Words(string kind)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(kind);
            return label;
        }

        public void Show(ItemDefinition worn, EquipmentSlot slot, Texture2D emptySlot, string numbers, Button takesOff)
        {
            GearPicture.ShowSmall(picture, worn != null ? worn.Icon : emptySlot);
            picture.EnableInClassList("gear-pick__picture--empty", worn == null);
            GearLook.Mark(this, worn);
            itemName.text = worn != null ? worn.DisplayName : slot == EquipmentSlot.Potion ? "No potion" : slot == EquipmentSlot.Ammo ? "No arrows or bolts" : slot == EquipmentSlot.Bait ? "No bait" : "You wear nothing here";
            // What it needs is of no use any more once it is worn.
            about.text = worn == null ? "" : string.Join("\n", numbers.Split(" · ").Where(n => !n.Contains(" level ")));
            if (takesOff.parent != takeOff) { takeOff.Clear(); takeOff.Add(takesOff); }
            takeOff.style.display = worn != null || takesOff.enabledSelf ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>"Choose a helmet", for the title of the window.</summary>
        public static string Title(EquipmentSlot slot, bool shield = false) => "Choose " + (shield ? "a shield" : slot switch
        {
            EquipmentSlot.Helmet => "a helmet", EquipmentSlot.Chest => "a chest piece", EquipmentSlot.Legs => "leg armor", EquipmentSlot.Boots => "boots",
            EquipmentSlot.Accessory => "an accessory", EquipmentSlot.Charm => "a charm", EquipmentSlot.Potion => "a potion", EquipmentSlot.Ammo => "arrows or bolts",
            EquipmentSlot.Book => "a spell book", EquipmentSlot.Bait => "bait", _ => ItemDefinition.IsRingSlot(slot) ? "a ring" : "a tool",
        });

        /// <summary>"+3 power, -1 defense" with every number on a line of its own: what is won in green, what is lost in red.</summary>
        public static VisualElement InLines(Label difference)
        {
            var lines = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string part in difference.text.Split('\n').SelectMany(line => line.Split(", ")))
            {
                var line = Words("gear-pick__change");
                line.text = part;
                bool number = part.Length > 1 && char.IsDigit(part[1]);
                line.EnableInClassList("gear-pick__change--won", number && part[0] == '+');
                line.EnableInClassList("gear-pick__change--lost", number && part[0] == '-');
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>What is missing before it can be worn, below its name.</summary>
        public static Label Needs(string text)
        {
            var label = Words("gear-pick__needs");
            label.text = text;
            return label;
        }
    }
}
