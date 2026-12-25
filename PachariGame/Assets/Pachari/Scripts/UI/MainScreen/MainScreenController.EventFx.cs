using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What a skill page looks like while a skill surge runs for that skill: a glowing gold frame
    /// that pulses round the page, embers drifting up over the scene, a flash when the surge
    /// starts, and a shining "SKILL SURGE" banner with the bonuses and time left. The surge
    /// skill's row in the skill list pulses too, so it can be spotted from any page.
    /// Nothing here darkens the scene or takes clicks.
    /// </summary>
    public partial class MainScreenController
    {
        private const int EventSparkCount = 32;
        private const int EventTwinkleCount = 10;
        private const float EventTwinkleCycle = 1.6f;

        private VisualElement eventFx, eventFxFrame, eventFxGlow, eventFxFlash;
        private VisualElement eventBanner, eventBannerShine;
        private Label eventBannerBonus, eventBannerTime;
        private VisualElement eventBannerPage, eventBannerBelow, combatStage; // where the banner goes on skill and combat pages
        private readonly VisualElement[] eventSparks = new VisualElement[EventSparkCount];
        private readonly Vector4[] eventSparkState = new Vector4[EventSparkCount]; // x, height, speed, phase
        // Gold stars that pop and fade at random spots, the four corner gems, and the two lights
        // that run along the frame's top and bottom edges.
        private readonly Label[] eventTwinkles = new Label[EventTwinkleCount];
        private readonly Vector2[] eventTwinklePos = new Vector2[EventTwinkleCount];
        private readonly int[] eventTwinkleCycleSeen = new int[EventTwinkleCount];
        private readonly VisualElement[] eventCorners = new VisualElement[4];
        private VisualElement eventRunnerTop, eventRunnerBottom;
        private bool eventFxActive;
        private float eventFxTime;
        private string surgeRowSkillId;

        private void SetupEventFx()
        {
            if (skillDetailHost == null) return;

            eventFx = new VisualElement { name = "event-fx", pickingMode = PickingMode.Ignore };
            eventFx.AddToClassList("event-fx");
            eventFxGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            eventFxGlow.AddToClassList("event-fx__glow");
            eventFxFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            eventFxFrame.AddToClassList("event-fx__frame");
            eventFxFlash = new VisualElement { pickingMode = PickingMode.Ignore };
            eventFxFlash.AddToClassList("event-fx__flash");
            eventFx.Add(eventFxGlow);
            for (int i = 0; i < EventSparkCount; i++)
            {
                var spark = new VisualElement { pickingMode = PickingMode.Ignore };
                spark.AddToClassList("event-fx__spark");
                spark.AddToClassList(i % 5 == 0 ? "event-fx__spark--mint" : "event-fx__spark--gold");
                float size = 4f + (i * 7 % 5);
                spark.style.width = size;
                spark.style.height = size;
                spark.style.left = spark.style.bottom = 0f; // moved by translate: a left or a bottom would lay the page out again every frame
                eventSparks[i] = spark;
                eventSparkState[i] = new Vector4(Random.value, Random.value, 0.07f + Random.value * 0.1f, Random.value * 6.28f);
                eventFx.Add(spark);
            }
            for (int i = 0; i < EventTwinkleCount; i++)
            {
                var star = new Label("✦") { pickingMode = PickingMode.Ignore };
                star.AddToClassList("event-fx__twinkle");
                star.style.fontSize = 14 + (i * 5 % 4) * 4;
                star.style.left = star.style.top = 0f;
                eventTwinkles[i] = star;
                eventTwinkleCycleSeen[i] = -1;
                eventFx.Add(star);
            }
            eventFx.Add(eventFxFrame);
            eventRunnerTop = new VisualElement { pickingMode = PickingMode.Ignore };
            eventRunnerTop.AddToClassList("event-fx__runner");
            eventRunnerTop.AddToClassList("event-fx__runner--top");
            eventRunnerBottom = new VisualElement { pickingMode = PickingMode.Ignore };
            eventRunnerBottom.AddToClassList("event-fx__runner");
            eventRunnerBottom.AddToClassList("event-fx__runner--bottom");
            eventRunnerTop.style.left = eventRunnerBottom.style.left = 0f;
            eventFx.Add(eventRunnerTop);
            eventFx.Add(eventRunnerBottom);
            string[] corners = { "tl", "tr", "bl", "br" };
            for (int i = 0; i < 4; i++)
            {
                var gem = new VisualElement { pickingMode = PickingMode.Ignore };
                gem.AddToClassList("event-fx__corner");
                gem.AddToClassList("event-fx__corner--" + corners[i]);
                eventCorners[i] = gem;
                eventFx.Add(gem);
            }
            eventFx.Add(eventFxFlash);
            eventFx.style.display = DisplayStyle.None;
            skillDetailHost.Add(eventFx);

            // The banner sits in the page's own flow, just above the actions.
            var actionsSection = skillDetailHost.Q("actions-section");
            if (actionsSection?.parent != null)
            {
                eventBanner = new VisualElement { name = "event-banner", pickingMode = PickingMode.Ignore };
                eventBanner.AddToClassList("event-banner");
                eventBannerShine = new VisualElement { pickingMode = PickingMode.Ignore };
                eventBannerShine.AddToClassList("event-banner__shine");
                eventBannerShine.style.left = 0f;
                var title = new Label("✦  SKILL SURGE  ✦") { pickingMode = PickingMode.Ignore };
                title.AddToClassList("event-banner__title");
                eventBannerBonus = new Label { pickingMode = PickingMode.Ignore };
                eventBannerBonus.AddToClassList("event-banner__bonus");
                eventBannerTime = new Label { pickingMode = PickingMode.Ignore };
                eventBannerTime.AddToClassList("event-banner__time");
                eventBanner.Add(eventBannerShine);
                eventBanner.Add(title);
                eventBanner.Add(eventBannerBonus);
                eventBanner.Add(eventBannerTime);
                eventBanner.style.display = DisplayStyle.None;
                eventBannerPage = actionsSection.parent;
                eventBannerBelow = actionsSection;
                combatStage = skillDetailHost.Q("combat-stage");
                eventBannerPage.Insert(eventBannerPage.IndexOf(actionsSection), eventBanner);
            }
        }

        /// <summary>Turns the page effect on or off and fills the banner; called with the surge refresh.</summary>
        private void SetEventFx(bool active, ActiveSkillEvent surge)
        {
            if (eventFx == null) return;
            if (active && !eventFxActive)
            {
                // A gold flash as the surge lights up this page.
                eventFxFlash.RemoveFromClassList("event-fx__flash--fade");
                eventFxFlash.AddToClassList("event-fx__flash--on");
                eventFxFlash.schedule.Execute(() =>
                {
                    eventFxFlash.RemoveFromClassList("event-fx__flash--on");
                    eventFxFlash.AddToClassList("event-fx__flash--fade");
                }).StartingIn(60);
            }
            eventFxActive = active;
            eventFx.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            if (eventBanner != null) eventBanner.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            if (!active || surge == null) return;
            PlaceEventBanner(IsCombatSkill(surge.SkillId));
            int seconds = Mathf.CeilToInt(surge.RemainingSeconds);
            if (eventBannerBonus != null)
                eventBannerBonus.text = $"+{surge.XpBonusPercent}% XP" + surge.SkillId switch
                {
                    "defence" => "", // attacks take their speed from the fighting style, never Defense
                    "farming" => $"   ·   crops grow {surge.GrowthRate:0.0#}x as fast",
                    "melee" or "ranged" or "magic" => $"   ·   +{surge.DamageBonusPercent}% damage   ·   −{surge.SpeedBonusPercent}% attack time",
                    _ => $"   ·   −{surge.SpeedBonusPercent}% action time"
                };
            if (eventBannerTime != null) eventBannerTime.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        /// <summary>Above the actions on a skill's page; across the top of the fight on a combat page.</summary>
        private void PlaceEventBanner(bool combatPage)
        {
            var choice = combatPage ? combatPanel?.ChoicePage : null; // while a fight is chosen it stands above the places
            if (eventBanner == null || combatStage == null || eventBanner.parent == choice
                || choice == null && eventBanner.ClassListContains("event-banner--combat") == combatPage && !eventBanner.ClassListContains("event-banner--choice")) return;
            eventBanner.EnableInClassList("event-banner--combat", combatPage && choice == null);
            eventBanner.EnableInClassList("event-banner--choice", choice != null);
            eventBanner.RemoveFromHierarchy();
            if (choice != null) choice.Insert(0, eventBanner);
            else if (combatPage) combatStage.parent.Insert(combatStage.parent.IndexOf(combatStage) + 1, eventBanner);
            else eventBannerPage.Insert(eventBannerPage.IndexOf(eventBannerBelow), eventBanner);
        }

        /// <summary>Marks the surge skill's row in the skill list (null for none).</summary>
        private void SetSurgeRow(string skillId)
        {
            if (surgeRowSkillId == skillId) return;
            if (surgeRowSkillId != null && rows.TryGetValue(surgeRowSkillId, out var old))
            {
                old.Root.RemoveFromClassList("skill-row--surge");
                old.Root.style.borderTopColor = old.Root.style.borderBottomColor = StyleKeyword.Null;
                old.Root.style.borderLeftColor = old.Root.style.borderRightColor = StyleKeyword.Null;
            }
            surgeRowSkillId = skillId;
            if (skillId != null && rows.TryGetValue(skillId, out var row)) row.Root.AddToClassList("skill-row--surge");
            MarkCombatSurge();
        }

        /// <summary>Every frame: the pulse, the drifting embers and the banner's shine.</summary>
        private void TickEventFx(float deltaSeconds)
        {
            bool rowShown = surgeRowSkillId != null && rows.TryGetValue(surgeRowSkillId, out _);
            if (!eventFxActive && !rowShown) return;
            eventFxTime += deltaSeconds;
            float pulse = 0.5f + 0.5f * Mathf.Sin(eventFxTime * 3.4f);

            if (rowShown)
            {
                var root = rows[surgeRowSkillId].Root;
                // The row was rebuilt (skill list refresh): put the class back.
                if (!root.ClassListContains("skill-row--surge")) root.AddToClassList("skill-row--surge");
                var c = Color.Lerp(new Color(0.84f, 0.73f, 0.44f, 0.55f), new Color(1f, 0.88f, 0.52f, 1f), pulse);
                root.style.borderTopColor = root.style.borderBottomColor = c;
                root.style.borderLeftColor = root.style.borderRightColor = c;
            }
            if (!eventFxActive) return;

            var frame = Color.Lerp(new Color(0.84f, 0.66f, 0.3f, 0.55f), new Color(1f, 0.87f, 0.48f, 1f), pulse);
            eventFxFrame.style.borderTopColor = eventFxFrame.style.borderBottomColor = frame;
            eventFxFrame.style.borderLeftColor = eventFxFrame.style.borderRightColor = frame;
            var glow = new Color(1f, 0.78f, 0.36f, Mathf.Lerp(0.08f, 0.3f, pulse));
            eventFxGlow.style.borderTopColor = eventFxGlow.style.borderBottomColor = glow;
            eventFxGlow.style.borderLeftColor = eventFxGlow.style.borderRightColor = glow;
            if (eventBanner != null)
            {
                var edge = Color.Lerp(new Color(0.6f, 0.47f, 0.22f, 1f), new Color(1f, 0.85f, 0.45f, 1f), pulse);
                eventBanner.style.borderTopColor = eventBanner.style.borderBottomColor = edge;
                eventBanner.style.borderLeftColor = eventBanner.style.borderRightColor = edge;
            }
            if (eventBannerShine != null)
            {
                // A light sweep crosses the banner every 2.4 seconds.
                float sweep = Mathf.Repeat(eventFxTime / 2.4f, 1f);
                float wide = eventBanner.layout.width - eventBanner.resolvedStyle.borderLeftWidth - eventBanner.resolvedStyle.borderRightWidth;
                if (wide > 0f) eventBannerShine.style.translate = new Translate(Mathf.Lerp(-.25f, 1.25f, sweep) * wide, 0f);
            }

            var size = eventFx.contentRect;
            if (float.IsNaN(size.width) || size.width <= 0f) return;

            float gemScale = 0.85f + 0.3f * pulse;
            foreach (var gem in eventCorners) gem.style.scale = new Scale(new Vector3(gemScale, gemScale, 1f));

            // The edge lights: one along the top left to right, one along the bottom right to left.
            float run = Mathf.Repeat(eventFxTime / 3.2f, 1f);
            eventRunnerTop.style.translate = new Translate(Mathf.Lerp(-140f, size.width + 20f, run), 0f);
            eventRunnerBottom.style.translate = new Translate(Mathf.Lerp(size.width + 20f, -140f, run), 0f);

            for (int i = 0; i < EventTwinkleCount; i++)
            {
                // Each star has its own offset in the cycle; at the start of each of its cycles it
                // jumps to a new spot, then grows, glints and fades.
                float local = eventFxTime / EventTwinkleCycle + i / (float)EventTwinkleCount;
                int cycle = Mathf.FloorToInt(local);
                if (cycle != eventTwinkleCycleSeen[i])
                {
                    eventTwinkleCycleSeen[i] = cycle;
                    eventTwinklePos[i] = new Vector2(Random.Range(0.03f, 0.95f), Random.Range(0.04f, 0.92f));
                }
                float phase = local - cycle;
                float life = Mathf.Sin(phase * Mathf.PI);
                var star = eventTwinkles[i];
                star.style.translate = new Translate(eventTwinklePos[i].x * size.width, eventTwinklePos[i].y * size.height);
                star.style.opacity = life;
                star.style.scale = new Scale(new Vector3(0.4f + life, 0.4f + life, 1f));
                star.style.rotate = new Rotate(phase * 90f);
            }
            for (int i = 0; i < EventSparkCount; i++)
            {
                var s = eventSparkState[i];
                s.y += s.z * deltaSeconds;
                if (s.y > 1f) s = new Vector4(Random.value, 0f, 0.07f + Random.value * 0.1f, Random.value * 6.28f);
                eventSparkState[i] = s;
                var spark = eventSparks[i];
                spark.style.translate = new Translate(s.x * size.width + Mathf.Sin(eventFxTime * 1.6f + s.w) * 14f, -s.y * size.height);
                spark.style.opacity = Mathf.Sin(s.y * Mathf.PI) * (0.55f + 0.45f * Mathf.Sin(eventFxTime * 7f + s.w));
            }
        }
    }
}
