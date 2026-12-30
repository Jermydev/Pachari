using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>First the place: a tile with a picture for each, and under them the bigger things, dungeons, the tower and raids.</summary>
    public sealed partial class CombatPanel
    {
        private sealed class PlaceTile
        {
            public Button Root;
            public Image Picture;
            public Label Level, State;
        }

        // The maps hang a little crooked: how much each of them, one after the other (Painted.uss).
        private const int WaysToHang = 4;
        private static readonly Color ClosedTint = new(.5f, .46f, .42f);

        private readonly List<PlaceTile> placeTiles = new(); // in the order of "areas"
        private VisualElement placesView, enemiesView;
        private ScrollView placeList;
        private Label placeHint, dungeonsState, towerState, raidsState;
        private Image dungeonsPicture;
        private CombatAreaDefinition nextArea; // the first closed one

        /// <summary>The player wants to climb the tower, or to look for others for a raid.</summary>
        public event Action TowerWanted, RaidsWanted;
        /// <summary>How the tower and the raids stand, in a few words, and whether one can go in now.</summary>
        public Func<(string text, bool isReady)> TowerNow, RaidsNow;

        private void BuildCombatView()
        {
            areas.Clear();
            placeTiles.Clear();
            builtForLevel = combat?.CombatLevel ?? 1;
            builtForNames = StoryNames.Known;
            previousEnemy = null;
            previousEnemyHealth = -1;
            combatView.Clear();
            combatView.Add(placesView = Box("places"));
            combatView.Add(enemiesView = Box("enemies"));

            placesView.Add(Text("Where do you want to fight?", "choice-title"));
            placesView.Add(placeList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            placeList.AddToClassList("places__list");
            var grid = Box("place-grid");
            foreach (var area in database.CombatAreas)
            {
                if (area == null) continue;
                areas.Add(area);
                grid.Add(CreatePlaceTile(area, areas.Count - 1));
            }
            placeList.Add(grid);
            placeList.Add(Box("places__line"));
            placeList.Add(Text("Something bigger", "choice-title"));
            var bigger = Box("place-grid", "place-grid--bigger");
            bigger.Add(CreateBiggerTile("bigger-dungeons", "Dungeons", "A boss, and a chest at the end.",
                database.DungeonBackdrop, () => ShowDungeons(), out dungeonsState));
            bigger.Add(CreateBiggerTile("bigger-tower", "Endless Tower", "A stronger enemy on every floor. How far do you get?",
                Resources.Load<Texture2D>("Pachari/Frontier/clock_king"), () => { HideEncounters(); TowerWanted?.Invoke(); }, out towerState));
            bigger.Add(CreateBiggerTile("bigger-raids", "Raids with friends", "One huge enemy for your whole camp.",
                Resources.Load<Texture2D>("Pachari/Raids/cinderhorn"), () => { HideEncounters(); RaidsWanted?.Invoke(); }, out raidsState));
            dungeonsPicture = bigger.Q("bigger-dungeons").Q<Image>();
            placeList.Add(bigger);
            placesView.Add(placeHint = Text("", "places__hint"));
            placeList.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => FitPlaces());
            BuildEnemies();
            ShowList(shownList); // the two are new
        }

        internal static VisualElement Box(params string[] classes)
        {
            var box = new VisualElement();
            foreach (string name in classes) box.AddToClassList(name);
            return box;
        }

        internal static Label Text(string text, params string[] classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (string name in classes) label.AddToClassList(name);
            return label;
        }

        private Button CreatePlaceTile(CombatAreaDefinition area, int index)
        {
            var tile = new Button(() => { if (IsOpen(areas[index])) OpenArea(index); else TellHowItOpens(areas[index]); }) { name = "place-" + area.Id };
            tile.AddToClassList("combat-area-choice");
            tile.AddToClassList("place-tile");
            tile.AddToClassList("place-tile--hangs" + index % WaysToHang);
            var picture = new Image { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("place-tile__picture");
            PlacePictures.Show(picture, area.Id);
            picture.Add(Pin());
            var words = Box("place-tile__words");
            words.pickingMode = PickingMode.Ignore;
            words.Add(Text(area.DisplayName, "place-tile__name"));
            var level = Text("", "place-tile__level");
            var state = Text("", "place-tile__state");
            words.Add(level);
            words.Add(state);
            tile.Add(picture);
            tile.Add(words);
            tile.RegisterCallback<PointerUpEvent>(_ => secondClickUntil = Time.realtimeSinceStartup + SecondClick, TrickleDown.TrickleDown);
            // The mouse and the controller both read it under the tiles.
            tile.RegisterCallback<PointerEnterEvent>(_ => TellHowItOpens(areas[index]));
            tile.RegisterCallback<PointerLeaveEvent>(_ => TellHowItOpens(nextArea));
            tile.RegisterCallback<FocusInEvent>(_ => TellHowItOpens(areas[index]));
            placeTiles.Add(new PlaceTile { Root = tile, Picture = picture, Level = level, State = state });
            return tile;
        }

        private static VisualElement Pin()
        {
            var pin = Box("pin");
            pin.pickingMode = PickingMode.Ignore;
            return pin;
        }

        /// <summary>All maps on one wall without scrolling: as large as the page has room for. A phone has sizes of its own.</summary>
        private void FitPlaces()
        {
            float width = placeList.contentViewport.layout.width, height = placeList.contentViewport.layout.height;
            if (float.IsNaN(width) || width <= 0f || placeTiles.Count == 0) return;
            bool phone = OnPhone();
            float step = Mathf.Floor(width / MapsInARow);
            int rows = Mathf.CeilToInt(placeTiles.Count / (float)MapsInARow);
            // What stands below the maps has its height from the letters.
            float words = placeTiles[0].Level.parent.layout.height, signs = placeList.Q(className: "place-grid--bigger").layout.height;
            if (float.IsNaN(words) || float.IsNaN(signs)) return;
            float map = Mathf.Floor(Mathf.Clamp(Mathf.Min(step - MapGap, (height - signs) / rows - words - MapGap), MapLeast, MapMost));
            foreach (var tile in placeTiles)
            {
                StyleLength wide = phone ? StyleKeyword.Null : new StyleLength(step), side = phone ? StyleKeyword.Null : new StyleLength(map);
                if (tile.Root.style.width != wide) tile.Root.style.width = wide;
                if (tile.Picture.style.width == side) continue;
                (tile.Picture.style.width, tile.Picture.style.height) = (side, side);
            }
        }
        private const int MapsInARow = 6;
        private const float MapGap = 26f, MapLeast = 84f, MapMost = 190f;

        private static Button CreateBiggerTile(string name, string title, string text, Texture2D picture, Action open, out Label state)
        {
            var tile = new Button(open) { name = name };
            tile.AddToClassList("combat-area-choice");
            tile.AddToClassList("place-tile");
            tile.AddToClassList("place-tile--bigger");
            var image = new Image { image = picture, scaleMode = name == "bigger-dungeons" ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.AddToClassList("place-tile__picture");
            var words = Box("place-tile__words");
            words.pickingMode = PickingMode.Ignore;
            words.Add(Text(title, "place-tile__name"));
            words.Add(Text(text, "place-tile__text"));
            words.Add(state = Text("", "place-tile__state"));
            tile.Add(image);
            tile.Add(words);
            return tile;
        }

        private bool IsOpen(CombatAreaDefinition area) => combat != null && combat.CanEnter(area.RequiredLevel, selectedCombatSkill) && combat.Gate(area.Id).Length == 0;

        /// <summary>All that is still missing for a closed place. A level that is reached is not named.</summary>
        private string HowItOpens(CombatAreaDefinition area)
        {
            string gate = combat?.Gate(area.Id) ?? "";
            string level = combat != null && combat.CanEnter(area.RequiredLevel, selectedCombatSkill) ? "" : $"{GateWord} {CombatManager.StyleName(selectedCombatSkill)} level {area.RequiredLevel}";
            return level + (level.Length > 0 && gate.Length > 0 ? ". " : "") + gate;
        }

        /// <summary>The line under the places: how the closed one under the mouse opens, and else the first closed one.</summary>
        private void TellHowItOpens(CombatAreaDefinition area)
        {
            if (area == null || IsOpen(area)) area = nextArea;
            placeHint.text = area == null ? "" : $"{area.DisplayName}: {HowItOpens(area)}";
        }

        private void RefreshPlaces()
        {
            int last = LastArea();
            bool nextSeen = false;
            var before = nextArea;
            nextArea = areas.FirstOrDefault(a => !IsOpen(a));
            if (before != nextArea || placeHint.text.Length == 0) TellHowItOpens(nextArea);
            for (int i = 0; i < placeTiles.Count; i++)
            {
                var (tile, area) = (placeTiles[i], areas[i]);
                bool open = IsOpen(area);
                tile.Level.text = $"Level {area.RequiredLevel}";
                // The next one to open says what is missing, the others only that they are closed: the whole of it is in the line under the tiles.
                string how = open ? "" : HowItOpens(area);
                tile.State.text = open ? "Ready" : nextSeen ? "Closed" : how;
                nextSeen |= !open;
                tile.Root.tooltip = how;
                tile.Root.EnableInClassList("combat-area-choice--locked", !open);
                tile.Root.EnableInClassList("place-tile--ready", open);
                tile.Root.EnableInClassList("combat-area-choice--selected", i == last);
                tile.Picture.tintColor = open ? Color.white : ClosedTint;
            }
            SetDisplay(placeHint, nextArea != null);
            // On its sign stands the chest of the first dungeon.
            dungeonsPicture.image = !OnPhone() && database.Dungeons.FirstOrDefault(d => d?.Chest != null)?.Chest.Icon is { } chest ? chest : database.DungeonBackdrop;
            dungeonsPicture.scaleMode = dungeonsPicture.image == database.DungeonBackdrop ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit;
            bool dungeon = database.Dungeons.Any(d => d != null && IsDungeonOpen(d));
            Say(dungeonsState, (dungeon ? "Ready" : $"Needs level {database.Dungeons.Where(d => d != null).Min(d => d.RecommendedLevel)}", dungeon));
            Say(towerState, TowerNow?.Invoke() ?? ("", true));
            Say(raidsState, RaidsNow?.Invoke() ?? ("", true));
        }

        private static void Say(Label label, (string text, bool isReady) state)
        {
            label.text = state.text;
            label.parent.parent.EnableInClassList("place-tile--ready", state.isReady);
            label.parent.parent.EnableInClassList("place-tile--says", state.text.Length > 0 && state.text != "Ready");
        }

        private bool IsDungeonOpen(DungeonDefinition dungeon) => combat != null && combat.CanEnter(dungeon.RecommendedLevel, selectedCombatSkill) && combat.Gate(dungeon.Id).Length == 0;

        /// <summary>The place with the gold frame: where the player fought last, or else the last one that is open.</summary>
        private int LastArea()
        {
            int fought = combat.LastFight.enemy is { } enemy ? areas.FindIndex(a => a.Enemies.Contains(enemy)) : -1;
            return fought >= 0 && IsOpen(areas[fought]) ? fought : Mathf.Max(0, areas.FindLastIndex(IsOpen));
        }
    }
}
