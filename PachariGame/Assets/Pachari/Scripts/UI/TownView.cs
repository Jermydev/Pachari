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
    public class TownView : IDisposable
    {
        private static readonly Color HoverTint = new Color32(245, 207, 120, 255);
        private static readonly Color SelectedTint = Color.white;

        private readonly VisualElement root;
        private readonly VisualElement host;
        private readonly VisualElement stage;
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
        private readonly HashSet<string> reportedMissing = new();
        private readonly EventCallback<GeometryChangedEvent> onGeometryChanged;

        private const float CardGap = 12f;
        private const float SmallWidth = 1400f, SmallPicture = 900f;
        /// <summary>The part of the picture from the highest roof with its name to the road below the lowest house.</summary>
        private const float BuildingsHeight = 0.75f;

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
        /// <summary>Width the rebuild panel covers on one side, so the card stays clear of it.</summary>
        private float reserved;
        private bool reservedLeft;
        private bool isSmallPicture;

        public void SetReserved(float width, bool onLeft)
        {
            reserved = Mathf.Max(0f, width);
            reservedLeft = onLeft;
            RefreshInfo();
        }

        /// <summary>The building stands in the right part of the picture, so its panel belongs on the left. A wide panel covers more than the free side has.</summary>
        public bool IsOnRight(string id, bool widePanel = false) => buildings.TryGetValue(id ?? "", out var element)
            && element.Entry.Get(LevelOf(id)) is { } entry && (entry.X + entry.Width / 2f) / size.x > (widePanel ? 0.5f : 0.58f);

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
            title = root.Q(className: "town__header")?.Q<Label>(className: "detail__name");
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
            stage.Add(board); // in the light of the fire, whatever the night is like
            stage.Add(life);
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

        /// <summary>What hangs on the notice board: a few words under its name, and the whole of it for its card.</summary>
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
                tag.Text = isSmallPicture ? "Board" : boardTag.Length == 0 ? TownBoard.Title : $"{TownBoard.Title}\n<size=82%>{boardTag}</size>"; // on a phone there is no room for more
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
            const float edge = 7f, gap = 4f; // a mark reaches a little over the tag
            float cropped = Mathf.Max(0f, picture - area) / 2f;
            var placed = new List<(Tag tag, Rect at)>();
            foreach (var tag in tags.Values)
                if (tag.layout.width > 0f && tag.style.display != DisplayStyle.None)
                    placed.Add((tag, new Rect(tag.At.x * picture - tag.layout.width / 2f, tag.At.y * high + (tag.IsBelow ? 4f : -4f - tag.layout.height), tag.layout.width, tag.layout.height)));
            // A few rounds: what makes room for one may come too near to the next, and at the edge only one of two can move.
            for (int round = 0; round < 8; round++)
            {
                bool moved = false;
                for (int i = 0; i < placed.Count; i++)
                    for (int k = i + 1; k < placed.Count; k++)
                    {
                        var (a, b) = (placed[i].at, placed[k].at);
                        if (a.yMin >= b.yMax + gap || b.yMin >= a.yMax + gap) continue;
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
                    placed[i] = (placed[i].tag, at);
                }
                if (!moved) break;
            }
            foreach (var (tag, at) in placed) tag.style.marginLeft = Mathf.Round(at.x - (tag.At.x * picture - at.width / 2f));
            clearing ??= stage.schedule.Execute(KeepEyesClear); // the names get their new places first
            clearing.ExecuteLater(60);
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
            }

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
