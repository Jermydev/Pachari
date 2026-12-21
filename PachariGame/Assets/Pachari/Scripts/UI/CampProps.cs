using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What stands around the camp fire besides the players: the trophies that were put up. Two layers of the camp picture,
    /// one behind the flame and one in front of it, warmed by the same firelight. The places are parts of the picture's size,
    /// like the seats in camp_large_layout.json.
    /// </summary>
    public sealed class CampProps
    {
        /// <summary>The banner, the post or the stump by itself, in the order of Trophies.Places.</summary>
        internal static Texture2D StandPicture(int place) => Resources.Load<Texture2D>(Folder + Stands[place].Picture);

        private const string Folder = "Pachari/Camp/";
        private static readonly Color Dim = new(.52f, .46f, .50f), Warm = new(1f, .93f, .82f);

        /// <summary>Where a trophy stands: the foot of its stand, the stand's size in texels, and where the picture goes on it.</summary>
        private readonly struct Stand
        {
            public readonly string Picture;
            public readonly Vector2 Foot, Size;
            /// <summary>The middle of the trophy from the top of the stand, and how wide it is (parts of the stand's width).</summary>
            public readonly float Middle, Width;
            public readonly bool Front;
            public Stand(string picture, Vector2 foot, Vector2 size, float middle, float width, bool front)
            { Picture = picture; Foot = foot; Size = size; Middle = middle; Width = width; Front = front; }
        }

        // In the order of Trophies.Places.
        private static readonly Stand[] Stands =
        {
            new("trophy_banner", new Vector2(.452f, .372f), new Vector2(36, 72), .66f, .66f, false),
            new("trophy_post", new Vector2(.544f, .372f), new Vector2(36, 72), .52f, .84f, false),
            new("trophy_stump", new Vector2(.4966f, .935f), new Vector2(40, 30), -.12f, .78f, true),
        };

        private readonly struct Prop
        {
            public readonly VisualElement Element;
            public readonly Rect Place; // the foot as a part of the picture, and the size in texels
            public Prop(VisualElement element, Rect place) { Element = element; Place = place; }
        }

        private readonly List<Prop> trophies = new();
        private readonly List<Image> pictures = new();
        private string shownTrophies = "";
        private (float width, float height, float scale) size;
        private float lit = -1f;

        /// <summary>The layers of the picture this draws on.</summary>
        public VisualElement Behind { get; } = Layer("camp-props-behind");
        public VisualElement Front { get; } = Layer("camp-props-front");

        /// <summary>A trophy was clicked.</summary>
        public Action TrophyClicked { get; set; }

        private static VisualElement Layer(string name)
        {
            var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0;
            return layer;
        }

        /// <summary>Shows what is put up, one id for each place (see TrophyCatalog.Read). An empty place shows nothing at all.</summary>
        public void SetTrophies(string shown, Pachari.Skills.SkillDatabase database)
        {
            shown ??= "";
            if (shown == shownTrophies || database == null) return;
            shownTrophies = shown;
            foreach (var old in trophies) old.Element.RemoveFromHierarchy();
            trophies.Clear();
            var places = TrophyCatalog.For(database).Read(shown);
            for (int i = 0; i < places.Length; i++)
                if (places[i] != null) AddTrophy(Stands[i], places[i], MainScreenController.PictureOf(places[i].Picture, database));
            Forget();
        }

        private void AddTrophy(Stand stand, Trophy trophy, Texture2D picture)
        {
            var element = new VisualElement { name = "camp-" + stand.Picture, tooltip = $"{trophy.Name}\n{trophy.How}" };
            element.style.position = Position.Absolute;
            element.RegisterCallback<ClickEvent>(_ => TrophyClicked?.Invoke());
            element.Add(Drawn(Resources.Load<Texture2D>(Folder + stand.Picture), 0, 0, 100, 100));
            float height = stand.Width * stand.Size.x / stand.Size.y * 100f;
            element.Add(Drawn(picture, 50f - stand.Width * 50f, stand.Middle * stand.Size.x / stand.Size.y * 100f - height / 2f, stand.Width * 100f, height));
            (stand.Front ? Front : Behind).Add(element);
            trophies.Add(new Prop(element, new Rect(stand.Foot, stand.Size)));
        }

        // Places in percent of its parent.
        private static Image Drawn(Texture2D texture, float left, float top, float width, float height)
        {
            var image = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.style.position = Position.Absolute;
            image.style.left = Length.Percent(left);
            image.style.top = Length.Percent(top);
            image.style.width = Length.Percent(width);
            image.style.height = Length.Percent(height);
            return image;
        }

        // Something new stands there: it needs its place and its light.
        private void Forget()
        {
            pictures.Clear();
            Behind.Query<Image>().ForEach(pictures.Add);
            Front.Query<Image>().ForEach(pictures.Add);
            float last = lit;
            lit = -1f;
            if (last >= 0f) Light(last);
            Arrange(size.width, size.height, size.scale);
        }

        /// <summary>Puts everything where it belongs in a picture of this size.</summary>
        public void Arrange(float width, float height, float scale)
        {
            size = (width, height, scale);
            if (width <= 0f) return;
            foreach (var prop in trophies)
            {
                var place = prop.Place;
                prop.Element.style.width = place.width * scale;
                prop.Element.style.height = place.height * scale;
                prop.Element.style.left = place.x * width - place.width * scale / 2f;
                prop.Element.style.top = place.y * height - place.height * scale;
            }
        }

        /// <summary>The firelight on them, in steps so that nothing is drawn again without need.</summary>
        public void Light(float intensity)
        {
            float level = Mathf.Round(Mathf.Clamp01(intensity) * 10f) / 10f;
            if (Mathf.Approximately(level, lit)) return;
            lit = level;
            var tint = Color.Lerp(Dim, Warm, .35f + .65f * level);
            foreach (var picture in pictures) picture.tintColor = tint;
        }
    }
}
