using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// What stands and sits around the camp fire besides the players: the trophies that were put up, and beside each player the companion they chose. Two layers of the camp picture,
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

        /// <summary>
        /// Where the companion of a seat is, close beside its player: on the ground behind the end of the log. At the back it is the outer end, where
        /// neither the flame nor a trophy is behind it, in front the end toward the fire. This is the edge of the log there, and CampLogs hides
        /// what is below it.
        /// </summary>
        private static readonly Vector2[] PetPlaces = { new(.2698f, .432f), new(.7417f, .437f), new(.3927f, .704f), new(.591f, .704f) };
        /// <summary>So much of its height a companion is below the edge of the log; the one that flies only touches it.</summary>
        private const float BehindLog = .26f, InTheAir = .04f;
        private const string Flies = "magic";
        private const float BackPetSize = 22f, FrontPetSize = 26f; // texels, like the players of the row
        private const float BackPetLight = .84f; // further from the fire
        private const float FireX = .4979f;
        private static bool IsFrontSeat(int seat) => seat >= 2;

        private readonly struct Prop
        {
            public readonly VisualElement Element;
            public readonly Rect Place; // the foot as a part of the picture, and the size in texels
            public readonly float Down; // the foot is so many texels lower
            public Prop(VisualElement element, Rect place, float down = 0f) { Element = element; Place = place; Down = down; }
        }

        /// <summary>A companion at its place, and what it does now.</summary>
        private sealed class Living
        {
            public string Shown;
            /// <summary>The player it belongs to; 0 for the player's own.</summary>
            public ulong Owner;
            public Prop Prop;
            public VisualElement Body;
            public bool Mirrored;
            public Pachari.Camp.CampPetLife Life;
            public (Vector2 scale, float lift, float lean) Drawn = (Vector2.zero, 0f, 0f);
        }

        private const float PetFeet = .94f; // from the top of its picture: it breathes, ducks and leans around this
        private readonly Living[] pets = new Living[PetPlaces.Length];
        private readonly List<Prop> trophies = new();
        private readonly List<(Image image, float share)> pictures = new();
        private string shownTrophies = "";
        private (float width, float height, float scale) size;
        private float lit = -1f;

        /// <summary>The layers of the picture this draws on.</summary>
        public VisualElement Behind { get; } = Layer("camp-props-behind");
        public VisualElement Front { get; } = Layer("camp-props-front");

        /// <summary>The soft shadow under what sits on the ground.</summary>
        public Texture2D Shadow { get; set; }

        /// <summary>A trophy was clicked.</summary>
        public Action TrophyClicked { get; set; }
        /// <summary>A companion was clicked: the player it belongs to, 0 for the player's own.</summary>
        public Action<ulong> PetClicked { get; set; }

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
            var wood = Resources.Load<Texture2D>(Folder + stand.Picture);
            var woodGlow = new CampGlow(stand.Size);
            element.Add(woodGlow);
            element.Add(Drawn(wood, 0, 0, 100, 100));
            float height = stand.Width * stand.Size.x / stand.Size.y * 100f;
            var shown = Drawn(picture, 50f - stand.Width * 50f, stand.Middle * stand.Size.x / stand.Size.y * 100f - height / 2f, stand.Width * 100f, height);
            // Its light goes behind the stand, so that it is seen only where the trophy reaches over the edge.
            var place = new VisualElement { pickingMode = PickingMode.Ignore };
            (place.style.position, place.style.left, place.style.top, place.style.width, place.style.height) = (Position.Absolute, shown.style.left, shown.style.top, shown.style.width, shown.style.height);
            var glow = new CampGlow(Vector2.one * stand.Width * stand.Size.x);
            place.Add(glow);
            element.Insert(0, place);
            element.Add(shown);
            new CampGlow.Watch(on => { woodGlow.Light(on, wood); glow.Light(on, picture); }).Over(element);
            (stand.Front ? Front : Behind).Add(element);
            trophies.Add(new Prop(element, new Rect(stand.Foot, stand.Size)));
        }

        /// <summary>Shows beside each player the one companion they chose (see Companions.CampText), as big as it has grown.</summary>
        public void SetPets(IReadOnlyList<Pachari.Camp.CampMember> members)
        {
            bool changed = false;
            for (int seat = 0; seat < pets.Length; seat++)
            {
                string shown = "";
                ulong owner = 0;
                foreach (var member in members)
                    if (member.Seat == seat && !string.IsNullOrEmpty(member.Pet)) (shown, owner) = (member.Pet, member.IsLocal ? 0 : member.Id);
                if (pets[seat] is { } old)
                {
                    if (old.Shown == shown && old.Owner == owner) continue; // it goes on with what it does
                    old.Prop.Element.RemoveFromHierarchy();
                    pets[seat] = null;
                    changed = true;
                }
                var (pet, stage) = Companions.ReadCampText(shown);
                if (pet == null) continue;
                pets[seat] = AddPet(pet, stage, seat, shown, owner);
                changed = true;
            }
            if (changed) Settle();
        }

        private Living AddPet(Companion pet, int stage, int seat, string shown, ulong owner)
        {
            var foot = PetPlaces[seat];
            var element = new VisualElement { name = "camp-" + pet.Id, tooltip = $"{pet.Name} the {CompanionGrowth.KindAt(pet, stage)}", userData = foot.y };
            element.style.position = Position.Absolute;
            element.RegisterCallback<ClickEvent>(_ => PetClicked?.Invoke(owner));
            bool front = IsFrontSeat(seat), flies = pet.SkillId == Flies;
            if (!flies) // nobody sees the ground under one in the air: it is behind the log
            {
                var shadow = Drawn(Shadow, 8, 80, 84, 24);
                shadow.scaleMode = ScaleMode.StretchToFill;
                element.Add(shadow);
            }
            // The picture and the light behind it move together.
            var body = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            body.style.position = Position.Absolute;
            body.style.left = body.style.top = body.style.right = body.style.bottom = 0;
            body.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(PetFeet * 100f));
            element.Add(body);
            float texels = (front ? FrontPetSize : BackPetSize) * (stage == CompanionGrowth.Grown ? 1.2f : stage == CompanionGrowth.Young ? 1.08f : .95f);
            (front ? Front : Behind).Add(element);
            var icon = CompanionArt.Icon(pet, stage);
            var glow = new CampGlow(new Vector2(texels, texels));
            body.Add(glow);
            body.Add(Drawn(icon, 0, 0, 100, 100));
            var living = new Living
            {
                Shown = shown, Owner = owner, Body = body, Prop = new Prop(element, new Rect(foot, new Vector2(texels, texels)), texels * (flies ? InTheAir : BehindLog)),
                Mirrored = foot.x < FireX, // they look to the left in their pictures: now to the fire
                Life = new Pachari.Camp.CampPetLife(pet.Id.GetHashCode() + seat),
            };
            Show(living, Pachari.Camp.CampPetLife.Still);
            new CampGlow.Watch(on =>
            {
                glow.Light(on, icon);
                if (on && GameSettings.ScreenEffects) living.Life.Greet(); // it is glad of the visit
            }).Over(element);
            return living;
        }

        /// <summary>The companions live on for this long. Without <paramref name="moves"/> they sit quite still.</summary>
        public void Move(float seconds, bool moves)
        {
            foreach (var pet in pets) if (pet != null) Show(pet, moves ? pet.Life.Update(seconds) : Pachari.Camp.CampPetLife.Still);
        }

        // Only the way the picture is put there changes, so nothing is laid out or drawn anew for it.
        private static void Show(Living pet, Pachari.Camp.CampPetLife.Pose pose)
        {
            bool mirrored = pet.Mirrored != pose.Turned;
            var next = (scale: new Vector2(Fine(pose.Wide) * (mirrored ? -1f : 1f), Fine(pose.High)), lift: Fine(pose.Lift), lean: Mathf.Round(pose.Lean * 20f) / 20f * (mirrored ? 1f : -1f));
            if (next == pet.Drawn) return;
            var style = pet.Body.style;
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
            Behind.Sort((a, b) => ((float)a.userData).CompareTo((float)b.userData));
            Front.Sort((a, b) => ((float)a.userData).CompareTo((float)b.userData));
            pictures.Clear();
            foreach (var trophy in trophies) trophy.Element.Query<Image>().ForEach(i => pictures.Add((i, 1f)));
            for (int seat = 0; seat < pets.Length; seat++)
            {
                float share = IsFrontSeat(seat) ? 1f : BackPetLight;
                pets[seat]?.Prop.Element.Query<Image>().ForEach(i => pictures.Add((i, share)));
            }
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
            foreach (var prop in trophies.Concat(pets.Where(p => p != null).Select(p => p.Prop)))
            {
                var place = prop.Place;
                prop.Element.style.width = place.width * scale;
                prop.Element.style.height = place.height * scale;
                prop.Element.style.left = place.x * width - place.width * scale / 2f;
                prop.Element.style.top = place.y * height + (prop.Down - place.height) * scale;
            }
        }

        /// <summary>The firelight on them: always the same warm colour, only its strength changes. In fine steps, so nothing is drawn again without need.</summary>
        public void Light(float intensity)
        {
            float level = Mathf.Round(Mathf.Clamp01(intensity) * 32f) / 32f;
            if (Mathf.Approximately(level, lit)) return;
            lit = level;
            var tint = Warm * Mathf.Lerp(.68f, 1f, level);
            foreach (var (image, share) in pictures) image.tintColor = new Color(tint.r * share, tint.g * share, tint.b * share);
        }
    }
}
