using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The town screen: the town seen from high above at an angle, pre-rendered as pixel art in
    /// Blender (Art/Town/build_town.py). The backdrop is the forest and its paths; every building
    /// is its own sprite on top, one per upgrade level (0 destroyed to 5 grand), so the town shows
    /// each building at the level the profile has rebuilt it to. Hovering a building outlines it and
    /// shows its card beside it; clicking (or tapping, on a phone) selects it, and the card stays on
    /// the selected building while nothing is hovered. Only the building's own texels take the
    /// pointer (the layout's mask), not its shadow or the ground around it.
    /// </summary>
    public class TownView : IDisposable
    {
        private static readonly Color HoverTint = new Color32(245, 207, 120, 255);
        private static readonly Color SelectedTint = Color.white;
        /// <summary>The soft outline every building always has, so the buildings stand out from the forest.</summary>
        private static readonly Color MarkTint = new Color(1f, 0.93f, 0.75f, 0.38f);

        private readonly VisualElement root;
        private readonly VisualElement host;
        private readonly VisualElement stage;
        private readonly VisualElement hoverOutline;
        private readonly VisualElement selectedOutline;
        private readonly Label missingArt;
        private readonly TownArt art;
        private readonly Vector2 size;
        private readonly Dictionary<string, BuildingElement> buildings = new();
        private readonly Dictionary<string, VisualElement> marks = new();
        private readonly Dictionary<string, Tag> tags = new();

        /// <summary>A building's name, with a small mark on its corner when the next level can be paid for.</summary>
        private sealed class Tag : VisualElement
        {
            private readonly Label words;
            private readonly QuestBadge quest = new();
            private readonly VisualElement mark = new() { pickingMode = PickingMode.Ignore };

            public Tag(string name)
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("town-tag");
                Add(quest);
                Add(words = new Label(name) { pickingMode = PickingMode.Ignore });
                words.AddToClassList("town-tag__name");
                mark.AddToClassList("better-mark");
                Marked = false;
                Add(mark);
            }

            public string Text { set => words.text = value; }
            /// <summary>Where the building is, as a part of the picture's width, and which side of the tag stands there.</summary>
            public float At;
            public bool Left, Right;

            public QuestMark Quest { set { quest.Mark = value; EnableInClassList("town-tag--asks", value == QuestMark.Waiting); } }
            public bool Marked { set => mark.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; }
        }
        private readonly HashSet<string> reportedMissing = new();
        private readonly EventCallback<GeometryChangedEvent> onGeometryChanged;

        private const float CardGap = 12f;
        private const float SmallWidth = 1400f;
        /// <summary>The part of the picture from the highest roof to the lowest wall, with their name tags.</summary>
        private const float BuildingsHeight = 0.8f;

        private readonly VisualElement body;
        private readonly VisualElement info;
        private readonly Label infoHint;
        private readonly VisualElement infoBody;
        private readonly Label infoQuest = new() { pickingMode = PickingMode.Ignore };
        private readonly Label infoName, infoDescription, infoLevel, infoState, infoNext, infoBonus;
        private readonly VisualElement infoPips;

        private TownState state;
        private string hoveredId;
        /// <summary>Top of the part of the picture the host shows, as a fraction of its height (the rest is cropped).</summary>
        private float visibleTop;
        /// <summary>Half a name tag's height as a fraction of the picture's height, so a tag fits below the cropped top.</summary>
        private float tagHalf;
        /// <summary>Width the rebuild panel covers on one side, so the card stays clear of it.</summary>
        private float reserved;
        private bool reservedLeft;

        public void SetReserved(float width, bool onLeft)
        {
            reserved = Mathf.Max(0f, width);
            reservedLeft = onLeft;
            PlaceHunter();
            RefreshInfo();
        }

        /// <summary>The building stands in the right part of the picture, so its panel belongs on the left. A wide panel covers more than the free side has.</summary>
        public bool IsOnRight(string id, bool widePanel = false) => buildings.TryGetValue(id ?? "", out var element)
            && element.Entry.Get(LevelOf(id)) is { } entry && (entry.X + entry.Width / 2f) / size.x > (widePanel ? 0.5f : 0.58f);

        /// <summary>The selected building's id, or null.</summary>
        public string SelectedId { get; private set; }

        /// <summary>Raised when a building is selected or the selection is cleared.</summary>
        public event Action SelectionChanged;

        public TownView(VisualElement root, TownArt art)
        {
            this.root = root;
            this.art = art;
            host = root.Q("town-stage-host");
            body = root.Q(className: "town__body");
            info = root.Q("town-info");
            infoHint = root.Q<Label>("town-info-hint");
            infoBody = root.Q("town-info-body");
            infoName = root.Q<Label>("town-info-name");
            infoDescription = root.Q<Label>("town-info-description");
            infoLevel = root.Q<Label>("town-info-level");
            infoPips = root.Q("town-info-pips");
            infoState = root.Q<Label>("town-info-state");
            infoNext = root.Q<Label>("town-info-next");
            infoBonus = root.Q<Label>("town-info-bonus");
            infoQuest.AddToClassList("town-info__quest");
            infoBody?.Insert(1, infoQuest);
            // The card floats over the picture; it must not take the pointer, or moving onto it
            // would count as leaving the building under it.
            if (info != null)
            {
                info.pickingMode = PickingMode.Ignore;
                foreach (var child in info.Query<VisualElement>().ToList()) child.pickingMode = PickingMode.Ignore;
                info.RegisterCallback<GeometryChangedEvent>(_ => PlaceCard());
            }
            if (infoPips != null)
            {
                infoPips.Clear();
                for (int i = 0; i < TownCatalog.MaxLevel; i++)
                {
                    var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                    pip.AddToClassList("town-info__pip");
                    infoPips.Add(pip);
                }
            }

            var backdrop = art?.backdrop;
            if (backdrop == null)
            {
                missingArt = new Label("Town art is missing. Run Pachari/Update Main Screen Scene.");
                host.Add(missingArt);
                RefreshInfo();
                return;
            }

            TownLayout layout = null;
            if (art.layout != null)
            {
                try { layout = TownLayout.Parse(art.layout.text); }
                catch (Exception e) { Debug.LogWarning($"Could not read town_layout.json: {e.Message}"); }
            }

            size = new Vector2(backdrop.width, backdrop.height);
            stage = new VisualElement { name = "town-stage" };
            stage.AddToClassList("town-stage");
            stage.style.backgroundImage = backdrop;
            stage.RegisterCallback<ClickEvent>(OnStageClicked);
            host.Add(stage);

            // An older layout (one finished picture, no building levels) shows only the backdrop.
            if (layout != null && layout.HasLevels)
            {
                foreach (var entry in layout.buildings.Where(b => b != null && TownCatalog.Find(b.id) != null).OrderBy(b => b.order))
                {
                    var element = new BuildingElement(entry);
                    element.AddToClassList("town-building");
                    element.RegisterCallback<PointerEnterEvent>(_ => SetHovered(element.Id));
                    element.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredId == element.Id) SetHovered(null); });
                    buildings[entry.id] = element;
                    stage.Add(element);
                }
            }
            else
            {
                Debug.LogWarning("town_layout.json has no building levels, so the town shows only its backdrop. Rebuild the town art (Art/Town/build_town.py), then run Pachari/Update Main Screen Scene.");
            }

            // Outlines draw above every building, so a building behind another still shows its whole shape.
            var outlines = new VisualElement { name = "town-outlines", pickingMode = PickingMode.Ignore };
            outlines.AddToClassList("town-outlines");
            foreach (var id in buildings.Keys)
            {
                var mark = NewOutline(MarkTint);
                mark.AddToClassList("town-outline--mark");
                marks[id] = mark;
                outlines.Add(mark);
            }
            selectedOutline = NewOutline(SelectedTint);
            hoverOutline = NewOutline(HoverTint);
            outlines.Add(selectedOutline);
            outlines.Add(hoverOutline);
            stage.Add(outlines);

            // A name tag on every building, above the outlines, so it is clear what each one is.
            var tagLayer = new VisualElement { name = "town-tags", pickingMode = PickingMode.Ignore };
            tagLayer.AddToClassList("town-outlines");
            foreach (var id in buildings.Keys)
            {
                var tag = new Tag(TownCatalog.Find(id)?.Name ?? id);
                tag.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.newRect.width - e.oldRect.width) > 0.5f) KeepInside(tag); });
                tags[id] = tag;
                tagLayer.Add(tag);
            }
            stage.Add(tagLayer);

            foreach (var element in buildings.Values) ShowLevel(element);
            RefreshOutlines();
            RefreshInfo();

            onGeometryChanged = _ => Arrange();
            host.RegisterCallback(onGeometryChanged);
        }

        public bool Visible
        {
            get => root.style.display != DisplayStyle.None;
            set
            {
                root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (!value) SetHovered(null);
            }
        }

        /// <summary>Shows a profile's town: every building at its level, kept up to date as levels change.</summary>
        public void Bind(TownState town)
        {
            Unbind();
            state = town;
            if (state != null) state.LevelChanged += OnLevelChanged;
            foreach (var element in buildings.Values) ShowLevel(element);
            RefreshOutlines();
            RefreshInfo();
        }

        public void Unbind()
        {
            if (state != null) state.LevelChanged -= OnLevelChanged;
            state = null;
            Select(null);
        }

        /// <summary>A small mark on the name of every building that can be paid for now.</summary>
        public void MarkPayable(ICollection<string> ids)
        {
            foreach (var (id, tag) in tags) tag.Marked = ids.Contains(id);
        }

        /// <summary>The mark on the name of every building in which somebody has a quest, and the words for it on the building's card.</summary>
        public void MarkQuests(IReadOnlyDictionary<string, (QuestMark mark, string words)> marks)
        {
            questMarks = marks;
            foreach (var (id, tag) in tags) tag.Quest = marks.TryGetValue(id, out var found) ? found.mark : QuestMark.None;
            if (CardId != null) RefreshInfo();
        }
        private IReadOnlyDictionary<string, (QuestMark mark, string words)> questMarks = new Dictionary<string, (QuestMark, string)>();

        /// <summary>Selects a building by id (null clears the selection).</summary>
        public void Select(string id)
        {
            if (id != null && TownCatalog.Find(id) == null) id = null;
            if (SelectedId == id) return;
            SelectedId = id;
            RefreshOutlines();
            RefreshInfo();
            SelectionChanged?.Invoke();
        }

        private int LevelOf(string id) =>
            state != null ? state.GetLevel(id) : TownCatalog.Find(id)?.StartLevel ?? 0;

        private void OnLevelChanged(string id, int level)
        {
            if (buildings.TryGetValue(id, out var element)) ShowLevel(element);
            RefreshOutlines();
            if (id == SelectedId || id == hoveredId) RefreshInfo();
        }

        private void OnStageClicked(ClickEvent evt)
        {
            Select(evt.target is BuildingElement building ? building.Id : null);
        }

        private void SetHovered(string id)
        {
            if (hoveredId == id) return;
            hoveredId = id;
            RefreshOutlines();
            RefreshInfo();
        }

        /// <summary>Puts a building's sprite and click mask for its current level in place.</summary>
        private void ShowLevel(BuildingElement element)
        {
            int level = LevelOf(element.Id);
            var entry = element.Entry.Get(level);
            string spriteName = TownLayout.SpriteName(element.Id, level);
            var sprite = entry != null ? art.Find(spriteName) : null;
            if ((entry == null || sprite == null) && reportedMissing.Add(spriteName))
                Debug.LogWarning($"Town art is missing {spriteName}: rebuild the town art, then run Pachari/Update Main Screen Scene.");
            element.Show(sprite, entry, size);
            if (tags.TryGetValue(element.Id, out var tag)) tag.Text = (TownCatalog.Find(element.Id)?.Name ?? element.Id) + (level > 0 ? $" · level {level}" : "");
            if (marks.TryGetValue(element.Id, out var mark)) PlaceOutline(mark, element.Id);
            PlaceTag(element);
        }

        /// <summary>Puts a building's name tag centred on the top of the building itself (its mask), not its sprite's box.</summary>
        private void PlaceTag(BuildingElement element)
        {
            if (!tags.TryGetValue(element.Id, out var tag)) return;
            var entry = element.Entry.Get(LevelOf(element.Id));
            if (!element.Shown || entry == null)
            {
                tag.style.display = DisplayStyle.None;
                return;
            }
            // A building at the picture's side edge gets its tag lined up with that edge instead of
            // centred, so the tag is not cut off.
            float centre = (entry.X + entry.Width * 0.5f) / size.x;
            bool atLeft = centre < 0.08f, atRight = centre > 0.92f;
            tag.EnableInClassList("town-tag--left", atLeft);
            tag.EnableInClassList("town-tag--right", atRight);
            float x = atLeft ? Mathf.Max(0f, entry.X / size.x) : atRight ? Mathf.Min(1f, (entry.X + entry.Width) / size.x) : centre;
            tag.style.left = Length.Percent(x * 100f);
            (tag.At, tag.Left, tag.Right) = (x, atLeft, atRight);
            KeepInside(tag);
            // A roofline in the cropped-off top still gets its tag, just at the top of what is shown.
            float top = Mathf.Max((entry.Y + entry.Height * element.TopFraction) / size.y, visibleTop + tagHalf);
            tag.style.top = Length.Percent(top * 100f);
            tag.style.display = DisplayStyle.Flex;
        }

        /// <summary>Where the picture is cropped at its sides, or a tag is long, the tag moves in, so that its name and marks can always be seen.</summary>
        private void KeepInside(Tag tag)
        {
            float picture = stage.layout.width, area = host.layout.width, width = tag.layout.width;
            if (!(picture > 0f) || !(area > 0f) || !(width > 0f)) return;
            const float edge = 7f; // a mark reaches a little over the tag
            float cropped = Mathf.Max(0f, picture - area) / 2f, at = tag.At * picture;
            float left = tag.Left ? at + 4f : tag.Right ? at - width : at - width / 2f;
            float inside = Mathf.Clamp(left, cropped + edge, Mathf.Max(cropped + edge, picture - cropped - edge - width));
            tag.style.marginLeft = Mathf.Round(inside - left);
        }

        private static VisualElement NewOutline(Color tint)
        {
            var outline = new VisualElement { pickingMode = PickingMode.Ignore };
            outline.AddToClassList("town-outline");
            outline.style.unityBackgroundImageTintColor = tint;
            outline.style.display = DisplayStyle.None;
            return outline;
        }

        private void RefreshOutlines()
        {
            if (selectedOutline == null) return;
            // The pointed-at or selected building's tag lights up gold, like its outline.
            foreach (var pair in tags) pair.Value.EnableInClassList("town-tag--active", pair.Key == SelectedId || pair.Key == hoveredId);
            PlaceOutline(selectedOutline, SelectedId);
            // A selected building keeps its selected outline while hovered.
            PlaceOutline(hoverOutline, hoveredId != SelectedId ? hoveredId : null);
        }

        private void PlaceOutline(VisualElement outline, string id)
        {
            TownLayout.Level entry = null;
            Texture2D texture = null;
            if (id != null && buildings.TryGetValue(id, out var element) && element.Shown)
            {
                int level = LevelOf(id);
                entry = element.Entry.Get(level);
                texture = entry != null ? art.Find(TownLayout.OutlineName(id, level)) : null;
            }
            if (texture == null)
            {
                outline.style.display = DisplayStyle.None;
                return;
            }
            outline.style.backgroundImage = texture;
            Position(outline, entry, size);
            outline.style.display = DisplayStyle.Flex;
        }

        /// <summary>The building the card shows: the one under the pointer, else the selected one.</summary>
        private string CardId => hoveredId ?? (reserved > 0f ? null : SelectedId);

        private void RefreshInfo()
        {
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
            if (infoName != null) infoName.text = building.Name;
            if (infoDescription != null) infoDescription.text = building.Description;
            infoQuest.text = questMarks.TryGetValue(building.Id, out var quest) ? quest.words : "";
            SetDisplay(infoQuest, infoQuest.text.Length > 0);
            if (infoLevel != null) infoLevel.text = $"Level {level} / {TownCatalog.MaxLevel}";
            if (infoPips != null)
                for (int i = 0; i < infoPips.childCount; i++)
                    infoPips[i].EnableInClassList("town-info__pip--filled", i < level);
            if (infoState != null)
            {
                infoState.text = TownCatalog.StateText(building, level);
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

        /// <summary>
        /// Puts the card beside its building: to the right if it fits, else to the left, level with the
        /// building's middle, and always inside the town area.
        /// </summary>
        private void PlaceCard()
        {
            if (info == null || body == null || info.style.display == DisplayStyle.None) return;
            string id = CardId;
            if (id == null || !buildings.TryGetValue(id, out var element) || !element.Shown) return;

            Rect area = body.layout;
            float from = CardGap + (reservedLeft ? reserved : 0f), to = area.width - CardGap - (reservedLeft ? 0f : reserved);
            Rect building = body.WorldToLocal(element.worldBound);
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

            // On a small part of the screen the welcome panel is only its title, or it would lie over the chapel.
            root.EnableInClassList("town--small", w < SmallWidth);
            // On a very wide screen covering it would cut into the buildings, so there it stops at their height.
            float scale = Mathf.Min(CampView.CoverScale(w, h, size.x, size.y), h / (size.y * BuildingsHeight));
            float sw = size.x * scale, sh = size.y * scale;
            stage.style.width = sw;
            stage.style.height = sh;
            // The host centres the stage (half the crop off each edge). The roofs stand closer to the picture's edge than the lowest walls, so only a fifth comes off the top.
            float shiftY = Mathf.Max(0f, sh - h) * 0.3f;
            stage.style.translate = new Translate(0, shiftY);
            float newTop = (Mathf.Max(0f, sh - h) / 2f - shiftY) / sh, newHalf = 14f / sh;
            if (Mathf.Abs(newTop - visibleTop) > 0.001f || Mathf.Abs(newHalf - tagHalf) > 0.001f)
            {
                visibleTop = newTop;
                tagHalf = newHalf;
                foreach (var element in buildings.Values) PlaceTag(element);
            }
            foreach (var tag in tags.Values) KeepInside(tag);
            PlaceCard();
            host.schedule.Execute(PlaceHunter); // the buildings get their new places first
        }

        /// <summary>The monster hunter's card lies along the bottom, on the left, and moves aside for a building that stands there.</summary>
        public void PlaceHunter()
        {
            var card = root.Q("town-garrick");
            if (card == null || !(card.layout.width > 0) || !(root.layout.width > 0)) return;
            var taken = new List<Rect>();
            foreach (var element in buildings.Values)
                if (element.Shown) taken.Add(root.WorldToLocal(element.worldBound));
            float left = HunterLeft(card.layout, root.layout.width - (reservedLeft ? 0f : reserved), taken);
            if (Mathf.Abs(card.layout.x - left) > 0.5f) card.style.left = left;
        }

        /// <summary>The first place from the left where the card covers nothing; the corner when there is none.</summary>
        internal static float HunterLeft(Rect card, float width, IReadOnlyList<Rect> taken)
        {
            const float corner = 14f, gap = 10f;
            var at = new Rect(corner, card.y, card.width, card.height);
            for (int tries = 0; tries <= taken.Count; tries++)
            {
                float next = at.x;
                foreach (var building in taken)
                    if (building.Overlaps(at)) next = Mathf.Max(next, building.xMax + gap);
                if (next <= at.x) return at.x;
                at.x = next;
                if (at.xMax > width - corner) break;
            }
            return corner;
        }

        /// <summary>Places an element over a rect of the backdrop, in percentages of the stage.</summary>
        private static void Position(VisualElement element, TownLayout.Level entry, Vector2 backdropSize)
        {
            element.style.left = Length.Percent(entry.X / backdropSize.x * 100f);
            element.style.top = Length.Percent(entry.Y / backdropSize.y * 100f);
            element.style.width = Length.Percent(entry.Width / backdropSize.x * 100f);
            element.style.height = Length.Percent(entry.Height / backdropSize.y * 100f);
        }

        private static void SetDisplay(VisualElement element, bool shown)
        {
            if (element != null) element.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Takes the picture out of the panel, so a new TownView can be built in the same place.</summary>
        public void Dispose()
        {
            Unbind();
            if (onGeometryChanged != null) host.UnregisterCallback(onGeometryChanged);
            stage?.RemoveFromHierarchy();
            missingArt?.RemoveFromHierarchy();
            infoPips?.Clear();
            infoQuest.RemoveFromHierarchy();
            buildings.Clear();
            marks.Clear();
            tags.Clear();
            SelectionChanged = null;
        }

        /// <summary>
        /// One building's sprite. It takes the pointer only where its mask is set (the building
        /// itself, not its shadow), so overlapping buildings each get their own clicks.
        /// </summary>
        private sealed class BuildingElement : VisualElement
        {
            public readonly TownLayout.Building Entry;
            private bool[] mask;
            private int maskWidth, maskHeight;

            public string Id => Entry.id;
            public bool Shown => mask != null;
            /// <summary>How far down the sprite's box the building's first texel is (0 top, 1 bottom).</summary>
            public float TopFraction { get; private set; }

            public BuildingElement(TownLayout.Building entry)
            {
                Entry = entry;
                name = "town-building-" + entry.id;
                pickingMode = PickingMode.Position;
            }

            /// <summary>Shows a level's sprite at its rect; a missing sprite hides the building.</summary>
            public void Show(Texture2D sprite, TownLayout.Level level, Vector2 backdropSize)
            {
                if (sprite == null || level == null)
                {
                    mask = null;
                    style.display = DisplayStyle.None;
                    return;
                }
                mask = level.DecodeMask();
                maskWidth = level.Width;
                maskHeight = level.Height;
                int first = mask != null ? Array.IndexOf(mask, true) : -1;
                TopFraction = first >= 0 && maskWidth > 0 && maskHeight > 0 ? (first / maskWidth) / (float)maskHeight : 0f;
                style.backgroundImage = sprite;
                Position(this, level, backdropSize);
                style.display = DisplayStyle.Flex;
            }

            public override bool ContainsPoint(Vector2 localPoint)
            {
                if (mask == null) return false;
                float w = layout.width, h = layout.height;
                if (w <= 0 || h <= 0 || localPoint.x < 0 || localPoint.y < 0) return false;
                int x = Mathf.FloorToInt(localPoint.x / w * maskWidth);
                int y = Mathf.FloorToInt(localPoint.y / h * maskHeight);
                return x < maskWidth && y < maskHeight && mask[y * maskWidth + x];
            }
        }
    }
}
