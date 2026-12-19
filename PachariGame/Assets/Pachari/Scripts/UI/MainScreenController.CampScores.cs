using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The camp scoreboard: a button on the camp screen and a small window with this week's numbers and titles.</summary>
    public partial class MainScreenController
    {
        private Button campScoresButton;
        private VisualElement campScoresModal, campScoresTable;
        private Label campScoresNote, campScoresReset;
        private CampScores boundScores;
        private bool campScoresDirty;
        private float campScoresTimer;

        private void SetupCampScores(VisualElement root)
        {
            campScoresButton?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            campScoresModal?.RemoveFromHierarchy();
            campScoresButton = new Button(() => ShowCampScores(true)) { name = "camp-scores-button", text = "Scoreboard" };
            campScoresButton.tooltip = "Who gathered, crafted, farmed and fought the most in this camp this week";
            campScoresButton.AddToClassList("button");
            campScoresButton.AddToClassList("camp__button");
            var host = root.Q("camp-host");
            host?.parent.Insert(host.parent.IndexOf(host), campScoresButton);

            campScoresModal = ScoreBox("modal camp-scores");
            campScoresModal.name = "camp-scores-modal";
            campScoresModal.RegisterCallback<ClickEvent>(e => { if (e.target == campScoresModal) ShowCampScores(false); });
            var panel = ScoreBox("modal__panel camp-scores__panel");
            var head = ScoreBox("camp-scores__head");
            head.Add(ScoreText("camp-scores__title", "Camp scoreboard"));
            head.Add(campScoresReset = ScoreText("camp-scores__reset", ""));
            var close = new Button(() => ShowCampScores(false)) { name = "camp-scores-close", text = "×" };
            close.AddToClassList("button");
            close.AddToClassList("camp-scores__close");
            head.Add(close);
            panel.Add(head);
            panel.Add(campScoresNote = ScoreText("camp-scores__note", ""));
            panel.Add(campScoresTable = ScoreBox("camp-scores__table"));
            campScoresModal.Add(panel);
            SetDisplay(campScoresModal, false);
            (root.Q("root") ?? root).Add(campScoresModal);
        }

        private static VisualElement ScoreBox(string styles)
        {
            var box = new VisualElement();
            foreach (string style in styles.Split(' ')) box.AddToClassList(style);
            return box;
        }

        private static Label ScoreText(string styles, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false }; // names come from other players
            foreach (string style in styles.Split(' ')) label.AddToClassList(style);
            return label;
        }

        private void BindCampScores(GameSession session)
        {
            UnbindCampScores();
            boundScores = session.Scores;
            boundScores.Changed += OnCampScoresChanged;
            boundScores.Heard += OnCampScoresChanged;
        }

        private void UnbindCampScores()
        {
            if (boundScores == null) return;
            boundScores.Changed -= OnCampScoresChanged;
            boundScores.Heard -= OnCampScoresChanged;
            boundScores = null;
            ShowCampScores(false);
        }

        private void OnCampScoresChanged() => campScoresDirty = true;

        private bool IsCampScoresOpen => campScoresModal != null && campScoresModal.style.display == DisplayStyle.Flex;

        private void ShowCampScores(bool open)
        {
            if (campScoresModal == null) return;
            if (open)
            {
                if (boundScores == null) return;
                RefreshCampScores();
                campScoresModal.BringToFront();
            }
            SetDisplay(campScoresModal, open);
        }

        // Redrawn at most once a second, and only while it is open.
        private void TickCampScores(float deltaSeconds)
        {
            if (!IsCampScoresOpen) return;
            campScoresTimer -= deltaSeconds;
            if (!campScoresDirty || campScoresTimer > 0f) return;
            RefreshCampScores();
        }

        private void RefreshCampScores()
        {
            campScoresDirty = false;
            campScoresTimer = 1f;
            if (boundScores == null) return;
            campScoresReset.text = $"New scoreboard in {FormatDuration(CampScores.UntilNext(DateTime.UtcNow))}";
            campScoresNote.text = boundScores.InCamp
                ? "What everyone did in this camp since Monday. It is only for fun and gives nothing."
                : $"Counts while {CampGoals.MinimumPlayers} or more players are in the camp. It is only for fun and gives nothing.";
            var lines = boundScores.Lines();
            campScoresTable.Clear();
            var titles = Row("camp-scores__row camp-scores__row--head", "Player");
            for (int i = 0; i < CampScores.GroupCount; i++) titles.Add(ScoreText("camp-scores__number", CampScores.Groups[i]));
            foreach (var line in lines)
            {
                var row = Row("camp-scores__row" + (line.IsLocal ? " camp-scores__row--own" : "") + (line.IsHere ? "" : " camp-scores__row--away"),
                    line.Name + (line.IsLocal ? " (you)" : line.IsHere ? "" : " (left)"), TitlesOf(lines, line));
                for (int i = 0; i < CampScores.GroupCount; i++)
                {
                    var number = ScoreText("camp-scores__number", line.Done[i].ToString("N0"));
                    number.EnableInClassList("camp-scores__number--first", CampScores.IsFirst(lines, line, i));
                    row.Add(number);
                }
            }

            VisualElement Row(string styles, string name, string title = null)
            {
                var row = ScoreBox(styles);
                var player = ScoreBox("camp-scores__player");
                player.Add(ScoreText("camp-scores__name", name));
                if (!string.IsNullOrEmpty(title)) player.Add(ScoreText("camp-scores__titles", title));
                row.Add(player);
                campScoresTable.Add(row);
                return row;
            }
        }

        private static string TitlesOf(List<CampScoreLine> lines, CampScoreLine line) =>
            string.Join(", ", Enumerable.Range(0, CampScores.GroupCount).Where(i => CampScores.IsFirst(lines, line, i)).Select(i => CampScores.Titles[i]));
    }
}
