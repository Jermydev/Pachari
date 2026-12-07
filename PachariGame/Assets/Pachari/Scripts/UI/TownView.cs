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
    /// each building at the level the profile has rebuilt it to. Hovering a building outlines it,
    /// clicking selects it and shows it in the info panel. Only the building's own texels take
    /// the pointer (the layout's mask), not its shadow or the ground around it.
    /// </summary>
    public class TownView : IDisposable
    {
        private static readonly Color HoverTint = new Color32(245, 207, 120, 255);
        private static readonly Color SelectedTint = Color.white;

        private readonly VisualElement root;
        private readonly VisualElement host;
        private readonly VisualElement stage;
        private readonly VisualElement hoverOutline;
        private readonly VisualElement selectedOutline;
        private readonly Label missingArt;
        private readonly TownArt art;
        private readonly Vector2 size;
        private readonly Dictionary<string, BuildingElement> buildings = new();
        private readonly HashSet<string> reportedMissing = new();
        private readonly EventCallback<GeometryChangedEvent> onGeometryChanged;

        private readonly Label infoHint;
        private readonly VisualElement infoBody;
        private readonly Label infoName, infoDescription, infoLevel, infoState, infoNext;
        private readonly VisualElement infoPips;

        private TownState state;
        private string hoveredId;

        /// <summary>The selected building's id, or null.</summary>
        public string SelectedId { get; private set; }

        /// <summary>Raised when a building is selected or the selection is cleared.</summary>
        public event Action SelectionChanged;

        public TownView(VisualElement root, TownArt art)
        {
            this.root = root;
            this.art = art;
            host = root.Q("town-stage-host");
            infoHint = root.Q<Label>("town-info-hint");
            infoBody = root.Q("town-info-body");
            infoName = root.Q<Label>("town-info-name");
            infoDescription = root.Q<Label>("town-info-description");
            infoLevel = root.Q<Label>("town-info-level");
            infoPips = root.Q("town-info-pips");
            infoState = root.Q<Label>("town-info-state");
            infoNext = root.Q<Label>("town-info-next");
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
            selectedOutline = NewOutline(SelectedTint);
            hoverOutline = NewOutline(HoverTint);
            outlines.Add(selectedOutline);
            outlines.Add(hoverOutline);
            stage.Add(outlines);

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
            if (id == SelectedId) RefreshInfo();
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

        private void RefreshInfo()
        {
            var building = TownCatalog.Find(SelectedId);
            SetDisplay(infoHint, building == null);
            SetDisplay(infoBody, building != null);
            if (building == null)
            {
                if (infoHint != null)
                    infoHint.text = buildings.Count > 0 ? "Click a building to see it." : "The town's buildings are not drawn yet.";
                return;
            }

            int level = LevelOf(building.Id);
            if (infoName != null) infoName.text = building.Name;
            if (infoDescription != null) infoDescription.text = building.Description;
            if (infoLevel != null) infoLevel.text = $"Level {level} / {TownCatalog.MaxLevel}";
            if (infoPips != null)
                for (int i = 0; i < infoPips.childCount; i++)
                    infoPips[i].EnableInClassList("town-info__pip--filled", i < level);
            if (infoState != null)
            {
                infoState.text = $"{TownCatalog.LevelName(level)}: {TownCatalog.LevelDescription(level)}";
                infoState.EnableInClassList("town-info__state--destroyed", level == 0);
            }
            if (infoNext != null)
                infoNext.text = level >= TownCatalog.MaxLevel
                    ? "Fully upgraded"
                    : $"Next: {TownCatalog.LevelName(level + 1)} (level {level + 1})";
        }

        /// <summary>
        /// Fits the picture in its host, keeping its aspect. The buildings and outlines sit at
        /// percentages of the stage, so they scale with it. Point filtering keeps the texels crisp
        /// at any size, as on the camp screen.
        /// </summary>
        private void Arrange()
        {
            float w = host.resolvedStyle.width, h = host.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;

            float scale = Mathf.Min(w / size.x, h / size.y);
            stage.style.width = size.x * scale;
            stage.style.height = size.y * scale;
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
            buildings.Clear();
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
