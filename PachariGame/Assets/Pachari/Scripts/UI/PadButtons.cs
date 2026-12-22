using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.DualShock;

namespace Pachari.UI
{
    /// <summary>What the controller's buttons do, besides moving and choosing.</summary>
    public enum PadAction { Back, PreviousTab, NextTab, PreviousPage, NextPage, Bank, Search, Settings, Records, Drink }

    /// <summary>
    /// The one list of controller buttons. Each names an action; what the action does is in
    /// MainScreenController.DoPadAction. Those with a keyboard shortcut too go through the same RunShortcut.
    /// </summary>
    public static class PadButtons
    {
        public static readonly (PadAction action, string xbox, string playStation, string does, Func<Gamepad, ButtonControl> button)[] All =
        {
            (PadAction.Back, "B", "Circle", "Back", pad => pad.buttonEast),
            (PadAction.PreviousTab, "LB", "L1", "Tabs", pad => pad.leftShoulder),
            (PadAction.NextTab, "RB", "R1", "Tabs", pad => pad.rightShoulder),
            (PadAction.PreviousPage, "LT", "L2", "Pages", pad => pad.leftTrigger),
            (PadAction.NextPage, "RT", "R2", "Pages", pad => pad.rightTrigger),
            (PadAction.Bank, "X", "Square", "Bank", pad => pad.buttonWest),
            (PadAction.Search, "Y", "Triangle", "Search", pad => pad.buttonNorth),
            (PadAction.Settings, "Menu", "Options", "Settings", pad => pad.startButton),
            (PadAction.Records, "View", "Share", "Records", pad => pad.selectButton),
            (PadAction.Drink, "R3", "R3", "Drink", pad => pad.rightStickButton), // pressing the right stick in; only in a fight
        };

        public static bool IsPlayStation(Gamepad pad) => pad is DualShockGamepad;

        /// <summary>The bar at the bottom of the screen: each button and what it does.</summary>
        public static IEnumerable<(string button, string does)> Hints(bool playStation)
        {
            yield return (playStation ? "Cross" : "A", "Choose");
            for (int i = 0; i < All.Length; i++)
            {
                string does = All[i].does, name = playStation ? All[i].playStation : All[i].xbox;
                if (i + 1 < All.Length && All[i + 1].does == does) // two buttons: there and back
                {
                    i++;
                    name += " " + (playStation ? All[i].playStation : All[i].xbox);
                }
                yield return (name, does);
            }
        }

        /// <summary>The stick, the cross or A is held: a move or press that arrives now is the controller's, not the keyboard's.</summary>
        public static bool IsMoving(Gamepad pad) => pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.1f
            || pad.leftStick.ReadValue().sqrMagnitude > 0.1f || pad.buttonSouth.isPressed);

        /// <summary>The right stick, with a dead zone so a worn stick does not creep.</summary>
        public static Vector2 Scroll(Gamepad pad)
        {
            var stick = pad?.rightStick.ReadValue() ?? Vector2.zero;
            return stick.sqrMagnitude < 0.06f ? Vector2.zero : new Vector2(stick.x, -stick.y);
        }
    }
}
