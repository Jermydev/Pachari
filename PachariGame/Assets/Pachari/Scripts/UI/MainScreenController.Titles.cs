using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Titles and badges: the Titles tab of the records, the message for a new one, and how they show beside names.</summary>
    public partial class MainScreenController
    {
        private void BindTitles(GameSession session)
        {
            session.Titles.Unlocked += OnTitlesUnlocked;
            session.Titles.Changed += OnTitlesChanged;
        }

        private void UnbindTitles()
        {
            currentSession.Titles.Unlocked -= OnTitlesUnlocked;
            currentSession.Titles.Changed -= OnTitlesChanged;
        }

        private void OnTitlesChanged() => RefreshCamp();

        private void OnTitlesUnlocked(IReadOnlyList<Title> titles)
        {
            string names = string.Join(", ", titles.Select(t => t.Name));
            notifications.AddEvent($"New title: {names}. {WearTitleHint}", DateTime.Now);
            ShowContentToast(TitlePicture(titles[0], database), titles.Count == 1 ? "New title" : $"{titles.Count} new titles",
                $"{names}\nClick to wear {(titles.Count == 1 ? "it" : "one")}.", () => ShowRecords("titles"));
        }

        /// <summary>Where titles are put on, for every message that gives one.</summary>
        private const string WearTitleHint = "Wear it under Titles in the More menu.";

        /// <summary>The picture of a title as a badge: an icon the game has already, in a frame.</summary>
        internal static Texture2D TitlePicture(Title title, Pachari.Skills.SkillDatabase database) => PictureOf(title?.Picture, database);

        /// <summary>A picture by its kind and id, as titles and trophies name theirs: "skill:mining", "item:pine_logs".</summary>
        internal static Texture2D PictureOf(string picture, Pachari.Skills.SkillDatabase database)
        {
            if (picture == null || database == null) return null;
            int at = picture.IndexOf(':');
            string id = picture.Substring(at + 1);
            return picture.Substring(0, at) switch
            {
                "skill" => database.Get(id)?.Icon,
                "trophy" => RaidView.TrophyPicture(id),
                "enemy" => database.Dungeons.SelectMany(d => d.Waves).Select(w => w?.Enemy).FirstOrDefault(e => e?.Id == id)?.Icon,
                "pet" => CompanionArt.Icon(CompanionCatalog.ForSkill(id)),
                "journal" => JournalPicture(id),
                _ => database.FindItem(id)?.Icon,
            };
        }

        internal static VisualElement Badge(Title title, Pachari.Skills.SkillDatabase database)
        {
            var frame = new VisualElement { pickingMode = PickingMode.Ignore };
            frame.AddToClassList("title-badge");
            frame.AddToClassList("title-badge--" + title.Group.ToLowerInvariant());
            var picture = new Image { image = TitlePicture(title, database), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("title-badge__picture");
            frame.Add(picture);
            return frame;
        }

        /// <summary>", Master Miner" after a name, or nothing. Campmates send ids; the words come from the game's own list.</summary>
        private string TitleAfterName(ulong playerId)
        {
            if (database == null) return "";
            string shown = null;
            if (campLink != null) foreach (var player in campLink.Players) if (player.Id == playerId) shown = player.Title;
            if (playerId == 0) shown = currentSession?.Titles.Shown;
            return TitleCatalog.For(database).Read(shown).title is { } title ? ", " + title.Name : "";
        }

        private void DrawTitlesPage(ScrollView list, VisualElement controls, Action<string, int, int> progress)
        {
            var titles = currentSession.Titles;
            progress("Titles earned", titles.EarnedCount, titles.All.Count);
            var shown = RecordElement(list.parent, new VisualElement(), "row");
            shown.PlaceBehind(controls); // above the search, so it stays in sight
            shown.AddToClassList("title-shown");
            void DrawShown()
            {
                shown.Clear();
                var body = RecordElement(shown, new VisualElement(), "body");
                RecordLabel(body, currentSession.ProfileName + (titles.Chosen != null ? ", " + titles.Chosen.Name : ""), "name");
                RecordLabel(body, titles.EarnedCount > 0 ? "Press Wear title to put one behind your name. Campmates see it too." : "Earn a title, then press Wear title to put it behind your name.", "note");
                foreach (string id in titles.BadgeIds) shown.Add(Badge(titles.Catalog.Find(id), database));
                if (titles.BadgeIds.Count == 0) RecordLabel(shown, "No badges on", "note");
            }
            DrawShown();

            var ordered = titles.All.OrderByDescending(t => titles.IsEarned(t.Id)).ToList();
            RecordBrowser(controls, list, ordered, t => t.Name, t => titles.IsEarned(t.Id), "Earned", title =>
            {
                bool earned = titles.IsEarned(title.Id);
                var row = RecordElement(list, new VisualElement(), "row");
                if (!earned) row.AddToClassList("records-muted");
                row.Add(Badge(title, database));
                var body = RecordElement(row, new VisualElement(), "body");
                RecordLabel(body, title.Name, "name");
                RecordLabel(body, title.How, "note");
                if (!earned) { RecordLabel(row, "Not yet", "value"); return; }
                var show = RecordButton(row, "", () => { titles.Choose(titles.Chosen == title ? null : title.Id); Redraw(); });
                var badge = RecordButton(row, "", () =>
                {
                    if (!titles.ToggleBadge(title.Id)) ShowNotice($"You can wear {TitleCatalog.MostBadges} badges. Take one off first.", listed: false);
                    Redraw();
                });
                void Update()
                {
                    bool chosen = titles.Chosen == title, worn = titles.HasBadge(title.Id);
                    show.text = chosen ? "Wearing" : "Wear title";
                    show.tooltip = chosen ? "Press to take it off" : "Put this title behind your name";
                    show.EnableInClassList("records-selected", chosen);
                    badge.text = worn ? "Badge on" : "Wear badge";
                    badge.EnableInClassList("records-selected", worn);
                }
                Update();
                row.userData = (Action)Update;
            });

            void Redraw()
            {
                DrawShown();
                foreach (var row in list.Children()) (row.userData as Action)?.Invoke();
            }
        }
    }
}
