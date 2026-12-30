using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// On the real screen, as large as it is drawn: the question mark stands at one place on every page, a click on a player at
    /// the fire always opens their page, nothing at the camp lies over the players, and the page shows the one skill they chose.
    /// </summary>
    public class CampPageTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Vector2Int[] Sizes = { new(1920, 1080), new(1600, 900), new(1366, 768), new(1280, 720) };
        private GameSession session;

        private void Begin(Vector2Int size, int level = 60)
        {
            session = Play(level, false);
            session.Fire.SawPrologue();
            Resize(size);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            LayOut();
        }

        private void Resize(Vector2Int size) => typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { (Vector2)size });

        [TearDown]
        public void SendTheFriendsAway()
        {
            if (!TestParty.IsOn) return;
            TestParty.Empty();
            OnlineServices.Register(new OfflineLobby());
        }

        private void LayOut()
        {
            for (int i = 0; i < 3; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null);
        }

        private VisualElement Mark => root.Q(className: "help-mark--page");
        private static string Name(VisualElement e) => $"{e.GetType().Name} {e.name} .{string.Join(".", e.GetClasses())}";

        // ---- the question mark ------------------------------------------------------------------

        [Test] public void TheQuestionMarkStandsAtOnePlaceOnEveryPage() => Cases.Run(this);
        private void TheQuestionMarkStandsAtOnePlaceOnEveryPage([ValueSource(nameof(Sizes))] Vector2Int size)
        {
            Begin(size, 99);
            var pages = database.Skills.Select(s => (s.Id, open: (Action)(() => Call("Select", s)))).ToList();
            foreach (string page in new[] { "ShowCamp", "ShowTown", "ShowBank", "ShowQuests", "ShowShop", "ShowTower" }) pages.Add((page, () => Call(page)));
            pages.Add(("raids", () => Call("OpenParty")));
            pages.Add(("dungeons", () => Call("OpenParty", true, null)));
            Rect? place = null;
            var wrong = new List<string>();
            foreach (var (page, open) in pages)
            {
                open();
                LayOut();
                Call("TickHelp");
                LayOut();
                var mark = Mark;
                var at = mark.worldBound;
                place ??= at;
                if (at != place.Value) wrong.Add($"{page}: at {at}, not {place}");
                var picked = root.panel.Pick(at.center);
                if (picked != mark) wrong.Add($"{page}: a click there lands on {(picked == null ? "nothing" : Name(picked))}");
                foreach (var other in root.Query<Button>(className: "help-mark").ToList())
                    if (other != mark && other.worldBound.width > 1f && LivelyTouches.IsShown(other)) wrong.Add($"{page}: a second one at {other.worldBound}");
                foreach (var other in root.Query<VisualElement>().Where(e => e is Button or TextElement { text: { Length: > 0 } } or Image { image: not null }).ToList())
                    if (other != mark && !mark.Contains(other) && other.worldBound.width > 1f && other.worldBound.Overlaps(at) && LivelyTouches.IsShown(other) && !IsTheBoardOfAName(other, at) && other.parent.name != "camp-stage" && other.GetFirstAncestorOfType<ScrollView>()?.worldBound.Overlaps(at) != false && other.name is not ("skill-backdrop" or "town-stage"))
                        wrong.Add($"{page}: over {Name(other)} '{(other as TextElement)?.text}' {other.worldBound}");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            var body = root.Q("bank-view").parent.worldBound;
            Assert.That(body.xMax - place.Value.xMax, Is.InRange(8f, 40f), "at the right");
            Assert.That(place.Value.yMin - body.yMin, Is.InRange(8f, 40f), "at the top");
        }

        // The name of the quest page is the board behind it as well. Only its words may not lie there.
        private static bool IsTheBoardOfAName(VisualElement part, Rect mark) => part is Label name && name.ClassListContains("detail__name")
            && name.worldBound.xMin + name.resolvedStyle.paddingLeft + name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x < mark.xMin - 8f;

        [Test]
        public void OnTheLongPageOfASkillItGoesAlongWithTheHead()
        {
            Begin(new Vector2Int(1280, 720), 99);
            Call("Select", database.Get("mining"));
            LayOut();
            Call("TickHelp");
            LayOut();
            float before = Mark.worldBound.y;
            var page = root.Q<ScrollView>("skill-detail");
            page.verticalScroller.value = 30f;
            LayOut();
            Assert.AreEqual(30f, page.scrollOffset.y, .6f);
            Assert.AreEqual(before - 30f, Mark.worldBound.y, 1.1f);
            Call("ShowBank");
            Call("TickHelp");
            LayOut();
            Assert.AreEqual(before, Mark.worldBound.y, .1f, "and is back on the next page");
        }

        // ---- a click on a player ----------------------------------------------------------------

        // As the mouse does it: whatever lies under the point when the button goes down hears that, and whatever lies there when it is let go hears that.
        private void Click(Vector2 from, Vector2 to)
        {
            void Send(EventBase evt, Vector2 at) { using (evt) { evt.target = root.panel.Pick(at) ?? root; root.panel.visualTree.SendEvent(evt); } }
            Event With(EventType type, Vector2 at) => new() { type = type, mousePosition = at, button = 0, clickCount = 1 };
            Send(PointerMoveEvent.GetPooled(With(EventType.MouseMove, from)), from);
            Send(PointerDownEvent.GetPooled(With(EventType.MouseDown, from)), from);
            LayOut(); // the picture in between, with what being pressed does to the sign
            if (to != from) Send(PointerMoveEvent.GetPooled(With(EventType.MouseDrag, to)), to); // a hand that holds still sends nothing: that is when the click was lost
            Send(PointerUpEvent.GetPooled(With(EventType.MouseUp, to)), to);
            LayOut();
        }

        [Test]
        public void AClickAnywhereOnTheSignOfAPlayerOpensTheirPage([Values(false, true)] bool together)
        {
            Begin(new Vector2Int(1920, 1080));
            if (together) TestParty.Fill(session, database);
            Call("ShowCamp");
            var players = together ? OnlineServices.Lobby.Members.Select((m, i) => new CampMember(m.Name, m.IsLocal, i, "Mining 42", "melee", 60, "", "", 0, m.Id)).ToList()
                : new List<CampMember> { new("Tour", true, 0, "", "melee", 60) };
            ((CampView)Get("camp")).SetMembers(players);
            LayOut();
            var signs = root.Query(className: "camp-tag").ToList().Where(LivelyTouches.IsShown).ToList();
            Assert.AreEqual(together ? 4 : 1, signs.Count);
            var opened = 0;
            foreach (bool effects in new[] { true, false })
            {
                ((UiFeel)Get("feel")).Moving = effects;
                foreach (var sign in signs)
                    foreach (float x in new[] { .04f, .3f, .5f, .7f, .96f })
                        foreach (float y in new[] { .06f, .5f, .94f })
                            foreach (var slip in new[] { Vector2.zero, new Vector2(x < .5f ? 3f : -3f, y < .5f ? 2f : -2f) })
                            {
                                var place = sign.worldBound;
                                var at = new Vector2(Mathf.Lerp(place.xMin, place.xMax, x), Mathf.Lerp(place.yMin, place.yMax, y));
                                Click(at, at + slip);
                                Assert.IsNotNull(Get("friendWindow"), $"{sign.Q<Label>().text} at {x}, {y}, effects {effects}");
                                Assert.AreEqual(place, sign.worldBound, "and the sign stays where it is");
                                Call("CloseFriend");
                                LayOut();
                                opened++;
                            }
            }
            Assert.AreEqual(signs.Count * 60, opened);
        }

        /// <summary>Looks for the clickable things itself, so that one that comes later cannot be forgotten.</summary>
        [Test]
        public void EverythingThatCanBeClickedAtTheFireLightsUpUnderTheMouse()
        {
            Begin(new Vector2Int(1920, 1080));
            Call("ShowCamp");
            var view = (CampView)Get("camp");
            view.SetMembers(Enumerable.Range(0, 4).Select(i => new CampMember("Player " + i, i == 0, i, "Mining 42", "melee", 60, "", "", 0, (ulong)i, "hunting:3")).ToList());
            view.Props.SetTrophies("skill.mining|skill.fishing|skill.cooking", database);
            LayOut();
            Send(PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove }), root); // the mouse of another test may still lie over a player
            var stage = root.Q("camp-stage");
            var things = stage.Query<VisualElement>().ToList().Where(e => LivelyTouches.IsShown(e) && e.worldBound.width > 1f && PadReachTests.HearsClicks(e)).ToList();
            Assert.AreEqual(15, things.Count, "four players, their signs and companions, and three trophies: " + string.Join(", ", things.Select(Name)));
            List<CampGlow> Lit() => stage.Query<CampGlow>().ToList().Where(g => g.IsLit).ToList();
            Assert.IsEmpty(Lit());
            int firstSign = things.Where(t => t.ClassListContains("camp-tag")).Min(t => stage.IndexOf(t));
            void Send(EventBase evt, VisualElement to) { using (evt) { evt.target = to; to.SendEvent(evt); } LayOut(); }
            void In(VisualElement to) => Send(FocusInEvent.GetPooled(to, null, FocusChangeDirection.unspecified, root.focusController), to);

            foreach (var thing in things)
            {
                var before = things.Select(t => t.worldBound).ToList();
                Send(PointerEnterEvent.GetPooled(), thing);
                var lit = Lit();
                Assert.IsNotEmpty(lit, Name(thing));
                foreach (var glow in lit)
                {
                    Assert.IsNotNull(glow.style.backgroundImage.value.texture, Name(thing));
                    Assert.AreEqual(PickingMode.Ignore, glow.pickingMode);
                    VisualElement part = glow;
                    while (part.parent != stage) part = part.parent;
                    Assert.Less(stage.IndexOf(part), firstSign, Name(thing) + ": the light covers no sign");
                }
                Assert.AreEqual(thing is FireLitFigure || thing.ClassListContains("camp-tag") ? 1 : 0, stage.Query(className: "camp-tag--lit").ToList().Count, Name(thing) + ": player and sign light up together");
                CollectionAssert.AreEqual(before, things.Select(t => t.worldBound), Name(thing) + ": nothing shifts under the mouse");
                Send(PointerLeaveEvent.GetPooled(), thing);
                Assert.IsEmpty(Lit(), Name(thing));

                // With the keyboard or controller only where they lead, and not for a mere click.
                In(thing);
                Assert.IsEmpty(Lit(), Name(thing));
                root.AddToClassList("feel-keys");
                In(thing);
                Assert.IsNotEmpty(Lit(), Name(thing));
                root.RemoveFromClassList("feel-keys");
                Send(FocusOutEvent.GetPooled(thing, null, FocusChangeDirection.unspecified, root.focusController), thing);
                Assert.IsEmpty(Lit(), Name(thing));
            }
            // What is lit is also what a click there reaches.
            foreach (var thing in things.Where(t => (t.name ?? "").StartsWith("camp-pet") || t is FireLitFigure))
                Assert.AreSame(thing, root.panel.Pick(thing.worldBound.center), Name(thing));
        }

        [Test]
        public void ASignIsHeldAtItsPlaceAlsoWhilePressed()
        {
            Begin(new Vector2Int(1920, 1080));
            Call("ShowCamp");
            LayOut();
            ((UiFeel)Get("feel")).Moving = true;
            foreach (var sign in root.Query(className: "camp-tag").ToList())
            {
                sign.style.display = DisplayStyle.Flex;
                LayOut();
                var before = sign.worldBound;
                sign.AddToClassList("is-pressed");
                sign.AddToClassList("is-wide");
                LayOut();
                Assert.AreEqual(before, sign.worldBound, "seat at the back or at the front");
            }
        }

        /// <summary>
        /// Being pressed moves a thing by the style "translate". What is held at its place by that same style jumped away from under the
        /// mouse, and the click was lost: first the signs at the fire, then the names in the town. If this fails for something new, give
        /// it a rule like those in Friends.uss and Town.uss.
        /// </summary>
        [Test]
        public void NothingJumpsAwayFromUnderTheMouseWhenItIsPressed()
        {
            Begin(new Vector2Int(1920, 1080), 99);
            ((UiFeel)Get("feel")).Moving = true;
            static void Press(VisualElement e, bool down, bool wide)
            {
                e.EnableInClassList("is-wide", down && wide);
                if (e is Button) Hold(e, down); else e.EnableInClassList("is-pressed", down);
            }
            static Vector2 Middle(VisualElement e) => e.ChangeCoordinatesTo(e.parent, new Vector2(e.layout.width, e.layout.height) / 2f);

            var pages = database.Skills.Select(s => (s.Id, open: (Action)(() => Call("Select", s)))).ToList();
            foreach (string page in new[] { "ShowCamp", "ShowTown", "ShowBank", "ShowQuests", "ShowShop", "ShowTower", "ShowMerchant", "OpenParty",
                         "ShowMusic", "ShowGearSets", "ShowTrophies", "ShowFriends", "ShowBonuses", "ShowHelpTopics" }) pages.Add((page, () => Call(page)));
            var wrong = new HashSet<string>();
            var seen = new HashSet<string>();
            float most = 0f;
            foreach (var (page, open) in pages)
            {
                Call("CloseEverythingOpen");
                open();
                foreach (string held in new[] { "camp-tag", "town-tag" }) // also those of houses and seats that are empty now
                    foreach (var tag in root.Query(className: held).ToList()) tag.style.display = DisplayStyle.Flex;
                LayOut();
                var things = root.Query().Where(e => UiFeel.IsClickable(e) && e.enabledInHierarchy && e.layout.width > 1f && LivelyTouches.IsShown(e)).ToList();
                foreach (var thing in things)
                {
                    seen.UnionWith(thing.GetClasses());
                    thing.style.transitionDuration = new List<TimeValue> { new(0f) }; // all at once
                }
                LayOut();
                foreach (bool wide in new[] { false, true })
                {
                    var before = things.Select(Middle).ToList();
                    foreach (var thing in things) Press(thing, true, wide);
                    LayOut();
                    for (int i = 0; i < things.Count; i++)
                    {
                        float far = (Middle(things[i]) - before[i]).magnitude;
                        if (far > 4f) wrong.Add($"{page}: {Name(things[i])} by {far:0} px");
                        else most = Mathf.Max(most, far);
                    }
                    foreach (var thing in things) Press(thing, false, wide);
                    LayOut();
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.Greater(most, 1f, "a press is seen at all");
            foreach (string held in new[] { "camp-tag", "camp-tag--below", "town-tag", "town-tag--below" }) CollectionAssert.Contains(seen, held);
        }

        // A Button that is pressed is :active.
        private static void Hold(VisualElement button, bool down)
        {
            var state = typeof(VisualElement).GetProperty("pseudoStates", Any);
            int active = Convert.ToInt32(Enum.Parse(state.PropertyType, "Active")), now = Convert.ToInt32(state.GetValue(button));
            state.SetValue(button, Enum.ToObject(state.PropertyType, down ? now | active : now & ~active));
        }

        [Test]
        public void TheButtonsAtTheTopOfASkillPageScrollTogether()
        {
            Begin(new Vector2Int(1600, 900), 99);
            ((UiFeel)Get("feel")).Moving = true;
            Call("Select", database.Get("smithing")); // long enough to scroll
            for (int i = 0; i < 40; i++) Picture(16);
            var page = root.Q<ScrollView>("skill-detail");
            var marks = new[] { Mark, root.Q("eye-mark") };
            float[] Heights() => marks.Select(m => m.worldBound.center.y - root.Q("skill-bonus-button").worldBound.center.y).ToArray();
            void Scroll(float to) { page.scrollOffset = new Vector2(0f, to); LayOut(); } // no time goes by: what moves slowly has not begun
            Assert.Greater(page.verticalScroller.highValue, 60f, "there is something to scroll");
            Scroll(0f);
            var before = Heights();
            float top = Mark.worldBound.center.y;
            foreach (float to in new[] { 40f, 200f, 20f, 0f })
            {
                Scroll(to);
                Assert.AreEqual(top - Mathf.Min(to, page.verticalScroller.highValue), Mark.worldBound.center.y, 1f, "it goes with the page");
                for (int i = 0; i < marks.Length; i++)
                {
                    Assert.AreEqual(before[i], Heights()[i], 1f, $"{Name(marks[i])} at {to}");
                    Hold(marks[i], true);
                    LayOut();
                    Assert.AreEqual(before[i], Heights()[i], 3f, $"{Name(marks[i])} pressed at {to}");
                    Hold(marks[i], false);
                    LayOut();
                }
            }
        }

        // ---- the parts of the camp ----------------------------------------------------------------

        [Test] public void ThePartsOfTheCampLieOverNoPlayerAndNotOverEachOther() => Cases.Run(this);
        private void ThePartsOfTheCampLieOverNoPlayerAndNotOverEachOther([Values(false, true)] bool together)
        {
            Begin(Sizes[0]);
            if (together) TestParty.Fill(session, database);
            string[] names = together ? new[] { "Wayfarer", "Juniper", "Clover", "Marlow" } : new[] { "Wayfarer" };
            var folding = new[] { "camp-goals-panel", "camp-talk-panel", "camp-host-panel" }.Select(n => root.Q<FoldPanel>(n)).ToList();
            var wrong = new List<string>();
            int looked = 0;
            Rect page = default;
            foreach (float uiScale in new[] { 1f, 1.2f })
                foreach (var size in Sizes)
                    foreach (int text in new[] { 100, 110, 125, 140 })
                    {
                        if (text > 100 && size.x < 1600) continue; // narrower only with the largest buttons on an odd screen
                        Call("ApplyUiScale", uiScale);
                        Resize(size);
                        TextAt(text);
                        Call("ShowCamp");
                        ((CampView)Get("camp")).SetMembers(names.Select((n, i) => new CampMember(n, i == 0, i, "Leatherworking 42", "melee", 60, "", "", 0, (ulong)i, "hunting:3")).ToList());
                        Call("RefreshCampTalk");
                        LayOut();
                        Call("TickHelp");
                        LayOut();
                        Assert.IsNull(root.Q("camp-debug-fill"));
                        Assert.AreEqual($"{names.Length} / 4 at the fire", root.Q<Label>("camp-count").text);
                        page = root.Q("camp-view").worldBound;
                        for (int folds = 0; folds < 8; folds++) // every way to have the three panels open or folded away
                        {
                            for (int i = 0; i < 3; i++) folding[i].Folded = (folds >> i & 1) == 1;
                            LayOut();
                            LookOver($"{size.x}x{size.y}, buttons {uiScale}, text {text}, folded: {string.Join(", ", folding.Where(p => p.Folded).Select(p => p.name))}");
                            looked++;
                        }
                    }
            Assert.AreEqual(2 * 10 * 8, looked);
            Assert.IsEmpty(wrong, string.Join("\n", wrong));

            void LookOver(string folded)
            {
                var parts = new[] { "camp-name", "camp-top", "camp-host-panel", "camp-goals-panel", "camp-talk-panel", "camp-party", "camp-requests", "camp-trophies" }
                    .Select(n => root.Q(n)).Where(e => e != null && LivelyTouches.IsShown(e) && e.worldBound.width > 1f).ToList();
                Assert.GreaterOrEqual(parts.Count, 7);
                foreach (var part in parts)
                {
                    if (part.worldBound.xMin < page.xMin || part.worldBound.xMax > page.xMax || part.worldBound.yMax > page.yMax + 1f) wrong.Add($"{folded}. {part.name} does not fit");
                    foreach (var other in parts) if (other != part && other.worldBound.Overlaps(part.worldBound)) wrong.Add($"{folded}. {part.name} and {other.name}");
                    foreach (var sign in root.Query(className: "camp-tag").ToList())
                        if (LivelyTouches.IsShown(sign) && sign.worldBound.Overlaps(part.worldBound)) wrong.Add($"{folded}. {part.name} lies over a sign: {part.worldBound}, {sign.worldBound}");
                    foreach (var figure in root.Q("camp-stage").Query<FireLitFigure>().ToList())
                        if (LivelyTouches.IsShown(figure) && Seen(figure).Overlaps(part.worldBound)) wrong.Add($"{folded}. {part.name} lies over a player: {part.worldBound}, {Seen(figure)}");
                }
                var pets = root.Q("camp-stage").Query<VisualElement>().Where(e => (e.name ?? "").StartsWith("camp-pet.")).ToList();
                Assert.AreEqual(names.Length, pets.Count);
                foreach (var pet in pets)
                    foreach (var sign in root.Query(className: "camp-tag").ToList())
                        if (LivelyTouches.IsShown(sign) && sign.worldBound.Overlaps(pet.worldBound)) wrong.Add($"{folded}. a companion lies under a sign: {pet.worldBound}, {sign.worldBound}");
                Assert.IsTrue(root.Q("camp-top").worldBound.Contains(Mark.worldBound.center), "the question mark stands in the line of the words");
                Assert.IsFalse(root.Q("camp-friends").worldBound.Overlaps(Mark.worldBound));
            }
        }

        [Test]
        public void TheFriendsBoxIsFoldedAloneAndOpensWhenAFriendComesUnlessThePlayerChose()
        {
            Begin(Sizes[0]);
            Call("ShowCamp");
            var box = root.Q<FoldPanel>("camp-host-panel");
            Assert.IsTrue(box.Folded, "alone");
            Assert.IsFalse(LivelyTouches.IsShown(root.Q("camp-online")), "what is wrong with playing together shows only in the open box");
            TestParty.Fill(session, database);
            Assert.IsFalse(box.Folded, "a friend is there");
            SendTheFriendsAway();
            Assert.IsTrue(box.Folded, "alone again");
            box.Folded = false; // by hand
            TestParty.Fill(session, database);
            SendTheFriendsAway();
            Assert.IsFalse(box.Folded, "the player opened it");
            box.Folded = true;
            TestParty.Fill(session, database);
            Assert.IsTrue(box.Folded, "the player folded it");
        }

        private sealed class TroubledLobby : ILobbyService
        {
            public LobbyState State => LobbyState.Idle;
            public string PlatformName => "";
            public string Status { get; private set; } = "";
            public bool IsTrouble => Status.Length > 0;
            public bool IsHost => false;
            public IReadOnlyList<LobbyMember> Members => Array.Empty<LobbyMember>();
            public event Action Changed;
            public event Action<ulong, string> MessageReceived { add { } remove { } }
            public void Host(string profileName) { }
            public void SetProfileName(string profileName) { }
            public void Leave() { }
            public void OpenInviteDialog() { }
            public void SendToAll(string message) { }
            public void SendTo(ulong memberId, string message) { }
            public void Say(string status) { Status = status; Changed?.Invoke(); }
        }

        [Test]
        public void WhatWentWrongWithTheCampOfAFriendIsSeen()
        {
            Begin(Sizes[0]);
            Call("ShowCamp");
            var before = OnlineServices.Lobby;
            var lobby = new TroubledLobby();
            try
            {
                OnlineServices.Register(lobby);
                var box = root.Q<FoldPanel>("camp-host-panel");
                Assert.IsTrue(box.Folded);
                const string Full = "Couldn't join that camp: it's full, closed or private.";
                lobby.Say(Full);
                Assert.IsFalse(box.Folded, "the line stands in the box");
                Assert.AreEqual(Full, root.Q<Label>("camp-online").text);
                Assert.AreEqual(Full, root.Q<Label>("status-text").text, "and it is said on every page");
                root.Q<Label>("status-text").text = "";
                lobby.Say(Full);
                Assert.AreEqual("", root.Q<Label>("status-text").text, "once");
                lobby.Say("");
                Assert.IsTrue(box.Folded);
            }
            finally { OnlineServices.Register(before); }
        }

        // The picture of a figure has an empty edge around the player.
        private static Rect Seen(VisualElement figure)
        {
            var at = figure.worldBound;
            return Rect.MinMaxRect(at.xMin + at.width * .2f, at.yMin + at.height * .1f, at.xMax - at.width * .2f, at.yMax - at.height * .1f);
        }

        // ---- the page of a player ----------------------------------------------------------------

        [Test]
        public void ThePlayerPicksOneSkillAndItsGearStandsInItsSlots()
        {
            Begin(new Vector2Int(1920, 1080));
            foreach (string id in new[] { "iron_pickaxe", "oak_staff", "oak_spear" })
            {
                var item = database.FindItem(id);
                session.Inventory.Set(id, 1);
                Assert.IsTrue(session.Equipment.TryEquip(item.EquipmentSkillId, item.EquipmentSlot, item, session.Inventory, 99), id);
            }
            Call("ShowFriend", 0UL);
            LayOut();
            VisualElement Window() => (VisualElement)Get("friendWindow");
            var columns = Window().Query(className: "friend__group").ToList();
            CollectionAssert.AreEqual(new[] { "Gathering", "Crafting", "Combat" }, columns.Select(c => c.Q<Label>().text));
            for (int i = 0; i < 3; i++)
                CollectionAssert.AreEqual(database.Skills.Where(s => (int)s.Group == i).Select(s => "friend-skill-" + s.Id), columns[i].Children().Skip(1).Select(c => c.name));

            void Pick(string skill) { using var submit = NavigationSubmitEvent.GetPooled(); var cell = Window().Q("friend-skill-" + skill); submit.target = cell; cell.SendEvent(submit); LayOut(); }
            string Shown() => Window().Query(className: "friend__skill--shown").ToList().Single().name;
            Pick("mining");
            Assert.AreEqual(("mining", "friend-skill-mining"), (session.CardSkill, Shown()));
            Assert.IsNotNull(Window().Q("friend-gear-Tool"));
            Assert.AreEqual(7, Window().Query(className: "friend__slot--empty").ToList().Count, "eight slots, and only the tool is worn");
            Pick("magic");
            Assert.AreEqual(("magic", "friend-skill-magic"), (session.CardSkill, Shown()), "one at a time");
            Assert.IsNull(Window().Q(className: "friend__slot-taken"), "a mage has no second hand to show");
            Assert.IsNotNull(Window().Q("friend-gear-Tool"));
            Pick("melee");
            Assert.AreEqual("The weapon needs both hands", Window().Q(className: "friend__slot-taken").parent.tooltip);
            Assert.IsNull(Window().Q("friend-gear-Shield"));
            Call("CloseFriend");
        }

        [Test]
        public void OnTheirOwnPageTheTitleLeadsToWhereTitlesArePutOn()
        {
            Begin(new Vector2Int(1920, 1080));
            Call("ShowFriend", 0UL);
            LayOut();
            var title = ((VisualElement)Get("friendWindow")).Q<Button>("friend-title");
            Assert.AreEqual("Choose a title", title.text);
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = title; title.SendEvent(submit); }
            Assert.IsNull(Get("friendWindow"));
            Assert.IsNotNull(root.Q("records-overlay"), "the page with the titles is open");
            Call("CloseRecords");
        }

        [Test]
        public void OnThePageOfAFriendNothingCanBePicked()
        {
            Begin(new Vector2Int(1280, 720));
            var friend = TestParty.MakePlayer("Robin", 50, database);
            friend.CardSkill = "defence";
            session.Friends.Remember(FriendCard.Of(friend, database), DateTime.UtcNow);
            Call("OpenFriendWindow", friend.ProfileId);
            LayOut();
            var window = (VisualElement)Get("friendWindow");
            Assert.AreEqual("friend-skill-defence", window.Query(className: "friend__skill--shown").ToList().Single().name);
            Assert.IsEmpty(window.Query<Button>(className: "friend__skill").ToList());
            Assert.IsNull(window.Q(className: "friend__hint"));
            Assert.IsNull(window.Q("friend-title"));
            Call("CloseFriend");
        }
    }
}
