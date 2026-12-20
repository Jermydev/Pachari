using System;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The two special attacks beside a fight: they fill up from the bottom, light up when they are full and flash when they
    /// go off. A click opens the page where they are chosen. The normal fight, the raids and the tower all show this one.
    /// </summary>
    public sealed class SpecialBar
    {
        private const long FlashMs = 260;

        private sealed class Slot
        {
            public Button Root;
            public Image Picture;
            public VisualElement Shade;
            public SpecialAttack Attack;
            public int Percent = -1;
            public IVisualElementScheduledItem FlashEnd;
        }

        private readonly Slot[] slots = new Slot[SpecialAttacks.Slots];
        public VisualElement Root { get; } = new() { name = "special-bar" };

        public SpecialBar(Action open)
        {
            Root.AddToClassList("special-bar");
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i] = new Slot { Root = new Button(open) { name = "special-slot-" + (i + 1) } };
                slot.Root.AddToClassList("special-slot");
                slot.Picture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                slot.Picture.AddToClassList("special-slot__picture");
                slot.Shade = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.Shade.AddToClassList("special-slot__shade");
                slot.Root.Add(slot.Picture);
                slot.Root.Add(slot.Shade);
                slot.FlashEnd = slot.Root.schedule.Execute(() => slot.Root.RemoveFromClassList("special-slot--flash"));
                slot.FlashEnd.Pause();
                Root.Add(slot.Root);
                Dress(slot, null, true);
            }
        }

        private static Texture2D Lock => Resources.Load<Texture2D>("Pachari/EquipmentSlots/weapon");

        private static void Dress(Slot slot, SpecialAttack attack, bool force = false)
        {
            if (slot.Attack == attack && !force) return;
            slot.Attack = attack;
            slot.Percent = -1;
            slot.Picture.image = attack != null ? Resources.Load<Texture2D>(attack.Picture) : Lock;
            slot.Root.EnableInClassList("special-slot--empty", attack == null);
            slot.Root.tooltip = attack == null ? "An empty place for a special attack. Click to choose one." : $"{attack.Name}. {attack.Text} It goes off by itself, about every {attack.ChargeSeconds} seconds.";
        }

        /// <summary>Called while the fight is on screen. Nothing is touched while nothing changes.</summary>
        public void Show((SpecialAttack first, SpecialAttack second) pair, Func<SpecialAttack, double> charge)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                Dress(slot, i == 0 ? pair.first : pair.second);
                int percent = slot.Attack == null ? 0 : Mathf.Clamp((int)(charge(slot.Attack) * 100), 0, 100);
                if (percent == slot.Percent) continue;
                slot.Percent = percent;
                slot.Shade.style.height = Length.Percent(100 - percent);
                slot.Root.EnableInClassList("special-slot--full", percent >= 100);
            }
        }

        public void Flash(SpecialAttack attack)
        {
            foreach (var slot in slots)
            {
                if (slot.Attack != attack || attack == null) continue;
                slot.Root.AddToClassList("special-slot--flash");
                slot.FlashEnd.ExecuteLater(FlashMs);
            }
        }
    }
}
