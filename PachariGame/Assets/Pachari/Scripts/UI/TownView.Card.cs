using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>The card of a building beside the picture: its words, its place and what it keeps clear of.</summary>
    public partial class TownView
    {
        private const float CardGap = 12f;
        /// <summary>The part of the picture from the highest roof with its name to the road below the lowest house.</summary>
        private const float BuildingsHeight = 0.75f;

        /// <summary>Width the rebuild panel covers on one side, so the card stays clear of it.</summary>
        private float reserved;
        private bool reservedLeft;
        public void SetReserved(float width, bool onLeft)
        {
            reserved = Mathf.Max(0f, width);
            reservedLeft = onLeft;
            RefreshInfo();
        }

        /// <summary>The building stands in the right part of the picture, so its panel belongs on the left. A wide panel covers more than the free side has.</summary>
        public bool IsOnRight(string id, bool widePanel = false) => buildings.TryGetValue(id ?? "", out var element)
            && element.Entry.Get(LevelOf(id)) is { } entry && (entry.X + entry.Width / 2f) / size.x > (widePanel ? 0.5f : 0.58f);

        /// <summary>The building the card shows: the one under the pointer, else the selected one.</summary>
        private string CardId => hoveredId ?? (reserved > 0f ? null : SelectedId);

        private void RefreshInfo()
        {
            if (CardId == TownBoard.Id)
            {
                ShowBoardInfo();
                return;
            }
            var building = TownCatalog.Find(CardId);
            // With no building drawn at all the card explains why; otherwise it shows only for a building.
            bool noArt = buildings.Count == 0;
            SetDisplay(info, building != null || noArt);
            SetDisplay(infoHint, building == null);
            SetDisplay(infoBody, building != null);
            if (building == null)
            {
                if (infoHint != null) infoHint.text = "The town's buildings are not drawn yet.";
                return;
            }

            int level = LevelOf(building.Id);
            bool unknown = IsUnknown(building.Id);
            string waits = waiting.TryGetValue(building.Id, out string words) ? words : "";
            if (infoName != null)
            {
                infoName.text = unknown ? Unknown : building.Name;
                infoName.EnableInClassList("town-unknown", unknown);
            }
            SetDisplay(infoDescription, !unknown);
            SetDisplay(infoLevel?.parent, !unknown);
            SetDisplay(infoNext, !unknown);
            SetDisplay(infoState, true);
            SetDisplay(infoBonus, !unknown);
            infoWaits.text = waits;
            SetDisplay(infoWaits, waits.Length > 0);
            if (infoDescription != null) infoDescription.text = building.Description;
            infoQuest.text = questMarks.TryGetValue(building.Id, out var quest) ? quest.words : "";
            SetDisplay(infoQuest, infoQuest.text.Length > 0);
            if (infoLevel != null) infoLevel.text = $"Level {level} / {TownCatalog.MaxLevel}";
            if (infoPips != null)
                for (int i = 0; i < infoPips.childCount; i++)
                    infoPips[i].EnableInClassList("town-info__pip--filled", i < level);
            if (infoState != null)
            {
                infoState.text = TownCatalog.StateText(unknown ? null : building, level);
                infoState.EnableInClassList("town-info__state--destroyed", level == 0);
            }
            if (infoNext != null)
                infoNext.text = level >= TownCatalog.MaxLevel
                    ? "Fully upgraded"
                    : $"Next: {TownCatalog.LevelName(level + 1)} (level {level + 1})";
            if (infoBonus != null)
                infoBonus.text = "Now: " + TownBonuses.Describe(building.Id, level)
                    + (level >= TownCatalog.MaxLevel ? "" : "\nNext level: " + TownBonuses.Describe(building.Id, level + 1));
            PlaceCard();
        }

        private void ShowBoardInfo()
        {
            SetDisplay(info, true);
            SetDisplay(infoHint, false);
            SetDisplay(infoBody, true);
            foreach (var part in new[] { infoQuest, infoLevel?.parent, infoState, infoBonus, infoWaits }) SetDisplay(part, false);
            SetDisplay(infoDescription, true);
            SetDisplay(infoNext, true);
            infoName?.RemoveFromClassList("town-unknown");
            if (infoName != null) infoName.text = TownBoard.Title;
            if (infoDescription != null) infoDescription.text = $"{Contracts.HunterName}, the monster hunter, puts up his jobs here.";
            if (infoNext != null) infoNext.text = boardNote;
            PlaceCard();
        }

        /// <summary>
        /// Puts the card beside its building: to the right if it fits, else to the left, level with the
        /// building's middle, and always inside the town area.
        /// </summary>
        private void PlaceCard()
        {
            if (info == null || body == null || info.style.display == DisplayStyle.None) return;
            string id = CardId;
            var over = id == TownBoard.Id ? board : id != null && buildings.TryGetValue(id, out var element) && element.Shown ? element : (VisualElement)null;
            if (over == null) return;

            Rect area = body.layout;
            float from = CardGap + (reservedLeft ? reserved : 0f), to = area.width - CardGap - (reservedLeft ? 0f : reserved);
            Rect building = body.WorldToLocal(over.worldBound);
            if (over == board)
            {
                // Its name lies under it, and the card must not lie on that.
                var name = body.WorldToLocal(tags[TownBoard.Id].worldBound);
                building = Rect.MinMaxRect(Mathf.Min(building.xMin, name.xMin), building.yMin, Mathf.Max(building.xMax, name.xMax), Mathf.Max(building.yMax, name.yMax));
            }
            float w = info.layout.width, h = info.layout.height;
            if (float.IsNaN(w) || w <= 0) w = info.resolvedStyle.width;
            if (float.IsNaN(h) || h < 0) h = 0;
            if (float.IsNaN(area.width) || float.IsNaN(building.x) || float.IsNaN(w)) return;

            float x = building.xMax + CardGap;
            if (x + w > to) x = building.xMin - CardGap - w;
            x = Mathf.Clamp(x, from, Mathf.Max(from, to - w));
            float y = Mathf.Clamp(building.center.y - h / 2f, 0f, Mathf.Max(0f, area.height - h));

            // Moving the card fires its geometry event again; only move it when it is really somewhere else.
            if (Mathf.Abs(info.resolvedStyle.left - x) > 0.5f) info.style.left = x;
            if (Mathf.Abs(info.resolvedStyle.top - y) > 0.5f) info.style.top = y;
        }

        /// <summary>
        /// Fills the host with the picture, keeping its aspect: the picture is scaled to cover the
        /// whole area and the overflow (forest at the edges) is cropped. Vertically most is cropped
        /// from the bottom, as the roofs stand near the top edge. The buildings
        /// and outlines sit at percentages of the stage, so they scale with it. Point filtering
        /// keeps the texels crisp at any size, as on the camp screen.
        /// </summary>
        private void Arrange()
        {
            float w = host.resolvedStyle.width, h = host.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;

            // On a small or a very wide part of the screen the welcome panel is only its title, or it would lie over the chapel.
            root.EnableInClassList("town--small", w < SmallWidth || h < w * 0.45f);
            // On a very wide screen covering it would cut into the buildings, so there it stops at their height.
            float scale = Mathf.Min(CampView.CoverScale(w, h, size.x, size.y), h / (size.y * BuildingsHeight));
            float sw = size.x * scale, sh = size.y * scale;
            stage.style.width = sw;
            stage.style.height = sh;
            if (sw < SmallPicture != isSmallPicture)
            {
                isSmallPicture = !isSmallPicture;
                foreach (string id in tags.Keys) NameTag(id);
            }
            // The host centres the stage (half the crop off each edge). The roofs stand closer to the picture's edge than the lowest walls, so only a fifth comes off the top.
            float shiftY = Mathf.Max(0f, sh - h) * 0.3f;
            stage.style.translate = new Translate(0, shiftY);
            float newTop = (Mathf.Max(0f, sh - h) / 2f - shiftY) / sh, newRoom = 34f / sh;
            if (Mathf.Abs(newTop - visibleTop) > 0.001f || Mathf.Abs(newRoom - tagRoom) > 0.001f)
            {
                visibleTop = newTop;
                tagRoom = newRoom;
                foreach (var element in buildings.Values) PlaceTag(element);
            }
            KeepApart();
            PlaceCard();
        }
    }
}
