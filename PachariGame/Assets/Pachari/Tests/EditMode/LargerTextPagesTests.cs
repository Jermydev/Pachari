using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// Opens every page with "Larger text" and looks for text that does not fit any more: cut off, shortened, standing out of its button or
    /// card, over another text or off the screen. Only what is wrong with larger text and right without it counts.
    /// </summary>
    public class LargerTextPagesTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly MethodInfo Clips = typeof(VisualElement).GetMethod("ShouldClip", Any);
        /// <summary>The panel is 1920x1080 at every normal resolution (PachariPanelSettings); the smaller one is "Text and button size" at 120%.</summary>
        private static readonly Vector2Int[] Sizes = { new(1920, 1080), new(1600, 900) };
        private GameSession session;
        private ProfileScreenController counting; // while its loading picture is shown
        private bool isGuest;


        private void Frame()
        {
            // A skill scrolls to where it was left (KeepScrollOf), and its question mark with it. When that came in the middle of measuring, a page had
            // faults on some days. So here the time for it is over, and every page is looked at from its top.
            for (int i = 0; i < 3; i++) Picture(300);
            root.Q<ScrollView>("skill-detail").scrollOffset = Vector2.zero;
            Call("MoveHelpAlong", 0f); // as in every picture of the game
            Picture(0);
        }

        private void Larger(int percent) { TextAt(percent); Frame(); }

        private static void Press(Button button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        // ---- what is wrong on the screen now ---------------------------------------------------

        private sealed class Text { public TextElement Element; public Rect Drawn; public bool Shortened, Broken; public VisualElement Card; }

        private static bool IsSeen(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || e.resolvedStyle.opacity < 0.05f) return false;
            return true;
        }

        private static string Name(VisualElement e) => e.name is { Length: > 0 } ? "#" + e.name : "." + string.Join(".", e.GetClasses().Where(c => !c.StartsWith("unity-")).DefaultIfEmpty(e.GetType().Name));
        private static string Short(string text) => text.Replace("\n", " ") is var line && line.Length > 40 ? line[..40] + "…" : line;
        private static string Say(Text text) => $"{Name(text.Element.parent)} > {Name(text.Element)} \"{Short(text.Element.text)}\"";

        /// <summary>Where the letters of a label are, and not only its box.</summary>
        private static Text Measure(TextElement e)
        {
            var box = e.contentRect;
            bool broken = false;
            bool wraps = e.resolvedStyle.whiteSpace is WhiteSpace.Normal or WhiteSpace.PreWrap;
            var need = e.MeasureTextSize(e.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
            if (wraps && need.x > box.width + 1f) // a box that is just as wide as its text would wrap here, but not on the screen
            {
                // A line may also end after a hyphen: "Honey-" and "Glazed Ham".
                foreach (string word in System.Text.RegularExpressions.Regex.Split(System.Text.RegularExpressions.Regex.Replace(e.text, "<[^>]+>", ""), @"\s|(?<=\w-)(?=\w)")) broken |= e.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > box.width + 1f;
                need = e.MeasureTextSize(e.text, box.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined);
                need.x = Mathf.Min(need.x, box.width);
            }
            int align = (int)e.resolvedStyle.unityTextAlign; // upper, middle, lower; left, center, right
            bool shortened = !wraps && need.x > box.width + 1.5f && e.resolvedStyle.textOverflow == TextOverflow.Ellipsis;
            if (shortened) need.x = box.width;
            float x = box.x + (box.width - need.x) * (align % 3) / 2f, y = box.y + (box.height - need.y) * (align / 3) / 2f;
            return new Text { Element = e, Drawn = e.LocalToWorld(new Rect(x, y, need.x, need.y)), Shortened = shortened, Broken = broken };
        }

        private static bool Inside(Rect inner, Rect outer, float slack) =>
            inner.xMin >= outer.xMin - slack && inner.xMax <= outer.xMax + slack && inner.yMin >= outer.yMin - slack && inner.yMax <= outer.yMax + slack;

        private static bool HasGround(VisualElement e)
        {
            var style = e.resolvedStyle;
            return style.backgroundColor.a > 0.5f || style.backgroundImage.texture != null || style.backgroundImage.sprite != null;
        }

        /// <summary>A window or a card that is drawn later, with a ground of its own, covers the other text.</summary>
        private static bool IsBehind(VisualElement one, VisualElement other)
        {
            var (common, later) = (one.FindCommonAncestor(other), DrawnLater(one, other));
            for (var e = later ?? common; e != common; e = e.hierarchy.parent) if (HasGround(e)) return true;
            return false;
        }

        private static VisualElement DrawnLater(VisualElement one, VisualElement other)
        {
            var common = one.FindCommonAncestor(other);
            if (common == null || common == one || common == other) return null;
            VisualElement Branch(VisualElement e) { while (e.hierarchy.parent != common) { e = e.hierarchy.parent; } return e; }
            return common.hierarchy.IndexOf(Branch(one)) > common.hierarchy.IndexOf(Branch(other)) ? one : other;
        }

        private static readonly string[] OpenedOver = { "sound-panel", "completion-panel", "notifications-panel", "goal-panel", "header-more-menu", "debug-skills-panel", "equipment-tooltip", "skill-hover-tooltip", "item-toast", "content-toast", "status-notice", "merchant-toast", "hover-box", "town-rebuild", "archives" };
        /// <summary>What is left of a place in the lists around it.</summary>
        private static Rect InItsLists(VisualElement e, Rect place)
        {
            for (var up = e.hierarchy.parent; up != null; up = up.hierarchy.parent)
                if (up is ScrollView list && list.contentViewport.worldBound is var seen)
                    place = Rect.MinMaxRect(Mathf.Max(place.xMin, seen.xMin), Mathf.Max(place.yMin, seen.yMin), Mathf.Min(place.xMax, seen.xMax), Mathf.Min(place.yMax, seen.yMax));
            return place;
        }

        private bool IsOpenedOver(VisualElement e)
        {
            // A window hangs in a shade as large as the screen.
            for (; e != null && e.name != "main-screen"; e = e.parent) if (OpenedOver.Any(e.ClassListContains) || e.resolvedStyle.position == Position.Absolute && e.worldBound.height > root.worldBound.height * 0.98f) return true;
            return false;
        }

        // The window on top, or the whole screen: what lies behind a window is not looked at.
        private VisualElement OnTop() => root.Query(className: "modal").ToList().LastOrDefault(IsSeen) ?? root;

        private Dictionary<string, string> Faults()
        {
            var faults = new Dictionary<string, string>();
            void Add(string kind, Text text, string more = "") => faults.TryAdd($"{kind}: {Say(text)}{more}", $"{text.Drawn}");
            var seen = new List<Text>();
            foreach (var e in OnTop().Query<TextElement>().ToList())
            {
                if (string.IsNullOrWhiteSpace(e.text) || e.contentRect.width < 1 || float.IsNaN(e.contentRect.width) || !IsSeen(e)) continue;
                var text = Measure(e);
                // Lines are a little higher than their letters, so a little may stand out.
                float line = e.resolvedStyle.fontSize * 0.22f;
                bool scrolledAway = false, inList = false, cut = false, outside = false;
                VisualElement card = null;
                var views = new Dictionary<VisualElement, ScrollView>();
                for (var up = (VisualElement)e; up != null; up = up.hierarchy.parent) if (up is ScrollView list) views[list.contentViewport] = list;
                for (var up = (VisualElement)e; up != null; up = up.hierarchy.parent)
                {
                    var box = up.worldBound;
                    if (views.TryGetValue(up, out var view))
                    {
                        inList = true;
                        if (!box.Overlaps(text.Drawn)) scrolledAway = true;
                        else if (text.Drawn.xMax > box.xMax + 2 || text.Drawn.xMin < box.xMin - 2) cut |= view.mode == ScrollViewMode.Vertical;
                        continue;
                    }
                    if (!inList && (bool)Clips.Invoke(up, null) && !Inside(text.Drawn, box, line)) cut = true;
                    var style = up.resolvedStyle;
                    if (card == null && !inList && (style.borderTopWidth > 0 && style.borderTopColor.a > 0.1f || style.backgroundColor.a > 0.2f || style.backgroundImage.texture != null || style.backgroundImage.sprite != null))
                    {
                        card = up;
                        if (!Inside(text.Drawn, box, line)) outside = true;
                    }
                }
                if (scrolledAway) continue;
                if (cut) Add("cut", text);
                else if (outside) Add("outside", text, " of " + Name(card));
                if (text.Shortened) Add("shortened", text);
                if (text.Broken) Add("broken inside a word", text);
                if (!inList && !Inside(text.Drawn, root.worldBound, 1)) Add("off the screen", text);
                foreach (var beside in e.parent.Children()) // out of its own box and into the next one, which may be a picture; a number on the corner of a picture belongs there
                {
                    if (e.resolvedStyle.position == Position.Absolute || beside == e || beside is TextElement || !IsSeen(beside) || beside.resolvedStyle.position == Position.Absolute || Inside(text.Drawn, e.worldBound, 1)) continue;
                    var other = beside.worldBound;
                    if (Mathf.Min(other.xMax, text.Drawn.xMax) - Mathf.Max(other.xMin, text.Drawn.xMin) > 2 && Mathf.Min(other.yMax, text.Drawn.yMax) - Mathf.Max(other.yMin, text.Drawn.yMin) > line) Add("runs into", text, " " + Name(beside));
                }
                text.Card = card;
                seen.Add(text);
            }
            // A card that lies over a part of other words. What the player opens over the page may do that.
            var cards = seen.Select(t => t.Card).Where(c => c != null && !IsOpenedOver(c)).Distinct().ToList();
            foreach (var text in seen)
                foreach (var over in cards)
                {
                    var (box, words, line) = (InItsLists(over, over.worldBound), InItsLists(text.Element, text.Drawn), text.Element.resolvedStyle.fontSize * 0.3f);
                    if (over == text.Card || over.Contains(text.Element) || Mathf.Min(box.xMax, words.xMax) - Mathf.Max(box.xMin, words.xMin) < 3 || Mathf.Min(box.yMax, words.yMax) - Mathf.Max(box.yMin, words.yMin) < line) continue;
                    if (DrawnLater(over, text.Element) == over) Add("covered", text, " by " + Name(over));
                }
            for (int i = 0; i < seen.Count; i++)
                for (int j = i + 1; j < seen.Count; j++)
                {
                    var (a, b) = (seen[i], seen[j]);
                    float wide = Mathf.Min(a.Drawn.xMax, b.Drawn.xMax) - Mathf.Max(a.Drawn.xMin, b.Drawn.xMin), high = Mathf.Min(a.Drawn.yMax, b.Drawn.yMax) - Mathf.Max(a.Drawn.yMin, b.Drawn.yMin);
                    if (wide > 3 && high > 0.3f * Mathf.Min(a.Element.resolvedStyle.fontSize, b.Element.resolvedStyle.fontSize) && !IsBehind(a.Element, b.Element)) Add("over each other", a, " and " + Say(b));
                }
            return faults;
        }

        // ---- the pages -------------------------------------------------------------------------

        private IEnumerable<(string name, Action open)> Pages()
        {
            foreach (var skill in database.Skills.Where(s => s != null))
                yield return (skill.Id, () => Call("Select", skill));
            foreach (var page in GamePages.All.Where(p => !p.Id.StartsWith(GamePages.Setting, StringComparison.Ordinal)))
                yield return (page.Id, () => Call("OpenPage", new SearchEntry { Id = page.Id, Name = page.Name }));
            foreach (var building in TownCatalog.Buildings)
                yield return ("town " + building.Id, () => { Call("ShowTown"); ((TownView)Get("town")).Select(building.Id); Call("RefreshTownRebuild"); });
            foreach (var tab in ShopTabs.All(database))
                yield return ("shop tab " + tab.Key, () => { Call("ShowShop"); Frame(); Call("OpenShopTab", tab.Key); foreach (var row in root.Query<Button>(className: "shop-fold__head").ToList()) if (row.parent.Q(className: "shop-fold__body").childCount == 0) Press(row); });
            yield return ("sold lately", () => { Call("ShowShop"); Frame(); Press(root.Q<Button>("shop-sold-lately")); });
            foreach (QuestJournalView view in Enum.GetValues(typeof(QuestJournalView)))
                yield return ("quests " + view, () => { Call("ShowQuests"); Call("SetQuestView", view); });
            foreach (string id in new[] { "quest.act1.first-fight", "quest.act4.ward-bars", "quest.act6.moonlit-herd" })
                yield return ("quest " + id, () => { BeAt(id); Call("ShowQuests"); Call("SetQuestView", QuestJournalView.Active); });
            yield return ("read a quest", () => Call("ReadQuest", session.Quests.Current, null));
            foreach (var help in HelpBook.Pages) yield return ("help " + help.Id, () => Call("ShowHelp", help.Id, false));
            foreach (string page in new[] { "items", "monsters", "you", "achievements", "titles", "quests", "pets", "progress", "stats" }) yield return ("records " + page, () => Call("ShowRecords", page, null));
            var kinds = database.AllItems.GroupBy(i => (string.IsNullOrEmpty(i.EquipmentSkillId), i.EquipmentSlot, i.GearRarity, i.IsChest)).Select(g => g.OrderByDescending(i => i.DisplayName.Length).First());
            foreach (var item in kinds)
            {
                yield return ("item " + item.Id, () => Call("ShowItemInfo", item, false));
                yield return ("item card " + item.Id, () => { Call("ShowBank"); Frame(); Call("ShowEquipmentTooltip", item, root.Q("bank-view") ?? root); });
            }
            foreach (string open in new[] { "SetSoundPanelOpen", "SetNotificationsOpen", "SetCompletionOpen", "SetGoalsOpen", "SetMoreMenuOpen", "SetDebugSkillsOpen" }) yield return (open, () => Call(open, true));
            foreach (string open in new[] { "ShowSkillMastery", "ShowBonuses", "ShowPachari", "ShowGearSets", "ShowBetterGear", "ShowSpareGear", "ShowPetGift", "OpenRodMenu", "OpenBaitMenu", "OpenCauldronShop", "ShowPrologue", "ShowTower", "ShowMerchant" })
                yield return (open, () => { if (open is "OpenRodMenu" or "OpenBaitMenu") Call("Select", database.Get("fishing")); if (open is "OpenCauldronShop" or "ShowBetterGear") Call(open, new object[] { null }); else Call(open); });
            yield return ("welcome", () => Call("ShowWelcome", session, session.ApplyOfflineProgress(DateTime.UtcNow.AddHours(-3), DateTime.UtcNow)));
            yield return ("a question", () => Call("AskFirst", "Go to the beginning of Act 7?", "Earlier main quests count as done, without their rewards. Later ones start over.", "Cancel", "Go there", (Action)(() => { })));
            foreach (var area in database.CombatAreas.Where(a => a != null))
                yield return ("the enemies of " + area.Id, () => { Call("Select", database.Get("magic")); ((CombatPanel)Get("combatPanel")).ShowArea(area.Id); });
            yield return ("the dungeons", () => { Call("Select", database.Get("magic")); ((CombatPanel)Get("combatPanel")).ShowDungeons(); });
            yield return ("a dungeon with a potion to put in", () =>
            {
                Call("Select", database.Get("magic"));
                ((CombatPanel)Get("combatPanel")).ShowDungeons();
                foreach (var button in root.Query<Button>("dungeon-slot").ToList()) (button.text, button.style.display) = ("Put Superior Health Potions in the slot", DisplayStyle.Flex); // the longest it gets
            });
            yield return ("the places", () => { Call("Select", database.Get("magic")); ((CombatPanel)Get("combatPanel")).ShowCombat(); });
            yield return ("a fight", () =>
            {
                var area = database.CombatAreas.First();
                Call("Select", database.Get("melee"));
                session.Combat.StartAreaCombat(area, area.Enemies[0], "melee");
                Call("Select", database.Get("melee"));
                root.Q<Label>("combat-potion-caption").text = "You drink a potion at 1,167 HP · now Superior Health Potion"; // the longest it gets
            });
            foreach (string id in new[] { "mining", "smithing", "cooking" })
                yield return ("work: " + id, () =>
                {
                    session.Combat.Stop();
                    var skill = database.Get(id);
                    Call("Select", skill);
                    session.Runner.TryStart(skill.Actions.Last(a => a != null && a.RequiredLevel <= 60));
                });
            yield return ("the call of the peddler", () =>
            {
                var call = root.Q("merchant-toast");
                call.Q<Label>("merchant-toast-title").text = "The Gloam Peddler waited for you";
                if (Call("PeddlerSpot") is Rect spot) { call.style.left = spot.x; call.style.top = spot.y; call.style.width = spot.width; call.style.height = spot.height; }
                call.style.display = DisplayStyle.Flex;
            });
            yield return ("small messages", () =>
            {
                Call("ShowBank");
                Call("ShowNotice", "Your friend Morwenna put 250 Ironbark Logs into the shared chest of the camp.", false);
                Call("ShowContentToast", null, "New quest: A House Without Bowls", "Tobin waits at the Town Hall.", (Action)(() => { }));
                session.Inventory.Add("crown_of_the_mountain_king", 1);
                Call("UpdateItemToasts");
                foreach (string kind in new[] { "item-toast", "content-toast", "status-notice" }) root.Query(className: kind).ForEach(m => m.style.opacity = 1); // they fade in
            });
            yield return ("the card of a skill", () => { Call("ShowBank"); Frame(); Call("ShowSkillHoverTooltip", database.Get("leatherworking"), root.Q(className: "skill-row")); });
            yield return ("a friend's town", () => BeAGuest());
            yield return ("a friend's town, a building", () => { BeAGuest(); ((TownView)Get("town")).Select(TownGiftTests.House); Call("RefreshTownRebuild"); });
            yield return ("a friend's town, a building that waits", () => { BeAGuest(); ((TownView)Get("town")).Select("chapel"); Call("RefreshTownRebuild"); });
            yield return ("the own town of a guest", () => { BeAGuest(); Call("SwitchTown"); });
            yield return ("a gift on the way", () =>
            {
                var (camp, host, guest) = BeAGuest();
                string item = guest.Sync.Host.NeedsOf(TownGiftTests.House).First(n => !n.IsGold).Item;
                guest.Session.Inventory.Add(item, 1500);
                camp.Lost = text => text.StartsWith("build:yours");
                guest.Sync.Give(guest.Need(item), guest.Sync.CanGive(guest.Need(item)));
                camp.Play(2);
                camp.Leave(host);
                Call("RefreshGiftsOnTheWay");
                Assert.AreEqual(DisplayStyle.Flex, root.Q("town-gifts").style.display.value);
            });
            yield return ("the loading picture", () =>
            {
                counting = screen.GetComponent<ProfileScreenController>();
                typeof(ProfileScreenController).GetField("game", Any).SetValue(counting, screen.GetComponent<GameManager>());
                typeof(ProfileScreenController).GetField("profileScreen", Any).SetValue(counting, root.Q("profile-screen"));
                typeof(ProfileScreenController).GetMethod("ShowCounting", Any).Invoke(counting, null);
            });
            yield return ("the list of skills folded", () => { Call("Select", database.Get("mining")); root.Q("skill-list").AddToClassList("skill-list--collapsed"); });
            yield return ("the first screen", () => root.Q("profile-screen").style.display = DisplayStyle.Flex);
        }

        private void BeAt(string id)
        {
            var data = session.ToSaveData(DateTime.UtcNow);
            data.quests = session.Quests.Definitions.TakeWhile(q => q.Id != id).Select(q => new Pachari.Save.QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
            session = GameSession.FromSave(0, data, database);
            Call("Bind", session);
        }

        /// <summary>In the camp of a friend whose name is as long as names get, on the page of their town.</summary>
        private (TownGiftTests.Camp camp, TownGiftTests.Player host, TownGiftTests.Player guest) BeAGuest()
        {
            var camp = new TownGiftTests.Camp();
            var host = TownGiftTests.NewPlayer(camp, 8888888888888); // called P8888888888888
            foreach (var building in TownCatalog.Buildings) host.Session.Town.SetLevel(building.Id, building.Id == TownConditions.Hall ? 2 : 1);
            var guest = TownGiftTests.NewPlayer(camp, 2);
            Call("Bind", guest.Session);
            Call("ListenToHostTown", guest.Sync);
            isGuest = true;
            camp.Play(12);
            Call("OpenTown");
            StringAssert.StartsWith("P8888888888888's town", root.Q("town-view").Q(className: "town__header").Q<Label>(className: "detail__name").text);
            return (camp, host, guest);
        }

        private void CloseAll()
        {
            if (counting != null) typeof(ProfileScreenController).GetMethod("HideCounting", Any).Invoke(counting, null);
            counting = null;
            if (isGuest)
            {
                Call("ListenToHostTown", new object[] { null });
                Call("Bind", session);
                isGuest = false;
            }
            for (int i = 0; i < 30 && (bool)Call("CloseTopWindow"); i++) { }
            root.Q("profile-screen").style.display = DisplayStyle.None;
            root.Q("skill-list").RemoveFromClassList("skill-list--collapsed");
            root.Q("merchant-toast").style.display = DisplayStyle.None;
        }

        [Test] public void EveryPageFitsWithLargerText() => Cases.Run(this);
        private void EveryPageFitsWithLargerText([ValueSource(nameof(Sizes))] Vector2Int size, [Values(110, 125, 140)] int percent)
        {
            session = Play(60, true);
            session.Fire.SawPrologue();
            PixelsPerPoint(size.x < 1920 ? 1.2f : 1f);
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { (Vector2)size });
            Larger(percent);
            CloseAll();
            var wrong = new List<string>();
            var failed = new List<string>();
            int pages = 0;
            foreach (var (name, open) in Pages())
            {
                try
                {
                    open();
                    Larger(percent);
                    var now = Faults();
                    if (now.Count > 0)
                    {
                        Larger(100);
                        foreach (string known in Faults().Keys) now.Remove(known);
                        Larger(percent);
                    }
                    wrong.AddRange(now.Select(f => $"{name} | {f.Key} | {f.Value}"));
                    pages++;
                }
                catch (InvalidOperationException e) { failed.Add($"{name}: {e.Message.Split('\n')[0]}"); }
                CloseAll();
            }
            string report = Environment.GetEnvironmentVariable("PACHARI_TEXT_REPORT") ?? Path.Combine(Application.temporaryCachePath, "larger_text");
            Directory.CreateDirectory(report);
            File.WriteAllLines(Path.Combine(report, $"{size.x}_{percent}.txt"), failed.Select(f => "NOT OPENED " + f).Append($"density {root.panel.scaledPixelsPerPoint}, {pages} pages").Concat(wrong));
            CollectionAssert.IsEmpty(failed);
            CollectionAssert.IsEmpty(wrong);
        }

        /// <summary>"Where it comes from" and "What it is for" with the longest words there are: they stay in their row, in two lines at most.</summary>
        [Test] public void TheWaysOfAnItemStayInTheirRows() => Cases.Run(this);
        private void TheWaysOfAnItemStayInTheirRows([Values(1, 99)] int level)
        {
            session = Play(level, true);
            Call("ShowItemInfo", database.FindItem("barnacled_chest"), false);
            var list = (ScrollView)root.Q("item-window").Q(className: "item-window__list");
            var wrong = new List<string>();
            foreach (var ways in new Func<ItemDefinition, List<ItemRoute>>[] { i => ItemRoutes.Sources(session, database, i), i => ItemRoutes.Uses(session, database, i) })
            {
                var all = database.AllItems.SelectMany(ways).GroupBy(r => (r.Text, r.Note, r.Open)).Select(g => g.First()).ToList();
                list.Clear();
                foreach (var way in all.OrderByDescending(r => r.Note.Length).Take(60).Union(all.OrderByDescending(r => r.Text.Length).Take(60))
                             .Union(all.OrderByDescending(r => r.Text.Length + r.Note.Length).Take(60))) list.Add((VisualElement)Call("RouteRow", way));
                Assert.GreaterOrEqual(list.childCount, 60);
                foreach (var size in Sizes)
                {
                    PixelsPerPoint(size.x < 1920 ? 1.2f : 1f);
                    typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { (Vector2)size });
                    foreach (int percent in new[] { 100, 110, 125, 140 })
                    {
                        Larger(percent);
                        foreach (var row in list.Children())
                            foreach (var word in row.Query<Label>().ToList())
                            {
                                var text = Measure(word);
                                float line = word.MeasureTextSize("X", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
                                if (text.Broken || text.Drawn.height > line * 2.5f || !Inside(text.Drawn, row.worldBound, 0.6f)) wrong.Add($"{size.x}x{size.y} at {percent}%, {Say(text)}: {text.Drawn} in {row.worldBound}");
                            }
                    }
                }
            }
            CollectionAssert.IsEmpty(wrong);
        }
    }
}
