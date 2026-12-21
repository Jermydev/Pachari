using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Small answers of the screen to what happened: things that pop, bars that light up when they are full, a warm
    /// burst with the new level. The looks and times are in Lively.uss and need "Screen effects" on (class "feel").
    /// Only a few at a time, nothing takes clicks, and nothing runs while nothing happens: every one is a class that is
    /// put on, taken off a moment later, and fades by a USS transition.
    /// </summary>
    public sealed class LivelyTouches
    {
        public const int MostPulses = 6;
        private const long PulseMs = 70, BurstGrowMs = 20, BurstFadeMs = 260, BurstGoneMs = 400;

        private sealed class Pulse
        {
            public VisualElement Target;
            public string Class;
            public IVisualElementScheduledItem End;
        }

        private readonly VisualElement root, burst;
        private readonly Label burstLevel;
        private readonly List<Pulse> pulses = new();
        private readonly IVisualElementScheduledItem burstGrow, burstFade, burstGone;

        public LivelyTouches(VisualElement root)
        {
            this.root = root;
            burst = new VisualElement { name = "level-burst", pickingMode = PickingMode.Ignore };
            burst.AddToClassList("level-burst");
            burst.style.display = DisplayStyle.None;
            burstLevel = new Label { pickingMode = PickingMode.Ignore };
            burstLevel.AddToClassList("level-burst__level");
            burst.Add(burstLevel);
            root.Add(burst);
            burstGrow = Timer(() => burst.AddToClassList("level-burst--grown"));
            burstFade = Timer(() => burst.AddToClassList("level-burst--gone"));
            burstGone = Timer(() => burst.style.display = DisplayStyle.None);
        }

        private IVisualElementScheduledItem Timer(Action action)
        {
            var timer = root.schedule.Execute(action);
            timer.Pause();
            return timer;
        }

        /// <summary>Whether an element is on the screen the player sees now.</summary>
        public static bool IsShown(VisualElement element)
        {
            if (element?.panel == null) return false;
            for (; element != null; element = element.parent) if (element.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>Something arrived here: it jumps up in size and settles.</summary>
        public void Pop(VisualElement target) => Touch(target, "lively-pop");

        /// <summary>This bar just got full: its whole length lights up and fades.</summary>
        public void Glow(VisualElement bar) => Touch(bar, "lively-glow");

        private void Touch(VisualElement target, string className)
        {
            if (!GameSettingsOn || !IsShown(target)) return;
            Pulse free = null;
            foreach (var pulse in pulses)
            {
                if (pulse.Target == target && pulse.Class == className) return; // already at it
                if (pulse.Target == null) free = pulse;
            }
            if (free == null)
            {
                if (pulses.Count >= MostPulses) return;
                free = new Pulse();
                var made = free;
                free.End = Timer(() =>
                {
                    made.Target?.RemoveFromClassList(made.Class);
                    made.Target = null; // a card that is gone can be forgotten
                });
                pulses.Add(free);
            }
            free.Target = target;
            free.Class = className;
            target.AddToClassList(className);
            free.End.ExecuteLater(PulseMs);
        }

        private static bool GameSettingsOn => Game.GameSettings.ScreenEffects;

        /// <summary>A new level: a warm disc with the number over the place where the level stands.</summary>
        public void LevelUp(VisualElement over, int level)
        {
            if (!GameSettingsOn || !IsShown(over)) return;
            burstLevel.text = level.ToString();
            burst.RemoveFromClassList("level-burst--grown");
            burst.RemoveFromClassList("level-burst--gone");
            var centre = root.WorldToLocal(over.worldBound.center);
            burst.style.left = centre.x;
            burst.style.top = centre.y;
            burst.style.display = DisplayStyle.Flex;
            burst.BringToFront();
            burstGrow.ExecuteLater(BurstGrowMs);
            burstFade.ExecuteLater(BurstFadeMs);
            burstGone.ExecuteLater(BurstGoneMs);
        }
    }

    /// <summary>A number that runs to its new value in a moment instead of jumping there. Rests when it has arrived.</summary>
    public sealed class CountUp
    {
        public const float Seconds = .3f;
        private const long StepMs = 33;
        private readonly VisualElement host;
        private readonly Action<long> show;
        private readonly float seconds;
        private readonly IVisualElementScheduledItem timer;
        private long from, to, shown;
        private float started;
        private bool known;

        /// <param name="seconds">How long it runs. A reward may take longer than the purse in the top bar.</param>
        public CountUp(VisualElement host, Action<long> show, float seconds = Seconds)
        {
            this.seconds = seconds;
            this.host = host;
            this.show = show;
            timer = host.schedule.Execute(Step).Every(StepMs);
            timer.Pause();
        }

        /// <summary>Forgets the old value, so the next one is simply shown (another profile was opened).</summary>
        public void Reset() { known = false; timer.Pause(); }

        public void Set(long value, bool move)
        {
            if (known && value == to) return;
            bool run = known && move && host.panel != null;
            known = true;
            from = shown;
            to = value;
            started = Time.unscaledTime;
            if (run) { timer.Resume(); return; }
            timer.Pause();
            show(shown = value);
        }

        private void Step()
        {
            float part = (Time.unscaledTime - started) / seconds;
            shown = Between(from, to, part);
            show(shown);
            if (part >= 1f) timer.Pause();
        }

        /// <summary>Fast at first and slower at the end, and exactly the new value when the time is up.</summary>
        public static long Between(long from, long to, float part)
        {
            if (part >= 1f) return to;
            if (part <= 0f) return from;
            double rest = 1.0 - part;
            return from + (long)((to - (double)from) * (1.0 - rest * rest));
        }
    }
}
