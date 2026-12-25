using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What stands and sits around the camp fire besides the players: the trophies that were put up and the companions. Two layers of the camp picture,
    /// one behind the flame and one in front of it, warmed by the same firelight. The places are parts of the picture's size,
    /// like the seats in camp_large_layout.json.
    /// </summary>
    public sealed class CampProps
    {
        /// <summary>The banner, the post or the stump by itself, in the order of Trophies.Places.</summary>
        internal static Texture2D StandPicture(int place) => Resources.Load<Texture2D>(Folder + Stands[place].Picture);

        private const string Folder = "Pachari/Camp/";
        private static readonly Color Warm = new(1f, .93f, .82f);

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

        /// <summary>A place for a companion to sit, for its feet. Some are hidden behind a player of the front row, who then takes the place.</summary>
        private readonly struct Spot
        {
            public readonly Vector2 Foot;
            public readonly int Seat;
            public Spot(float x, float y, int seat = -1) { Foot = new Vector2(x, y); Seat = seat; }
        }

        // The best ones first: close to the fire, then around it.
        private static readonly Spot[] Spots =
        {
            new(.440f, .690f), new(.552f, .695f), new(.359f, .605f, 2), new(.640f, .610f, 3), new(.428f, .880f), new(.567f, .885f),
            new(.712f, .585f, 3), new(.290f, .585f, 2), new(.385f, .965f), new(.612f, .970f), new(.819f, .600f), new(.206f, .565f),
            new(.867f, .690f), new(.742f, .890f), new(.140f, .645f), new(.250f, .965f),
        };
        /// <summary>How many companions have room when nobody else is there.</summary>
        public static int MostPets => Spots.Length;
        private const float FireX = .4979f;

        private readonly struct Prop
        {
            public readonly VisualElement Element;
            public readonly Rect Place; // the foot as a part of the picture, and the size in texels
            public Prop(VisualElement element, Rect place) { Element = element; Place = place; }
        }

        /// <summary>The picture of a companion and what it does now.</summary>
        private sealed class Living
        {
            public Image Picture;
            public bool Mirrored;
            public Pachari.Camp.CampPetLife Life;
            public (Vector2 scale, float lift, float lean) Drawn = (Vector2.zero, 0f, 0f);
        }

        private const float PetFeet = .94f; // from the top of its picture: it breathes, ducks and leans around this
        private readonly List<Living> living = new();
        private readonly List<Prop> trophies = new(), pets = new();
        private readonly List<Image> pictures = new();
        private string shownTrophies = "", shownPets = "";
        private (float width, float height, float scale) size;
        private float lit = -1f;

        /// <summary>The layers of the picture this draws on.</summary>
        public VisualElement Behind { get; } = Layer("camp-props-behind");
        public VisualElement Front { get; } = Layer("camp-props-front");

        /// <summary>The soft shadow under what sits on the ground.</summary>
        public Texture2D Shadow { get; set; }

        /// <summary>A trophy was clicked.</summary>
        public Action TrophyClicked { get; set; }
        /// <summary>A companion was clicked.</summary>
        public Action PetClicked { get; set; }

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
            Settle();
        }

        private void AddTrophy(Stand stand, Trophy trophy, Texture2D picture)
        {
            var element = new VisualElement { name = "camp-" + stand.Picture, tooltip = $"{trophy.Name}\n{(trophy.Told.Length > 0 ? trophy.Told : trophy.How)}", userData = stand.Foot.y };
            element.style.position = Position.Absolute;
            element.RegisterCallback<ClickEvent>(_ => TrophyClicked?.Invoke());
            element.Add(Drawn(Resources.Load<Texture2D>(Folder + stand.Picture), 0, 0, 100, 100));
            float height = stand.Width * stand.Size.x / stand.Size.y * 100f;
            element.Add(Drawn(picture, 50f - stand.Width * 50f, stand.Middle * stand.Size.x / stand.Size.y * 100f - height / 2f, stand.Width * 100f, height));
            (stand.Front ? Front : Behind).Add(element);
            trophies.Add(new Prop(element, new Rect(stand.Foot, stand.Size)));
        }

        /// <summary>
        /// Shows the companions the player has found, in the order they came, each as big as it has grown. All of them as long as
        /// there is room; with more players at the fire there are fewer places, and the newest ones stay.
        /// </summary>
        public void SetPets(Companions companions, Func<int, bool> seatTaken)
        {
            var found = companions == null ? new List<Companion>() : companions.FoundIds.Select(CompanionCatalog.Find).Where(p => p != null).ToList();
            var free = Spots.Where(s => s.Seat < 0 || !seatTaken(s.Seat)).ToList();
            string key = string.Join(",", found.Select(p => p.SkillId + companions.StageOf(p.Id))) + string.Concat(Enumerable.Range(0, Pachari.Camp.CampSeats.Count).Select(seatTaken));
            if (key == shownPets) return;
            shownPets = key;
            foreach (var old in pets) old.Element.RemoveFromHierarchy();
            pets.Clear();
            living.Clear();
            // Everyone keeps their place when another one comes, and one too many takes the place of the oldest.
            for (int i = Mathf.Max(0, found.Count - free.Count); i < found.Count; i++) AddPet(found[i], companions, free[i % free.Count]);
            Settle();
        }

        private void AddPet(Companion pet, Companions companions, Spot spot)
        {
            int stage = companions.StageOf(pet.Id);
            var element = new VisualElement { name = "camp-" + pet.Id, tooltip = $"{pet.Name} the {companions.KindOf(pet)}", userData = spot.Foot.y };
            element.style.position = Position.Absolute;
            element.RegisterCallback<ClickEvent>(_ => PetClicked?.Invoke());
            var shadow = Drawn(Shadow, 8, 80, 84, 24);
            shadow.scaleMode = ScaleMode.StretchToFill;
            element.Add(shadow);
            var picture = Drawn(CompanionArt.Icon(pet, stage), 0, 0, 100, 100);
            picture.usageHints = UsageHints.DynamicTransform;
            picture.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(PetFeet * 100f));
            var alive = new Living { Picture = picture, Mirrored = spot.Foot.x < FireX, Life = new Pachari.Camp.CampPetLife(pet.Id.GetHashCode()) }; // they look to the left in their pictures: now to the fire
            living.Add(alive);
            Show(alive, Pachari.Camp.CampPetLife.Still);
            element.Add(picture);
            float texels = Mathf.Lerp(20f, 28f, Mathf.InverseLerp(.56f, .96f, spot.Foot.y)) * (stage == CompanionGrowth.Grown ? 1.2f : stage == CompanionGrowth.Young ? 1.08f : .95f);
            Front.Add(element);
            pets.Add(new Prop(element, new Rect(spot.Foot, new Vector2(texels, texels))));
        }

        /// <summary>The companions live on for this long. Without <paramref name="moves"/> they sit quite still.</summary>
        public void Move(float seconds, bool moves)
        {
            foreach (var pet in living) Show(pet, moves ? pet.Life.Update(seconds) : Pachari.Camp.CampPetLife.Still);
        }

        // Only the way the picture is put there changes, so nothing is laid out or drawn anew for it.
        private static void Show(Living pet, Pachari.Camp.CampPetLife.Pose pose)
        {
            bool mirrored = pet.Mirrored != pose.Turned;
            var next = (scale: new Vector2(Fine(pose.Wide) * (mirrored ? -1f : 1f), Fine(pose.High)), lift: Fine(pose.Lift), lean: Mathf.Round(pose.Lean * 20f) / 20f * (mirrored ? 1f : -1f));
            if (next == pet.Drawn) return;
            var style = pet.Picture.style;
            if (next.scale != pet.Drawn.scale) style.scale = new Scale(new Vector3(next.scale.x, next.scale.y, 1f));
            if (next.lift != pet.Drawn.lift) style.translate = new Translate(0f, Length.Percent(-next.lift * 100f));
            if (next.lean != pet.Drawn.lean) style.rotate = new Rotate(next.lean);
            pet.Drawn = next;

            static float Fine(float v) => Mathf.Round(v * 1000f) / 1000f;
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

        // Something new is there: it needs its place and its light, and what is closer to the player is drawn over the rest.
        private void Settle()
        {
            Front.Sort((a, b) => ((float)a.userData).CompareTo((float)b.userData));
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
            foreach (var prop in trophies.Concat(pets))
            {
                var place = prop.Place;
                prop.Element.style.width = place.width * scale;
                prop.Element.style.height = place.height * scale;
                prop.Element.style.left = place.x * width - place.width * scale / 2f;
                prop.Element.style.top = place.y * height - place.height * scale;
            }
        }

        /// <summary>The firelight on them: always the same warm colour, only its strength changes. In fine steps, so nothing is drawn again without need.</summary>
        public void Light(float intensity)
        {
            float level = Mathf.Round(Mathf.Clamp01(intensity) * 32f) / 32f;
            if (Mathf.Approximately(level, lit)) return;
            lit = level;
            var tint = Warm * Mathf.Lerp(.68f, 1f, level);
            tint.a = 1f;
            foreach (var picture in pictures) picture.tintColor = tint;
        }
    }
}
