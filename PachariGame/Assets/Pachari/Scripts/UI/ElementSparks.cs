using System;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>A mage's spell lands: a few small squares fly off the enemy in the two colors of the element.</summary>
    internal sealed class ElementSparks
    {
        private const int Squares = 15, PerHit = 5;
        private const float Seconds = .6f;
        private const long FrameMs = 33;

        private sealed class Square { public VisualElement Box; public Vector2 Way; public float Born = -1; }

        private readonly VisualElement layer;
        private Square[] squares;
        private IVisualElementScheduledItem timer;
        private readonly System.Random dice = new(11);
        private int next;

        public ElementSparks(VisualElement layer) => this.layer = layer;

        // Only a mage needs them.
        private void Make()
        {
            squares = new Square[Squares];
            for (int i = 0; i < Squares; i++)
            {
                var box = new VisualElement { pickingMode = PickingMode.Ignore };
                box.AddToClassList("move-fx__puff");
                box.style.display = DisplayStyle.None;
                box.style.rotate = new Rotate(45);
                layer.Add(box);
                squares[i] = new Square { Box = box };
            }
            timer = layer.schedule.Execute(Frame).Every(FrameMs);
            timer.Pause();
        }

        public void Fly(CombatDamageType element)
        {
            if (squares == null) Make();
            var (first, second) = DamageColours.Of(element);
            for (int i = 0; i < PerHit; i++)
            {
                var square = squares[next];
                next = (next + 1) % Squares;
                float size = 6 + dice.Next(8), turn = (float)(dice.NextDouble() * Math.PI * 2);
                square.Box.style.width = square.Box.style.height = size;
                square.Box.style.backgroundColor = i % 2 == 0 ? first : second;
                square.Way = new Vector2(Mathf.Cos(turn) * (5 + dice.Next(7)), Mathf.Sin(turn) * (7 + dice.Next(9)) - 5);
                square.Born = Time.realtimeSinceStartup;
                Place(square, 0);
                square.Box.style.display = DisplayStyle.Flex;
            }
            timer.Resume();
        }

        private void Frame()
        {
            bool any = false;
            foreach (var square in squares)
            {
                if (square.Born < 0) continue;
                float part = (Time.realtimeSinceStartup - square.Born) / Seconds;
                if (part >= 1) { square.Born = -1; square.Box.style.display = DisplayStyle.None; continue; }
                any = true;
                Place(square, part);
            }
            if (!any) timer.Pause();
        }

        // From the middle of the enemy, quick at first and then falling a little.
        private static void Place(Square square, float part)
        {
            float far = 1 - (1 - part) * (1 - part);
            square.Box.style.left = Length.Percent(74 + square.Way.x * far);
            square.Box.style.top = Length.Percent(52 + square.Way.y * far + 7 * part * part);
            square.Box.style.opacity = 1 - part * part;
        }
    }
}
