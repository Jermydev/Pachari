using System.Collections.Generic;
using Pachari.Game;
using Pachari.Items;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// What is said about a fight, and under it how long the potions and the arrows or bolts last. Beside each time stands the picture of the item that is used next, as in
    /// its slot: the player's own potion or arrow. With none left it is the pale picture of the empty slot. The Combat page, the dungeon cards, the raids and the tower share it.
    /// </summary>
    public sealed class SupplyText : VisualElement
    {
        private readonly Label words = new() { pickingMode = PickingMode.Ignore };
        private readonly VisualElement supplies = new() { pickingMode = PickingMode.Ignore };
        private readonly List<Line> lines = new();

        private sealed class Line
        {
            public readonly VisualElement Root = new();
            public readonly Image Icon = new() { scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            public readonly Label Time = new() { pickingMode = PickingMode.Ignore };
            public ItemDefinition Item;

            public Line()
            {
                Root.AddToClassList("supply");
                Icon.AddToClassList("supply__icon");
                Time.AddToClassList("supply__time");
                Root.Add(Icon);
                Root.Add(Time);
                ItemHover.Mark(Root, () => Item);
            }
        }

        public SupplyText(string classes)
        {
            pickingMode = PickingMode.Ignore;
            foreach (string name in classes.Split(' ')) AddToClassList(name);
            words.AddToClassList("supply-text__words");
            supplies.AddToClassList("supply-text__supplies");
            Add(words);
            Add(supplies);
        }

        /// <summary>This fight takes so little health that nobody needs a potion, so an empty slot is no fault.</summary>
        internal static bool NeedsNoPotions(IReadOnlyList<Supply> lasting)
        {
            if (lasting != null) foreach (var one in lasting) if (one.Name == Supply.Potions && double.IsInfinity(one.Seconds)) return true;
            return false;
        }

        /// <param name="inGroup">In a raid, a dungeon done together or the tower.</param>
        /// <param name="lacksAmmo">The arrows or bolts run out too early: their time stands in the colour of a warning.</param>
        public void Show(string said, IReadOnlyList<Supply> lasting, CombatManager combat, string style, bool inGroup = false, bool lacksAmmo = false)
        {
            if (words.text != said) words.text = said;
            SetDisplay(words, said.Length > 0);
            int count = lasting?.Count ?? 0;
            while (lines.Count < count)
            {
                lines.Add(new Line());
                supplies.Add(lines[^1].Root);
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                SetDisplay(line.Root, i < count);
                line.Item = i < count ? combat.ItemOf(lasting[i], style, inGroup) : null;
                if (i >= count) continue;
                bool isPotion = lasting[i].Name == Supply.Potions;
                var empty = (isPotion ? null : combat.FirstAmmo(style)?.Icon) ?? EquipmentSlotIcons.For(isPotion ? EquipmentSlot.Potion : EquipmentSlot.Ammo, combat: true);
                GearPicture.ShowSmall(line.Icon, line.Item?.Icon ?? empty, line.Item != null);
                line.Icon.EnableInClassList("supply__icon--empty", line.Item == null);
                line.Root.EnableInClassList("supply--lacks", lacksAmmo && !isPotion);
                if (line.Time.text != lasting[i].Line) line.Time.text = lasting[i].Line;
            }
        }
    }
}
