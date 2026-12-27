using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class MainScreenController
    {
        private VisualElement relicOverlay;
        private int shownRelicLevel, shownRelicStage = -1;
        private RelicImage headerRelicArt;

        private void ClosePachari()
        {
            relicOverlay?.RemoveFromHierarchy();
            relicOverlay = null;
        }

        private void ShowPachari()
        {
            if (playerSkills == null || database == null) return;
            CloseRecords();
            ClosePachari();
            var shade = relicOverlay = new VisualElement { name = "relic-overlay", focusable = true };
            shade.AddToClassList("modal");
            shade.style.display = DisplayStyle.Flex;
            var panel = new ScrollView(ScrollViewMode.Vertical);
            panel.AddToClassList("modal__panel");
            panel.style.width = 460;
            panel.style.maxWidth = Length.Percent(94);
            panel.style.maxHeight = Length.Percent(88);
            shade.Add(panel);
            Color amber = new Color32(255, 198, 104, 255);
            var cream = new Color32(242, 230, 209, 255);
            var muted = new Color32(181, 179, 168, 255);
            void Line(string text, int size, Color color)
            {
                var line = new Label(text);
                line.style.fontSize = GameSettings.TextSize(size);
                line.style.color = color;
                line.style.whiteSpace = WhiteSpace.Normal;
                line.style.unityTextAlign = TextAnchor.MiddleCenter;
                line.style.marginBottom = 7;
                if (size >= 17) line.style.unityFontStyleAndWeight = FontStyle.Bold;
                panel.Add(line);
            }
            int growth = PachariRelic.Growth(playerSkills, database);
            int level = PachariRelic.Level(playerSkills, database);
            int maximum = PachariRelic.MaximumGrowth(database);
            int stage = PachariRelic.Stage(growth, maximum);
            int next = Mathf.Min(level * PachariRelic.Step, maximum);
            bool capped = growth >= maximum;
            Line("P A C H A R I    /    BOUND RELIC", 14, amber);
            var art = new RelicImage();
            art.SetStage(stage);
            art.style.width = art.style.height = 192;
            art.style.flexShrink = 0;
            art.style.alignSelf = Align.Center;
            panel.Add(art);
            Line($"{PachariRelic.Rank(stage)}  ·  Lv {level}", 24, cream);
            Line(level == 1 ? "A sliver of night, waiting for light" : $"+{level - 1}% XP across all skills", 17, amber);
            Line("Every 100 skill levels gained adds 1% XP. Reach 99 in every skill to awaken the Everstar.", 15, muted);
            var track = new VisualElement();
            track.style.height = 9;
            track.style.marginTop = track.style.marginBottom = 10;
            track.style.backgroundColor = (Color)new Color32(54, 49, 43, 255);
            var fill = new VisualElement();
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(capped ? 100 : 100f * (growth % PachariRelic.Step) / Mathf.Max(1, next - (level - 1) * PachariRelic.Step));
            fill.style.backgroundColor = amber;
            track.Add(fill);
            panel.Add(track);
            Line(capped ? $"{growth:N0} levels gained  ·  Fully awakened" : $"{growth:N0} / {next:N0} levels gained", 16, cream);
            if (!capped)
            {
                if (next % PachariRelic.Step == 0) Line($"{next - growth} more for Lv {level + 1}  ·  +{level}% XP", 15, amber);
                int evolution = PachariRelic.NextEvolution(stage, maximum);
                Line($"Next form  ·  {PachariRelic.Rank(stage + 1)} in {evolution - growth:N0} levels", 15, cream);
            }
            Line("Bound to this profile. You always wear it, even after a fall.", 14, muted);
            var skills = new Button(() => { ClosePachari(); ShowRecords("skills"); }) { text = "View skill levels" };
            skills.AddToClassList("button");
            panel.Add(skills);
            var close = new Button(ClosePachari) { text = "Close" };
            close.AddToClassList("button");
            close.style.marginTop = 8;
            panel.Add(close);
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) ClosePachari(); });
            uiRoot.Add(shade);
            shade.Focus();
        }

        private void UpdateRelic()
        {
            int level = PachariRelic.Level(playerSkills, database);
            int stage = PachariRelic.Stage(PachariRelic.Growth(playerSkills, database), PachariRelic.MaximumGrowth(database));
            headerRelicArt?.SetStage(stage);
            if (headerPachari != null) headerPachari.tooltip = $"{PachariRelic.Rank(stage)} · +{level - 1}% skill XP";
            if (shownRelicLevel > 0 && (level > shownRelicLevel || stage > shownRelicStage))
                ShowNotice($"Pachari level {level} · {PachariRelic.Rank(stage)} · +{level - 1}% skill XP");
            shownRelicStage = stage;
            shownRelicLevel = level;
            if (relicOverlay != null) ShowPachari();
        }
    }
}