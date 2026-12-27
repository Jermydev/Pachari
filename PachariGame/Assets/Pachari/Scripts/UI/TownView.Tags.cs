using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The name tags of the buildings: what stands on them, and how they keep out of each other's way.</summary>
    public partial class TownView
    {
        /// <summary>A building's name, with a small mark on its corner when the next level can be paid for. The mouse on it does the same as on the building.</summary>
        private sealed class Tag : VisualElement
        {
            private readonly Label words;
            /// <summary>It stands under the thing, not over it: the notice board has the fire behind it.</summary>
            public bool IsBelow { get; private set; }
            private readonly QuestBadge quest = new();
            private readonly VisualElement mark = new() { pickingMode = PickingMode.Ignore };

            public readonly string Id;

            public Tag(string id, string text)
            {
                Id = id;
                name = "town-tag-" + id;
                AddToClassList("town-tag");
                Add(quest);
                Add(words = new Label(text) { pickingMode = PickingMode.Ignore });
                words.AddToClassList("town-tag__name");
                mark.AddToClassList("better-mark");
                Marked = false;
                Add(mark);
            }

            public void PutBelow()
            {
                IsBelow = true;
                AddToClassList("town-tag--below");
            }

            public string Text { set => words.text = value; }
            /// <summary>The middle of the building's roof, in parts of the picture: the tag stands over it.</summary>
            public Vector2 At;

            public QuestMark Quest { set { quest.Mark = value; EnableInClassList("town-tag--asks", value == QuestMark.Waiting); } }
            public bool Marked { set => mark.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; }
        }
        /// <summary>Puts a building's sprite and click mask for its current level in place.</summary>
        private void ShowLevel(BuildingElement element)
        {
            int level = LevelOf(element.Id);
            var entry = element.Entry.Get(level);
            string spriteName = TownLayout.SpriteName(element.Id, level);
            var sprite = entry != null ? art.Find(spriteName) : null;
            if ((entry == null || sprite == null) && reportedMissing.Add(spriteName))
                Debug.LogWarning($"Town art is missing {spriteName}: run Pachari/Take Town Pictures, then Pachari/Update Main Screen Scene.");
            element.Show(sprite, entry, size);
            NameTag(element.Id);
            PlaceTag(element);
        }

        // "Chapel · level 3", and "Chapel · 3" where the picture is small: on a phone the long words would lie on each other.
        private void NameTag(string id)
        {
            if (!tags.TryGetValue(id, out var tag)) return;
            if (id == TownBoard.Id)
            {
                tag.Text = isSmallPicture ? "Board" : boardTag.Length == 0 ? TownBoard.Title : $"{TownBoard.Title}  ·  <size=82%>{boardTag}</size>"; // one line, or it reaches the name of the market; on a phone there is no room for more
                return;
            }
            int level = LevelOf(id);
            bool unknown = IsUnknown(id);
            tag.EnableInClassList("town-tag--unknown", unknown);
            tag.Text = unknown ? Unknown : (TownCatalog.Find(id)?.Name ?? id) + (level == 0 ? "" : isSmallPicture ? $" · {level}" : $" · level {level}");
        }

        /// <summary>Puts a building's name tag over its roof, in the middle of the building itself (its mask), not of its picture's box.</summary>
        private void PlaceTag(BuildingElement element)
        {
            if (!tags.TryGetValue(element.Id, out var tag)) return;
            var entry = element.Entry.Get(LevelOf(element.Id));
            if (!element.Shown || entry == null)
            {
                tag.style.display = DisplayStyle.None;
                return;
            }
            var body = element.BodyAt;
            // A roof in the cropped-off top still gets its tag, just at the top of what is shown.
            tag.At = new Vector2(body.center.x, Mathf.Max(body.yMin, visibleTop + tagRoom));
            tag.style.left = Length.Percent(tag.At.x * 100f);
            tag.style.top = Length.Percent(tag.At.y * 100f);
            tag.style.display = DisplayStyle.Flex;
            KeepApart();
        }

        /// <summary>
        /// Every tag stands in the middle over its roof. Where the picture is cropped at its sides it moves in, so that its name and marks can always be
        /// seen, and where two long ones would meet (a small window, a quest on both) they make room for each other.
        /// </summary>
        private void KeepApart()
        {
            float picture = stage.layout.width, high = stage.layout.height, area = host.layout.width;
            if (!(picture > 0f) || !(area > 0f)) return;
            const float edge = 7f, gap = 4f, fromTheBox = 8f, aLittle = 24f; // a mark reaches a little over the tag
            float cropped = Mathf.Max(0f, picture - area) / 2f;
            var placed = new List<(Tag tag, Rect at)>();
            foreach (var tag in tags.Values)
                if (tag.layout.width > 0f && tag.style.display != DisplayStyle.None)
                    placed.Add((tag, new Rect(tag.At.x * picture - tag.layout.width / 2f, tag.At.y * high + (tag.IsBelow ? 4f : -4f - tag.layout.height), tag.layout.width, tag.layout.height)));
            // The box at the top grows with larger letters and with a friend's name in it: a sign that would touch it moves down. At the normal size only
            // one that really touches, so nothing in the player's own town moves.
            float boxRight = 0f, boxBottom = 0f, near = GameSettings.TextPercent > 100 ? fromTheBox : 0f;
            if (!isSmallPicture && box != null && box.resolvedStyle.display != DisplayStyle.None && box.layout.height > 0f)
            {
                var corner = stage.WorldToLocal(box.worldBound.max);
                (boxRight, boxBottom) = (corner.x, corner.y);
            }
            // A few rounds: what makes room for one may come too near to the next, and at the edge only one of two can move.
            for (int round = 0; round < 8; round++)
            {
                bool moved = false;
                for (int i = 0; i < placed.Count; i++)
                    for (int k = i + 1; k < placed.Count; k++)
                    {
                        var (a, b) = (placed[i].at, placed[k].at);
                        if (a.yMin >= b.yMax + gap || b.yMin >= a.yMax + gap) continue;
                        // The board's name hangs on the road, right over the market's: that one moves down onto its roof, so both stay under and over what they name.
                        if (placed[i].tag.IsBelow != placed[k].tag.IsBelow && a.xMin < b.xMax + gap && b.xMin < a.xMax + gap)
                        {
                            bool isFirst = placed[i].tag.IsBelow;
                            var (sign, other) = isFirst ? (a, b) : (b, a);
                            if (other.center.y > sign.center.y)
                            {
                                other.y = sign.yMax + gap;
                                int at = isFirst ? k : i;
                                placed[at] = (placed[at].tag, other);
                                moved = true;
                                continue;
                            }
                        }
                        bool aFirst = a.center.x < b.center.x;
                        float close = (aFirst ? a.xMax - b.xMin : b.xMax - a.xMin) + gap;
                        if (close <= 0.5f) continue;
                        a.x += aFirst ? -close / 2f : close / 2f;
                        b.x += aFirst ? close / 2f : -close / 2f;
                        (placed[i], placed[k]) = ((placed[i].tag, a), (placed[k].tag, b));
                        moved = true;
                    }
                for (int i = 0; i < placed.Count; i++)
                {
                    var at = placed[i].at;
                    at.x = Mathf.Clamp(at.x, cropped + edge, Mathf.Max(cropped + edge, picture - cropped - edge - at.width));
                    if (at.x < boxRight + near && at.y < boxBottom + near)
                    {
                        float aside = boxRight + near - at.x;
                        if (aside <= aLittle) at.x += aside; // only its end reaches under the box: next to it the name covers nothing of the roof
                        else at.y = boxBottom + fromTheBox;
                        moved = true;
                    }
                    placed[i] = (placed[i].tag, at);
                }
                if (!moved) break;
            }
            foreach (var (tag, at) in placed)
            {
                tag.style.marginLeft = Mathf.Round(at.x - (tag.At.x * picture - at.width / 2f));
                float down = tag.IsBelow ? 0f : at.y - (tag.At.y * high - 4f - at.height);
                tag.style.marginTop = down > 0.5f ? new StyleLength(Mathf.Ceil(down) - 4f) : StyleKeyword.Null;
            }
            clearing ??= stage.schedule.Execute(KeepEyesClear); // the names get their new places first
            clearing.ExecuteLater(60);
        }
    }
}
