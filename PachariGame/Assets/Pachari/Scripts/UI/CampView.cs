using System;
using System.Collections.Generic;
using Pachari.Camp;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The camp screen: a pixel-art camp fire with four log seats where the players in the
    /// lobby sit. The picture fills the whole screen part: it is scaled until it covers it and what sticks out is cut off, never
    /// stretched, and everything else is placed on it through camp_large_layout.json.
    /// Animated here, all from one <see cref="FireFlicker"/>: the flame, the firelight on the
    /// ground (<see cref="CampLight"/>, warm shades over the picture) and the light and shadow on the players.
    /// Each player keeps their seat's colour and tag: P1 white, P2 blue, P3 red, P4 green.
    /// </summary>
    public class CampView : IDisposable
    {
        public const int SeatCount = CampSeats.Count;
        private const long FrameMs = 33; // ~30 fps drawing; the flames themselves move at PixelFire.StepInterval
        /// <summary>The fire's light centre sits this many texels above its base.</summary>
        private const float FireLightHeight = 22f;
        /// <summary>A front-row name tag starts this many texels below the seat, clear of the figure.</summary>
        private const float FrontTagDrop = 26f;

        private sealed class SeatView
        {
            public CampLayout.Seat Data;
            public FireLitFigure Figure;
            public int Character = -1;
            public VisualElement Contact;
            public Label Name, You, Level, Title, Work;
            /// <summary>Holds the wooden sign with the name, what they are doing under it, and the badges.</summary>
            public readonly VisualElement Tag = new() { pickingMode = PickingMode.Ignore }, Badges = new() { pickingMode = PickingMode.Ignore };
            /// <summary>"+5% XP" under the sign while they do the same skill as somebody else.</summary>
            public VisualElement Together;
            public Label TogetherText;
            public Label Empty;
            public Label Bubble;
            public Image BubblePicture;
            public IVisualElementScheduledItem BubbleHide;
            public ulong Id;
            public bool Occupied;
            /// <summary>The mouse is on the player or on their sign: a click on either opens the same page, so both light up.</summary>
            public CampGlow.Watch Watch;
            /// <summary>How wide the sign was when it got its place.</summary>
            public float PlacedWidth, PlacedHeight;
            /// <summary>Wears something, so the name tag above the head moves up to make room.</summary>
            public bool Dressed;
        }

        private readonly VisualElement root;
        private readonly VisualElement host;
        private readonly VisualElement stage;
        private readonly Label missingArt;
        private readonly Label count, note;
        private readonly CampLayout layout;
        private readonly PixelFire fire;
        private readonly FireFlicker flicker = new();
        private readonly CampLight light = new();
        private readonly Image fireImage;
        // The shades over the picture (around the fire, left, right, at the lantern) and the opacity last set on each, to skip repeats.
        private readonly Image[] shades = new Image[4];
        private readonly float[] shadeOpacity = { -1f, -1f, -1f, -1f };
        private readonly Image fireFront, fireFrontLit;
        private readonly CampLogs[] logs; // at the back and in front
        private Texture2D contactMap;
        private readonly SeatView[] seats = new SeatView[SeatCount];
        private readonly IVisualElementScheduledItem ticker;
        private readonly EventCallback<GeometryChangedEvent> onGeometryChanged;
        private float scale = 1;
        private float woodOpacity = -1f;

        /// <summary>The trophies and companions at the fire.</summary>
        public CampProps Props { get; } = new();

        public int MemberCount { get; private set; }

        private readonly CampArt art;

        public CampView(VisualElement root, CampArt art)
        {
            this.root = root;
            count = root.Q<Label>("camp-count");
            note = root.Q<Label>("camp-note");
            host = root.Q("camp-stage-host");

            if (art == null || !art.IsComplete)
            {
                missingArt = new Label("Camp art is missing. Run Pachari/Update Main Screen Scene.");
                host.Add(missingArt);
                return;
            }

            this.art = art;
            layout = CampLayout.Parse(art.layout.text);
            stage = new VisualElement { name = "camp-stage", pickingMode = PickingMode.Ignore };
            stage.AddToClassList("camp-stage");
            stage.style.backgroundImage = art.lightCenter;
            host.Add(stage);

            // Firelight on the ground: the picture is in full firelight, and these shades take some of it away while the flame is low.
            var dark = new[] { CampLight.Paint(CampLight.AroundAt, "CampShadeAround"), CampLight.Paint(CampLight.LeftAt, "CampShadeLeft"),
                CampLight.Paint(CampLight.RightAt, "CampShadeRight"), CampLight.Paint(CampLight.LanternAt, "CampShadeLantern") };
            for (int i = 0; i < shades.Length; i++) stage.Add(shades[i] = FullStageLayer(dark[i]));
            var picture = new Vector2(layout.Width, layout.Height);
            logs = new[] { new CampLogs(false, art.lightCenter, dark, picture), new CampLogs(true, art.lightCenter, dark, picture) };

            fire = new PixelFire(fine: true) { StepInterval = 0.055f };
            fireImage = new Image { image = fire.Texture, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };

            // Shuffle once per camp; refreshing names and activity must not swap outfits.
            // Soft occlusion under the seated figure, shared across all four logs.
            contactMap = new Texture2D(64, 20, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < contactMap.height; y++)
            for (int x = 0; x < contactMap.width; x++)
            {
                float dx = (x - 31.5f) / 32f, dy = (y - 9.5f) / 10f;
                float shade = Mathf.Clamp01(1f - dx * dx - dy * dy);
                contactMap.SetPixel(x, y, new Color(.035f, .016f, .025f, .87f * shade * shade));
            }
            contactMap.Apply(false, true);
            Props.Shadow = contactMap;
            foreach (var data in layout.seats)
            {
                if (data.index < 0 || data.index >= SeatCount) continue;
                var seat = new SeatView
                {
                    Data = data,
                    Figure = new FireLitFigure(),
                    Contact = new VisualElement { pickingMode = PickingMode.Ignore },
                    Name = new Label(), You = new Label("(you)"), Level = new Label(), Title = new Label(), Work = new Label(),
                    Empty = new Label("Empty seat"),
                    Bubble = new Label(),
                };
                seat.Contact.style.position = Position.Absolute;
                seat.Contact.style.backgroundImage = new StyleBackground(contactMap);
                var sign = new VisualElement { pickingMode = PickingMode.Ignore };
                sign.AddToClassList("camp-sign");
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.AddToClassList("camp-sign__line");
                foreach (var (label, style) in new[] { (seat.Name, "camp-sign__name"), (seat.You, "camp-sign__name"), (seat.Level, "camp-sign__level"), (seat.Title, "camp-sign__title"), (seat.Work, "camp-sign__work") })
                {
                    label.AddToClassList(style);
                    label.pickingMode = PickingMode.Ignore;
                    label.enableRichText = false; // names come from other players
                }
                seat.You.AddToClassList("camp-sign__you");
                line.Add(seat.Name);
                line.Add(seat.You); // on its own, so a long name never cuts it off
                line.Add(seat.Level);
                sign.Add(line);
                sign.Add(seat.Title);
                seat.Badges.AddToClassList("camp-badges");
                seat.Tag.AddToClassList("camp-tag");
                seat.Tag.EnableInClassList("camp-tag--below", data.front);
                // Measured against the width it was placed for: at another place the same sign can be a pixel wider or narrower, and
                // moving it for that would never end.
                seat.Tag.RegisterCallback<GeometryChangedEvent>(e =>
                {
                    bool wider = (clearLeft > 0f || clearRight > 0f) && Mathf.Abs(e.newRect.width - seat.PlacedWidth) > SignRounding;
                    bool taller = seat.Data.front && Mathf.Abs(e.newRect.height - seat.PlacedHeight) > SignRounding;
                    if (wider || taller) Arrange();
                });
                if (!data.front) seat.Tag.Add(seat.Badges);
                seat.Tag.Add(sign);
                seat.Tag.Add(seat.Work);
                seat.Tag.Add(TogetherMark(seat));
                if (data.front) seat.Tag.Add(seat.Badges);
                seat.Empty.AddToClassList("camp-empty");
                seat.Empty.pickingMode = PickingMode.Ignore;
                seat.Bubble.AddToClassList("camp-bubble");
                seat.Bubble.pickingMode = PickingMode.Ignore;
                seat.Bubble.enableRichText = false;
                seat.BubblePicture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                seat.BubblePicture.AddToClassList("camp-bubble__picture");
                seat.Bubble.Add(seat.BubblePicture);
                seat.Bubble.style.display = DisplayStyle.None;
                MainScreenController.MakeFriendLink(seat.Figure, () => MemberClicked?.Invoke(seat.Id));
                MainScreenController.MakeFriendLink(seat.Tag, () => MemberClicked?.Invoke(seat.Id));
                seat.Figure.focusable = false; // the sign is enough for the keyboard and controller
                seat.Figure.RemoveFromClassList("friend-link");
                seat.Watch = new CampGlow.Watch(on =>
                {
                    seat.Figure.Glows = on;
                    seat.Tag.EnableInClassList("camp-tag--lit", on);
                });
                seat.Watch.Over(seat.Figure);
                seat.Watch.Over(seat.Tag);
                seats[data.index] = seat;
            }

            // Draw order: back row behind the fire, front row in front of it, labels on top.
            // The companions of each row stand behind its logs, and the players sit on them.
            stage.Add(Props.Behind);
            AddRow(false);
            stage.Add(fireImage);
            // What stands in front of the flame (front firewood, near embers) is drawn over it,
            // so the fire burns inside the wood instead of floating on top of the picture.
            fireFront = FullStageLayer(art.fireFront);
            fireFrontLit = FullStageLayer(art.fireFrontLit);
            stage.Add(fireFront);
            stage.Add(fireFrontLit);
            stage.Add(Props.Front);
            AddRow(true);
            foreach (var seat in seats)
            {
                if (seat == null) continue;
                stage.Add(seat.Empty);
                stage.Add(seat.Tag);
                stage.Add(seat.Bubble);
            }

            onGeometryChanged = _ => Arrange();
            host.RegisterCallback(onGeometryChanged);
            ticker = stage.schedule.Execute(t => Tick(t.deltaTime / 1000f)).Every(FrameMs);
            ticker.Pause();
            Tick(FrameMs / 1000f);
            SetMembers(Array.Empty<CampMember>());
        }

        private void AddRow(bool front)
        {
            stage.Add(logs[front ? 1 : 0]);
            foreach (var seat in seats) if (seat != null && seat.Data.front == front) stage.Add(seat.Contact);
            foreach (var seat in seats) if (seat != null && seat.Data.front == front) stage.Add(seat.Figure);
        }

        /// <summary>Shows a short reaction above a seat for a few seconds: its picture, or the words if there is none.</summary>
        public void ShowReaction(int seatIndex, string text, Texture2D picture = null)
        {
            if (seatIndex < 0 || seatIndex >= seats.Length || seats[seatIndex] == null || string.IsNullOrEmpty(text)) return;
            var seat = seats[seatIndex];
            seat.Bubble.text = picture != null ? "" : text;
            seat.Bubble.EnableInClassList("camp-bubble--picture", picture != null);
            seat.BubblePicture.image = picture;
            seat.BubblePicture.style.display = picture != null ? DisplayStyle.Flex : DisplayStyle.None;
            seat.Bubble.style.display = DisplayStyle.Flex;
            seat.BubbleHide?.Pause();
            seat.BubbleHide = seat.Bubble.schedule.Execute(() => seat.Bubble.style.display = DisplayStyle.None);
            seat.BubbleHide.StartingIn(3000);
        }

        public bool Visible
        {
            get => root.style.display != DisplayStyle.None;
            set
            {
                root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (ticker == null) return;
                if (value) ticker.Resume();
                else ticker.Pause();
            }
        }

        /// <summary>A player at the fire was clicked.</summary>
        public System.Action<ulong> MemberClicked { get; set; }

        /// <summary>The game data, for the names and pictures of titles.</summary>
        public Pachari.Skills.SkillDatabase Database { get; set; }

        /// <summary>Puts each player in their own seat; unused seats show as empty.</summary>
        public void SetMembers(IReadOnlyList<CampMember> members)
        {
            MemberCount = Mathf.Min(members.Count, SeatCount);
            count.text = $"{MemberCount} / {SeatCount} at the fire";
            note.text = MemberCount >= 2
                ? "You can trade now. The Party button takes you to raids and dungeons together."
                : "Trading, raids and dungeons together need 2 or more players in your camp.";
            if (stage == null) return;

            Props.SetPets(members);
            for (int i = 0; i < SeatCount; i++)
            {
                var seat = seats[i];
                if (seat == null) continue;
                CampMember member = default;
                seat.Occupied = false;
                foreach (var m in members)
                    if (m.Seat == i) { member = m; seat.Occupied = true; break; }
                SetDisplay(seat.Figure, seat.Occupied);
                SetDisplay(seat.Contact, seat.Occupied);
                SetDisplay(seat.Tag, seat.Occupied);
                SetDisplay(seat.Empty, !seat.Occupied);
                if (!seat.Occupied) { seat.Watch.Clear(); continue; }
                seat.Id = member.Id;
                int character = CharacterFor(member.Style, member.Level);
                if (character != seat.Character)
                {
                    var data = seat.Data;
                    bool mirror = data.pos[0] > layout.fire[0];
                    string view = data.front ? "rear" : "near";
                    var sprite = Resources.Load<Texture2D>($"Pachari/CampSeats/{view}_{character}")
                        ?? (data.front ? art.figureBack : art.figureFront);
                    if (data.front && sprite != null) sprite = LogSeat.Seated(sprite, character, mirror); // the log hides the legs
                    var direction = DirectionToFire(data);
                    if (mirror) direction.x = -direction.x;
                    seat.Figure.style.scale = new Scale(new Vector3(mirror ? -1 : 1, 1, 1));
                    seat.Figure.SetSprite(sprite, direction, !data.front);
                    seat.Character = character;
                }
                var (title, badges) = Pachari.Game.TitleCatalog.For(Database).Read(member.Title);
                seat.Badges.Clear();
                foreach (var badge in badges) seat.Badges.Add(MainScreenController.Badge(badge, Database));
                seat.Name.text = member.Name;
                SetDisplay(seat.You, member.IsLocal);
                seat.Level.text = member.Level.ToString();
                seat.Title.text = title != null ? title.Name : "";
                SetDisplay(seat.Title, title != null);
                seat.Work.text = member.Activity.Length > 0 ? member.Activity : "Resting";
                SetDisplay(seat.Together, member.Together > 0);
                seat.TogetherText.text = $"+{member.Together}% XP together";
                seat.Name.style.color = seat.You.style.color = CampSeats.Color(i);
                seat.Figure.SetLook(member.Look, seat.Data.front ? new Color(.93f, .88f, .83f) : new Color(.96f, .88f, .81f), character, seat.Data.front);
                bool dressed = seat.Figure.IsDressed;
                if (dressed != seat.Dressed) { seat.Dressed = dressed; Arrange(); }
                seat.Figure.ApplyLight(light.Level);
            }
        }

        private static VisualElement TogetherMark(SeatView seat)
        {
            seat.Together = new VisualElement { pickingMode = PickingMode.Ignore };
            seat.Together.AddToClassList("camp-sign__together");
            var picture = new Image { image = MainScreenController.FriendPicture("together"), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("camp-sign__together-picture");
            seat.TogetherText = new Label { pickingMode = PickingMode.Ignore };
            seat.TogetherText.AddToClassList("camp-sign__together-text");
            seat.Together.Add(picture);
            seat.Together.Add(seat.TogetherText);
            return seat.Together;
        }

        /// <summary>The number of the character picture for a class and its level.</summary>
        public static int CharacterFor(string style, int level)
        {
            int tier = level >= 99 ? 3 : level >= 70 ? 2 : level >= 35 ? 1 : 0;
            return (style == "magic" ? 8 : style == "ranged" ? 4 : 0) + tier;
        }

        /// <summary>Direction from a seated figure's middle to the fire's light, in texels (y down).</summary>
        private Vector2 DirectionToFire(CampLayout.Seat seat)
        {
            float size = layout.figure.size;
            var figureMiddle = new Vector2(seat.pos[0] * layout.Width,
                seat.pos[1] * layout.Height + (0.5f - layout.figure.anchor[1]) * size);
            var fireLight = new Vector2(layout.fire[0] * layout.Width,
                layout.fire[1] * layout.Height - FireLightHeight);
            return fireLight - figureMiddle;
        }

        // Layout ----------------------------------------------------------------------------

        /// <summary>How large the picture is drawn, so it covers the whole area and keeps its shape. The area's middle shows the picture's middle.</summary>
        public static float CoverScale(float areaWidth, float areaHeight, float pictureWidth, float pictureHeight) =>
            Mathf.Max(areaWidth / pictureWidth, areaHeight / pictureHeight);

        // How much of the left and the right side the panels cover, and the name of the page at the top.
        private float clearLeft, clearRight;
        private Rect clearTop;
        private const float SignRounding = 3f; // a pixel of the screen on each side, also when everything is drawn small

        /// <summary>So much lower than the middle the picture may stand (a phone has little height, and the player at the back keeps the head under the sign).</summary>
        public float Lower { get => lower; set { if (lower == value) return; lower = value; if (stage != null) Arrange(); } }
        private float lower;

        /// <summary>The signs of the players keep out of this much of the left and the right side; those at the back also from under what stands at the top.</summary>
        public void KeepClear(float left, float right, Rect top = default)
        {
            if (float.IsNaN(left) || float.IsNaN(right) || float.IsNaN(top.width)) return;
            if (Mathf.Abs(left - clearLeft) < .5f && Mathf.Abs(right - clearRight) < .5f && (top.position - clearTop.position).magnitude + (top.size - clearTop.size).magnitude < 1f) return;
            clearLeft = left;
            clearRight = right;
            clearTop = top;
            if (stage != null) Arrange();
        }

        private void Arrange()
        {
            float w = host.resolvedStyle.width, h = host.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;

            scale = CoverScale(w, h, layout.Width, layout.Height);
            float stageW = layout.Width * scale, stageH = layout.Height * scale;
            stage.style.width = stageW;
            stage.style.height = stageH;

            float down = Mathf.Clamp(lower, 0f, Mathf.Max(0f, (stageH - h) / 2f)); // never so far that the picture ends below the upper edge
            stage.style.translate = down > 0f ? new Translate(0f, down) : new StyleTranslate(StyleKeyword.Null);

            float fireX = layout.fire[0] * stageW, fireY = layout.fire[1] * stageH;
            Place(fireImage, fireX - fire.Width * scale / 2f, fireY - (fire.Height - 2) * scale,
                fire.Width * scale, fire.Height * scale);
            if (layout.front is { Length: 4 } front) // only a piece of the picture: the wood in front of the flame
                foreach (var wood in new[] { fireFront, fireFrontLit })
                    Place(wood, front[0] * stageW, front[1] * stageH, front[2] * stageW, front[3] * stageH);

            Props.Arrange(stageW, stageH, scale);
            float size = layout.figure.size * scale * .80f;
            float beside = (stageW - w) / 2f; // of the picture, on each side of what is seen
            foreach (var seat in seats)
            {
                if (seat == null) continue;
                float sx = seat.Data.pos[0] * stageW, sy = seat.Data.pos[1] * stageH;
                // Sink the figure a couple of texels into the log so it sits on it.
                if (seat.Data.front) sx += Mathf.Sign(fireX - sx) * 10f * scale;
                float top = sy - (seat.Data.front ? .74f : .68f) * size + scale;
                Place(seat.Contact, sx - size * .53f, sy - size * .085f, size * 1.06f, size * .33f);
                Place(seat.Figure, sx - layout.figure.anchor[0] * size, top, size, size);
                // Back row: name tag just above the hood (the hood starts ~8 texels into the sprite).
                // Front row: just below the figure, as above the hood it would cover the back row.
                seat.PlacedWidth = float.IsNaN(seat.Tag.layout.width) ? 0f : seat.Tag.layout.width;
                seat.PlacedHeight = float.IsNaN(seat.Tag.layout.height) ? 0f : seat.Tag.layout.height;
                float middle = SignMiddle(sx, seat.Tag.layout.width, clearLeft > 0f ? clearLeft + beside : 0f,
                    clearRight > 0f ? beside + w - clearRight : float.MaxValue);
                seat.Tag.style.left = middle;
                seat.Tag.style.top = seat.Data.front ? SignTop(sy + FrontTagDrop * scale, seat.Tag.layout.height, (stageH + h) / 2f - down)
                    : SignEnd(top - (seat.Dressed ? .14f * size : scale), middle, seat.Tag.layout.size, new Rect(clearTop.x + beside, clearTop.y + (stageH - h) / 2f - down, clearTop.width, clearTop.height));
                seat.Bubble.style.left = sx;
                seat.Bubble.style.top = seat.Data.front ? top - 4 * scale : top - 26 * scale;
                seat.Empty.style.left = sx;
                seat.Empty.style.top = sy - 6 * scale;
            }
        }

        /// <summary>Where the middle of a sign goes: at its player, or just clear of what covers the left side or what begins at <paramref name="end"/>.</summary>
        public static float SignMiddle(float player, float signWidth, float covered, float end = float.MaxValue)
        {
            if (float.IsNaN(signWidth)) return player;
            float middle = Mathf.Min(player, end - signWidth / 2f);
            return covered <= 0f ? middle : Mathf.Max(middle, covered + signWidth / 2f);
        }

        /// <summary>Where the upper edge of a sign in front goes: just below its player, or higher when its last line would go under the lower edge of what is seen.</summary>
        public static float SignTop(float player, float signHeight, float seenEnd) =>
            float.IsNaN(signHeight) ? player : Mathf.Min(player, seenEnd - signHeight - 4f);

        /// <summary>Where the lower edge of a sign at the back goes: just above its player, or lower when it would reach into what stands at the top.</summary>
        public static float SignEnd(float player, float middle, Vector2 sign, Rect above)
        {
            if (float.IsNaN(sign.x) || above.width <= 0f || middle + sign.x / 2f < above.xMin || middle - sign.x / 2f > above.xMax) return player;
            return Mathf.Max(player, above.yMax + sign.y + 4f);
        }

        internal void Tick(float deltaTime)
        {
            // Real elapsed time (clamped: a hidden or stalled panel should not fast-forward).
            deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
            bool moves = Pachari.Game.GameSettings.BackgroundMotion;
            if (!moves) deltaTime = 0f; // the fire stands still, in a warm middle light
            flicker.Update(deltaTime);

            fire.Advance(deltaTime, flicker.Intensity, flicker.Sway);
            fireImage.MarkDirtyRepaint();

            // Ground light: the shades follow the flame, and the light leans with it.
            if (moves) light.Update(deltaTime, flicker.Intensity, flicker.Sway); else light.Rest();
            Shade(0, light.Around);
            Shade(1, light.Left);
            Shade(2, light.Right);
            Shade(3, light.AtLantern);
            // The wood in front of the flame is backlit: we mostly see its dark side, so it only
            // picks up part of the fire's light and reads as a silhouette against the flames.
            FireLitFigure.SetOpacity(fireFrontLit, ref woodOpacity, Mathf.Round(light.Level * 32f) / 64f);

            Props.Light(light.Level);
            Props.Move(deltaTime, moves);
            foreach (var seat in seats)
                if (seat != null && seat.Occupied) seat.Figure.ApplyLight(light.Level);
        }

        private void Shade(int index, float opacity)
        {
            FireLitFigure.SetOpacity(shades[index], ref shadeOpacity[index], opacity);
            foreach (var pair in logs) pair.Shade(index, opacity);
        }

        private static Image FullStageLayer(Texture2D texture)
        {
            var image = new Image { image = texture, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            image.style.left = 0;
            image.style.top = 0;
            image.style.right = 0;
            image.style.bottom = 0;
            return image;
        }

        private static void Place(VisualElement e, float left, float top, float width, float height)
        {
            e.style.left = left;
            e.style.top = top;
            e.style.width = width;
            e.style.height = height;
        }

        /// <summary>Stops the animation, frees the generated textures and takes the stage out of
        /// the panel, so a new CampView can be built in the same place.</summary>
        public void Dispose()
        {
            ticker?.Pause();
            if (onGeometryChanged != null) host.UnregisterCallback(onGeometryChanged);
            stage?.RemoveFromHierarchy();
            missingArt?.RemoveFromHierarchy();
            fire?.Dispose();
            foreach (var seat in seats) seat?.Figure.Dispose();
            foreach (var shade in shades) Free(shade?.image);
            Free(contactMap);
            contactMap = null;
        }

        private static void Free(Texture texture)
        {
            if (texture == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
