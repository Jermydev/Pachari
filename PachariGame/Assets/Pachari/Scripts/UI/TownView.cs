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
    /// The town screen: a painted clearing with its roads (muddy, tidy or paved, by how much of the
    /// town is rebuilt), and every building as its own picture on top, one per upgrade level (0
    /// destroyed to 5 grand), so the town shows each building at the level the profile has rebuilt
    /// it to. Hovering a building or its name outlines it and
    /// shows its card beside it; clicking (or tapping, on a phone) selects it, and the card stays on
    /// the selected building while nothing is hovered. Only the building's own texels take the
    /// pointer (the layout's mask), not its shadow or the ground around it.
    /// </summary>
    public partial class TownView : IDisposable
    {
        private static readonly Color HoverTint = new Color32(245, 207, 120, 255);
        private static readonly Color SelectedTint = Color.white;

        private readonly VisualElement root;
        private readonly VisualElement host;
        private readonly VisualElement box; // with the town's name, at the top
        private readonly VisualElement stage;
        /// <summary>The ground in the wind: it lies over the still picture and under the next one.</summary>
        private readonly SceneLife wind = new() { name = "town-wind" };
        private readonly VisualElement nextGround = new() { name = "town-next-ground", pickingMode = PickingMode.Ignore };
        private readonly TownRepairFx repair = new();
        private readonly TownVeil veil = new();
        private readonly TownEyes eyes = new();
        private readonly TownLife life = new();
        private readonly TownLayout plan;
        private readonly Label title, note;
        private IReadOnlyList<TownLight> lights = Array.Empty<TownLight>();
        private readonly List<Rect> overPicture = new();
        /// <summary>What stands on a ruin that still waits for something, instead of its name.</summary>
        public const string Unknown = "???";
        private IReadOnlyDictionary<string, string> waiting = new Dictionary<string, string>();
        private readonly VisualElement hoverOutline;
        private readonly VisualElement selectedOutline;
        private readonly Label missingArt;
        private readonly TownArt art;
        private readonly Vector2 size;
        private readonly int cell = 1;
        private readonly Dictionary<string, BuildingElement> buildings = new();
        private readonly Dictionary<string, Tag> tags = new();

        private readonly HashSet<string> reportedMissing = new();
        private readonly EventCallback<GeometryChangedEvent> onGeometryChanged;

        private const float SmallWidth = 1400f, SmallPicture = 900f;
        private readonly VisualElement body;
        private readonly VisualElement info;
        private readonly Label infoHint;
        private readonly VisualElement infoBody;
        private readonly Label infoQuest = new() { pickingMode = PickingMode.Ignore }, infoWaits = new() { name = "town-info-waits", pickingMode = PickingMode.Ignore };
        private readonly Label infoName, infoDescription, infoLevel, infoState, infoNext, infoBonus;
        private readonly VisualElement infoPips;

        private TownState state;
        private string owner = "Town";
        private int groundState = -1;
        private IVisualElementScheduledItem groundTimer;
        private string hoveredId;
        /// <summary>Top of the part of the picture the host shows, as a fraction of its height (the rest is cropped).</summary>
        private float visibleTop;
        private IVisualElementScheduledItem clearing;
        /// <summary>A name tag's height with its gap as a fraction of the picture's height, so a tag fits below the cropped top.</summary>
        private float tagRoom;
        private readonly TownBoard board = new();
        private string boardTag = "", boardNote = "";
        private bool isSmallPicture;

        /// <summary>The selected building's id, or null.</summary>
        public string SelectedId { get; private set; }

        /// <summary>The player clicked the notice board or its name.</summary>
        public event Action BoardOpened;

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
            box = root.Q(className: "town__header");
            box?.RegisterCallback<GeometryChangedEvent>(_ => KeepApart());
            title = box?.Q<Label>(className: "detail__name");
            note = root.Q<Label>("town-note");
            infoQuest.AddToClassList("town-info__quest");
            infoBody?.Insert(1, infoQuest);
            infoWaits.AddToClassList("town-info__waits");
            infoBody?.Add(infoWaits);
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

            if (art == null || art.layout == null && art.Ground(0) == null) // with a layout no ground is loaded before it is known which one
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

            plan = layout;
            size = layout != null ? new Vector2(layout.Width, layout.Height) : new Vector2(art.Ground(0).width, art.Ground(0).height);
            cell = layout?.Cell ?? 1;
            stage = new VisualElement { name = "town-stage" };
            stage.AddToClassList("town-stage");
            stage.RegisterCallback<ClickEvent>(OnStageClicked);
            // The tags keep inside by the size the picture really has, which it gets only after Arrange.
            stage.RegisterCallback<GeometryChangedEvent>(_ => KeepApart());
            host.Add(stage);
            wind.RemoveFromClassList("scene-life"); // the stage has the shape of the picture: nothing is cut off
            wind.AddToClassList("town-ground");
            stage.Add(wind);
            nextGround.AddToClassList("town-ground");
            nextGround.style.display = DisplayStyle.None;
            stage.Add(nextGround);

            // An older layout (one finished picture, no building levels) shows only the backdrop.
            if (layout != null && layout.HasLevels)
            {
                foreach (var entry in layout.buildings.Where(b => b != null && TownCatalog.Find(b.id) != null).OrderBy(b => b.order))
                {
                    var element = new BuildingElement(entry, cell);
                    element.AddToClassList("town-building");
                    WatchPointer(element, entry.id);
                    buildings[entry.id] = element;
                    stage.Add(element);
                }
            }
            else
            {
                Debug.LogWarning("town_layout.json has no building levels, so the town shows only its backdrop. Run Pachari/Take Town Pictures, then Pachari/Update Main Screen Scene.");
            }

            board.PutOn(size);
            board.clicked += () => BoardOpened?.Invoke();
            WatchPointer(board, TownBoard.Id);

            stage.Add(repair);
            // The night lies over houses and ground alike. Eyes, outlines and names are above it.
            stage.Add(veil);
            stage.Add(life);
            stage.Add(board); // over the night and over the glow of the lanterns: it is small, and they made it pale
            stage.Add(eyes);

            // Outlines draw above every building, so a building behind another still shows its whole shape.
            var outlines = new VisualElement { name = "town-outlines", pickingMode = PickingMode.Ignore };
            outlines.AddToClassList("town-outlines");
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
                var tag = new Tag(id, TownCatalog.Find(id)?.Name ?? id);
                WatchPointer(tag, id);
                tag.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.newRect.width - e.oldRect.width) > 0.5f) KeepApart(); });
                tags[id] = tag;
                tagLayer.Add(tag);
            }
            var boardName = new Tag(TownBoard.Id, TownBoard.Title);
            boardName.PutBelow();
            boardName.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.newRect.width - e.oldRect.width) > 0.5f) KeepApart(); });
            var at = TownBoard.BodyOn(size);
            boardName.At = new Vector2(at.center.x, at.yMax);
            boardName.style.left = Length.Percent(boardName.At.x * 100f);
            boardName.style.top = Length.Percent(boardName.At.y * 100f);
            WatchPointer(boardName, TownBoard.Id);
            tags[TownBoard.Id] = boardName;
            tagLayer.Add(boardName);
            stage.Add(tagLayer);

            ShowTown();

            onGeometryChanged = _ => Arrange();
            host.RegisterCallback(onGeometryChanged);
        }

        public bool Visible
        {
            get => root.style.display != DisplayStyle.None;
            set
            {
                root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                eyes.Run(value);
                life.Look();
                wind.Look();
                foreach (var element in buildings.Values) element.Look();
                if (value) return;
                SetHovered(null);
                repair.End();
                SettleGround();
                if (veil.IsChanging) veil.Finish();
            }
        }

        /// <summary>Shows a profile's town: every building at its level, kept up to date as levels change.</summary>
        public void Bind(TownState town)
        {
            Unbind();
            state = town;
            if (state != null) state.LevelChanged += OnLevelChanged;
            ShowTown();
        }

        private void ShowTown()
        {
            repair.End();
            foreach (var element in buildings.Values) ShowLevel(element);
            ShowGround(false);
            ShowNight(null);
            RefreshOutlines();
            RefreshInfo();
        }

        /// <summary>The levels of all houses together, 0 to 50. The ground, the light and whatever looks out of the forest follow it.</summary>
        private int TownLevel => state?.TotalLevels ?? 0;

        private void ShowNight(string rebuilt)
        {
            ShowTitle();
            if (note != null) note.text = TownArt.LineFor(TownLevel);
            if (plan == null || !plan.HasLevels) return;
            lights = TownNight.Lights(plan, groundState, LevelOf);
            veil.Show(size, lights, TownNight.Darkness(plan, groundState, TownLevel), rebuilt != null);
            life.Show(plan, groundState, LevelOf, TownLevel, rebuilt);
            Vector2? house = rebuilt != null && plan.Find(rebuilt) is { } at ? new Vector2(at.door[0], at.door[1]) : null;
            eyes.Show(size, TownLevel, place => TownNight.LightOn(lights, place.x, place.y), house);
        }

        /// <summary>Whose town this is, for the title.</summary>
        public void ShowOwner(string words)
        {
            if (owner == words) return;
            owner = words;
            ShowTitle();
        }

        private void ShowTitle()
        {
            if (title != null) title.text = $"{owner} · level {TownLevel}";
        }

        /// <summary>What hangs on the notice board: a few words beside its name, and the whole of it for its card.</summary>
        public void ShowBoard(string few, string whole)
        {
            if (few == boardTag && whole == boardNote) return;
            (boardTag, boardNote) = (few, whole);
            NameTag(TownBoard.Id);
            if (hoveredId == TownBoard.Id) RefreshInfo();
        }

        /// <summary>Nobody looks out from under a name, the box at the top or the notice board.</summary>
        private void KeepEyesClear()
        {
            float scale = stage.layout.width / size.x;
            if (!(scale > 0f)) return;
            overPicture.Clear();
            void Over(VisualElement element)
            {
                if (element == null || element.resolvedStyle.display == DisplayStyle.None || !(element.layout.width > 0f)) return;
                var at = stage.WorldToLocal(element.worldBound);
                overPicture.Add(new Rect(at.x / scale - 6f, at.y / scale - 6f, at.width / scale + 12f, at.height / scale + 12f));
            }
            foreach (var tag in tags.Values) Over(tag);
            Over(title?.parent);
            Over(root.parent?.Q(className: "help-mark--page"));
            Over(board);
            foreach (var element in buildings.Values)
                if (element.Shown) overPicture.Add(new Rect(element.BodyAt.x * size.x, element.BodyAt.y * size.y, element.BodyAt.width * size.x, element.BodyAt.height * size.y));
            // Nor from beyond the part of the picture that is cropped off.
            var seen = stage.WorldToLocal(host.worldBound);
            float left = seen.xMin / scale, right = seen.xMax / scale, top = seen.yMin / scale, bottom = seen.yMax / scale;
            const float far = 9999f;
            overPicture.AddRange(new[] { Rect.MinMaxRect(-far, -far, left, far), Rect.MinMaxRect(right, -far, far, far), Rect.MinMaxRect(-far, -far, far, top), Rect.MinMaxRect(-far, bottom, far, far) });
            eyes.KeepClear(overPicture);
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

        /// <summary>What the next level of a building waits for, in words. A ruin that waits hides its name behind question marks.</summary>
        public void ShowWaiting(IReadOnlyDictionary<string, string> words)
        {
            bool same = words.Count == waiting.Count && words.All(w => waiting.TryGetValue(w.Key, out string old) && old == w.Value);
            if (same) return;
            waiting = words;
            foreach (string id in tags.Keys) NameTag(id);
            if (CardId != null) RefreshInfo();
        }

        private bool IsUnknown(string id) => waiting.ContainsKey(id) && LevelOf(id) == 0;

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
            bool lively = GameSettings.ScreenEffects && LivelyTouches.IsShown(stage);
            if (buildings.TryGetValue(id, out var element))
            {
                var (before, beforeAt) = (element.Picture, element.At);
                ShowLevel(element);
                if (lively && before != null && element.Shown && element.Picture != before && level > 0)
                    repair.Begin(before, beforeAt, art.Find(TownLayout.OutlineName(id, level)), element.At, element.BodyAt);
            }
            ShowGround(lively);
            ShowNight(lively ? id : null);
            RefreshOutlines();
            if (id == SelectedId || id == hoveredId) RefreshInfo();
        }

        // ---- The ground: from muddy to paved ----

        private const float GroundSeconds = 1.8f;

        /// <summary>The ground follows what is rebuilt. While the player looks on, the new one comes slowly over the old one.</summary>
        private void ShowGround(bool softly)
        {
            if (stage == null) return;
            int now = TownArt.GroundFor(TownLevel);
            while (now > 0 && art.Ground(now) == null) now--; // a picture that is missing: the last one before it
            if (now == groundState) return;
            bool first = groundState < 0;
            SettleGround();
            groundState = now;
            var before = stage.style.backgroundImage.value.texture;
            var picture = art.Ground(now) ?? art.Ground(0);
            if (first || !softly)
            {
                stage.style.backgroundImage = picture;
                wind.Look();
                LetGo(before);
                return;
            }
            nextGround.style.backgroundImage = picture;
            nextGround.style.opacity = 0f;
            nextGround.style.display = DisplayStyle.Flex;
            float started = Time.unscaledTime;
            groundTimer = stage.schedule.Execute(() =>
            {
                float done = (Time.unscaledTime - started) / GroundSeconds;
                if (done >= 1f) SettleGround();
                else nextGround.style.opacity = Mathf.SmoothStep(0f, 1f, done);
            }).Every(33);
        }

        /// <summary>The change is over: only the new ground is left.</summary>
        private void SettleGround()
        {
            if (groundTimer == null) return;
            groundTimer.Pause();
            groundTimer = null;
            var before = stage.style.backgroundImage.value.texture;
            stage.style.backgroundImage = art.Ground(groundState) ?? art.Ground(0);
            wind.Look();
            nextGround.style.display = DisplayStyle.None;
            nextGround.style.backgroundImage = StyleKeyword.Null;
            LetGo(before);
        }

        // The ground that was there gives its memory back, a moment later: until then the last frame may still draw it.
        private void LetGo(Texture2D before)
        {
            if (before == null || !Application.isPlaying) return;
            stage.schedule.Execute(() =>
            {
                if (stage.style.backgroundImage.value.texture != before && nextGround.style.backgroundImage.value.texture != before) Resources.UnloadAsset(before);
            }).StartingIn(500);
        }

        private void OnStageClicked(ClickEvent evt)
        {
            if (evt.target is Tag { Id: TownBoard.Id })
            {
                BoardOpened?.Invoke();
                return;
            }
            Select(evt.target switch { BuildingElement building => building.Id, Tag tag => tag.Id, _ => null });
        }

        private void WatchPointer(VisualElement over, string id)
        {
            over.RegisterCallback<PointerEnterEvent>(_ => SetHovered(id));
            over.RegisterCallback<PointerLeaveEvent>(_ => { if (hoveredId == id) SetHovered(null); });
        }

        private void SetHovered(string id)
        {
            if (hoveredId == id) return;
            hoveredId = id;
            RefreshOutlines();
            RefreshInfo();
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
            board.Tint = hoveredId == TownBoard.Id ? HoverTint : null;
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

        /// <summary>Places an element over a rect of the backdrop, in percentages of the stage.</summary>
        private static void Position(VisualElement element, TownLayout.Level entry, Vector2 backdropSize)
        {
            element.style.left = Length.Percent(entry.X / backdropSize.x * 100f);
            element.style.top = Length.Percent(entry.Y / backdropSize.y * 100f);
            element.style.width = Length.Percent(entry.Width / backdropSize.x * 100f);
            element.style.height = Length.Percent(entry.Height / backdropSize.y * 100f);
        }

        /// <summary>Takes the picture out of the panel, so a new TownView can be built in the same place.</summary>
        public void Dispose()
        {
            Unbind();
            if (onGeometryChanged != null) host.UnregisterCallback(onGeometryChanged);
            repair.End();
            eyes.Run(false);
            veil.Dispose();
            clearing?.Pause();
            groundTimer?.Pause();
            stage?.RemoveFromHierarchy();
            missingArt?.RemoveFromHierarchy();
            infoPips?.Clear();
            infoQuest.RemoveFromHierarchy();
            infoWaits.RemoveFromHierarchy();
            buildings.Clear();
            tags.Clear();
            SelectionChanged = null;
            BoardOpened = null;
        }

        /// <summary>
        /// One building's sprite. It takes the pointer only where its mask is set (the building
        /// itself, not its shadow), so overlapping buildings each get their own clicks.
        /// </summary>
        private sealed class BuildingElement : VisualElement
        {
            public readonly TownLayout.Building Entry;
            private readonly int cell;
            private bool[] mask;
            private int maskWidth, maskHeight;

            // What hangs on the house swings, and its fire burns (LivingScenes.Houses).
            private readonly SceneLife life = new() { name = "town-house-life" };

            public string Id => Entry.id;
            public bool Shown => mask != null;
            /// <summary>What is shown, or null.</summary>
            public Texture2D Picture { get; private set; }
            /// <summary>The box of the picture, in parts of the ground.</summary>
            public Rect At { get; private set; }
            /// <summary>The box around the house itself, without its shadow, in parts of the ground.</summary>
            public Rect BodyAt { get; private set; }

            public BuildingElement(TownLayout.Building entry, int cell)
            {
                Entry = entry;
                this.cell = cell;
                name = "town-building-" + entry.id;
                pickingMode = PickingMode.Position;
                life.RemoveFromClassList("scene-life");
                life.AddToClassList("town-ground");
                Add(life);
            }

            /// <summary>Starts or stops at once, for a page that opens or closes.</summary>
            public void Look() => life.Look();

            /// <summary>Shows a level's sprite at its rect; a missing sprite hides the building.</summary>
            public void Show(Texture2D sprite, TownLayout.Level level, Vector2 backdropSize)
            {
                if (sprite == null || level == null)
                {
                    mask = null;
                    Picture = null;
                    style.display = DisplayStyle.None;
                    return;
                }
                mask = level.DecodeMask(cell);
                maskWidth = level.Width / cell;
                maskHeight = level.Height / cell;
                Picture = sprite;
                At = new Rect(level.X / backdropSize.x, level.Y / backdropSize.y, level.Width / backdropSize.x, level.Height / backdropSize.y);
                var body = level.Body(cell);
                BodyAt = new Rect(body.x / backdropSize.x, body.y / backdropSize.y, body.width / backdropSize.x, body.height / backdropSize.y);
                style.backgroundImage = sprite;
                Position(this, level, backdropSize);
                style.display = DisplayStyle.Flex;
                life.Look();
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
