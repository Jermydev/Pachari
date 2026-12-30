using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The sets tab of the journal: every set on the left in the order of the catalog (gathering, crafting, gear, fights, the rest),
    /// the pieces of the chosen one and its reward on the right. Also the one line when sets are finished.
    /// </summary>
    public partial class MainScreenController
    {
        private string setShown = "", setGroup = "";
        private Vector2 setListScroll, setPiecesScroll;
        private bool setSought; // the list goes to the chosen set once, wherever that stands

        private void BindItemSets(GameSession session)
        {
            (setShown, setGroup, setListScroll, setPiecesScroll, setSought) = ("", "", Vector2.zero, Vector2.zero, false);
            session.ItemSets.Finished += OnItemSetsFinished;
            session.ItemSets.Waiting += OnItemSetsWaiting;
            session.ItemSets.Changed += OnItemSetsChanged;
        }

        private void UnbindItemSets()
        {
            currentSession.ItemSets.Finished -= OnItemSetsFinished;
            currentSession.ItemSets.Waiting -= OnItemSetsWaiting;
            currentSession.ItemSets.Changed -= OnItemSetsChanged;
        }

        private void OnItemSetsChanged()
        {
            RefreshQuestNavigation();
            OnJournalChanged();
        }

        // Sets finished together share one message, so a big find never floods the screen.
        private void OnItemSetsFinished(IReadOnlyList<ItemSet> sets)
        {
            string name = sets.Count == 1 ? $"Set finished: {sets[0].Name}" : $"{sets.Count} sets finished";
            notifications.AddEvent(name, DateTime.Now);
            ShowContentToast(JournalPicture("journal"), name, sets.Count == 1 ? "Claim your reward in the journal." : "Claim your rewards in the journal.", () => ShowSet(sets[0]));
            QueueWhatNext();
        }

        private void OnItemSetsWaiting(int count)
        {
            string line = count == 1 ? "A finished set waits in your Journal." : $"{count} finished sets wait in your Journal.";
            notifications.AddEvent(line, DateTime.Now);
            ShowNotice(line, false);
        }

        private void ShowSet(ItemSet set)
        {
            (setShown, setGroup, setListScroll, setPiecesScroll, setSought) = (set.Id, "", Vector2.zero, Vector2.zero, true);
            ShowJournal(JournalTab.Sets);
        }

        private void DrawSetsTab()
        {
            var sets = currentSession.ItemSets;
            var shown = sets.All.Where(s => setGroup == "" || s.Group == setGroup).ToList();
            var chosen = shown.Find(s => s.Id == setShown);
            if (chosen == null)
            {
                // It opens at a reward that waits, so nobody has to look for it in the long list.
                chosen = shown.Find(s => sets.CanClaim(s.Id));
                setSought = chosen != null;
                setShown = (chosen ??= shown[0]).Id;
            }

            var row = Div("stories");
            journalBody.Add(row);
            var left = Div("sets__left");
            row.Add(left);
            left.Add(SetGroups());
            if (sets.ReadyCount > 0)
            {
                var all = new Button(ClaimAllSets) { name = "sets-claim-all", text = sets.ReadyCount == 1 ? "Claim your reward" : $"Claim all {sets.ReadyCount} rewards" };
                all.AddToClassList("button");
                all.AddToClassList("button--primary");
                all.AddToClassList("sets__all");
                left.Add(all);
            }
            var list = new ScrollView(ScrollViewMode.Vertical) { name = "sets-list" };
            list.AddToClassList("sets__list");
            string group = setGroup; // one group alone needs no heading: its button says it
            foreach (var set in shown)
            {
                if (set.Group != group) list.Add(Words(group = set.Group, "sets__heading"));
                list.Add(SetButton(set, set == chosen));
            }
            left.Add(list);
            KeepScroll(list, setListScroll, at => setListScroll = at);
            if (setSought) GoTo(list, list.Q<Button>("set-" + setShown));
            setSought = false;
            row.Add(SetSheet(chosen));
        }

        // As soon as the list is laid out (before that nothing has a height), with room above, so the heading or the sets before it can be seen as well.
        private static void GoTo(ScrollView list, VisualElement row)
        {
            void Once(GeometryChangedEvent _)
            {
                list.contentContainer.UnregisterCallback<GeometryChangedEvent>(Once);
                list.schedule.Execute(() =>
                {
                    // It begins at a whole line, so no name is cut off at the upper edge.
                    float top = 0;
                    foreach (var line in row.parent.Children()) if (line.layout.yMin <= row.layout.yMin - 60) top = line.layout.yMin;
                    list.scrollOffset = new Vector2(0, top);
                });
            }
            list.contentContainer.RegisterCallback<GeometryChangedEvent>(Once);
        }

        // Only the sheet on the right changes: the long list stays as it is, with its place and the focus on it.
        private void ShowSheetOf(ItemSet set, Button button)
        {
            if (setShown == set.Id) return;
            (setShown, setPiecesScroll) = (set.Id, Vector2.zero);
            button.parent.Query<Button>(className: "stories__story--shown").ForEach(b => b.RemoveFromClassList("stories__story--shown"));
            button.AddToClassList("stories__story--shown");
            var sheet = journalBody.Q(className: "sets__sheet");
            var row = sheet.parent;
            sheet.RemoveFromHierarchy();
            row.Add(SetSheet(set));
        }

        private VisualElement SetGroups()
        {
            var groups = Div("sets__groups");
            foreach (string group in ItemSetCatalog.Groups.Prepend(""))
            {
                string name = group;
                int ready = name == "" ? 0 : currentSession.ItemSets.All.Count(s => s.Group == name && currentSession.ItemSets.CanClaim(s.Id));
                var button = SmallButton(name == "" ? "All" : ready > 0 ? $"{name} ({ready})" : name, () => { (setGroup, setListScroll) = (name, Vector2.zero); DrawJournal(); });
                button.name = "sets-group-" + (name == "" ? "all" : name.ToLowerInvariant());
                button.AddToClassList("sets__group");
                button.EnableInClassList("records-selected", setGroup == name);
                groups.Add(button);
            }
            return groups;
        }

        private Button SetButton(ItemSet set, bool shown)
        {
            var sets = currentSession.ItemSets;
            var button = new Button { name = "set-" + set.Id };
            button.clicked += () => ShowSheetOf(set, button);
            button.AddToClassList("records-row");
            button.AddToClassList("stories__story");
            button.AddToClassList("sets__set");
            button.EnableInClassList("stories__story--shown", shown);
            button.EnableInClassList("sets__set--claimed", sets.IsClaimed(set.Id));
            button.Add(Words(set.Name, "stories__name"));
            bool ready = sets.CanClaim(set.Id);
            var state = Words(ready ? "Finished! Claim your reward" : sets.IsClaimed(set.Id) ? "Finished" : $"{sets.FoundIn(set)} of {set.Pieces.Count}", "stories__count");
            state.EnableInClassList("stories__count--new", ready);
            button.Add(state);
            return button;
        }

        /// <summary>The chosen set: how far it is, its reward, and every piece.</summary>
        private VisualElement SetSheet(ItemSet set)
        {
            var sets = currentSession.ItemSets;
            int found = sets.FoundIn(set);
            var sheet = Div("sets__sheet");
            var head = Div("sets__head");
            var words = Div("sets__words");
            words.Add(Words(set.Name, "journal__title", "sets__title"));
            words.Add(Words((found == set.Pieces.Count ? $"All {found} " : $"{found} of {set.Pieces.Count} ") + (set.Kind == SetKind.Monsters ? "beaten" : "found"), "sets__progress"));
            words.Add(Words("Reward: " + RewardText(set), "sets__reward"));
            head.Add(words);
            if (sets.CanClaim(set.Id))
            {
                var claim = new Button(() => ClaimSet(set)) { name = "set-claim", text = "Claim reward" };
                claim.AddToClassList("button");
                claim.AddToClassList("button--primary");
                claim.AddToClassList("sets__claim");
                head.Add(claim);
            }
            else if (sets.IsClaimed(set.Id)) head.Add(Words("Claimed", "sets__claimed"));
            sheet.Add(head);
            var bar = Div("pet-growth__bar", "sets__bar");
            var fill = Div("pet-growth__fill");
            fill.style.width = Length.Percent(100f * found / set.Pieces.Count);
            bar.Add(fill);
            sheet.Add(bar);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "set-pieces" };
            scroll.AddToClassList("sets__pieces");
            var grid = Div("sets__grid");
            foreach (string piece in set.Pieces) grid.Add(PieceTile(set, piece));
            scroll.Add(grid);
            sheet.Add(scroll);
            KeepScroll(scroll, setPiecesScroll, at => setPiecesScroll = at);
            return sheet;
        }

        private string RewardText(ItemSet set)
        {
            string title = set.Title != null ? $"the title {set.Title}" : null, trophy = TrophyCatalog.For(database).ForSet(set) != null ? "a trophy for your camp" : null;
            var more = new[] { title, trophy }.Where(t => t != null).ToList();
            return $"{set.GoldReward:N0} gold" + (more.Count == 0 ? "" : more.Count == 1 ? " and " + more[0] : $", {more[0]} and {more[1]}");
        }

        /// <summary>
        /// One piece: its picture and name. While the player does not know it, it is three question marks, and only the hover text says
        /// where to look. One they know but do not have any more, such as what a found recipe makes, is a dark shape with its name.
        /// </summary>
        private VisualElement PieceTile(ItemSet set, string piece)
        {
            bool has = currentSession.ItemSets.Has(set, piece);
            var (picture, name, hint, open) = AboutPiece(set, piece, has);
            var tile = new Button(() => open?.Invoke()) { name = "piece-" + piece, tooltip = hint };
            tile.AddToClassList("records-row");
            tile.AddToClassList("sets__piece");
            tile.EnableInClassList("sets__piece--missing", !has);
            if (name == null)
            {
                tile.AddToClassList("sets__piece--unknown");
                tile.Add(UnknownPicture("sets__picture"));
                tile.Add(Words(Finds.Unknown, "sets__name", "unknown-name"));
                return tile;
            }
            var image = ContractImage(picture, "sets__picture");
            if (!has) image.tintColor = CompanionArt.SilhouetteTint;
            else GearPicture.ShowSmall(image, picture);
            tile.Add(image);
            tile.Add(Words(name, "sets__name"));
            if (set.Kind == SetKind.Items) RegisterItemTooltip(tile, database.FindItem(piece));
            return tile;
        }

        /// <summary>No name for what the player does not know.</summary>
        private (Texture2D picture, string name, string hint, Action open) AboutPiece(ItemSet set, string piece, bool has)
        {
            switch (set.Kind)
            {
                case SetKind.Companions:
                    var pet = CompanionCatalog.Find(piece);
                    var pets = currentSession.Companions;
                    return (CompanionArt.Icon(pet, pets.StageOf(piece)), has ? $"{pet.Name} the {pets.KindOf(pet)}" : null,
                        has ? pet.Blurb : $"May join you while you train {SkillName(pet.SkillId)}.", () => { CloseFightWindow(); OpenBoardTab(BoardTab.Companions); });
                case SetKind.Pages:
                    var page = Stories.FindPage(piece);
                    string number = $"Page {page.Story.Pages.ToList().IndexOf(page) + 1}";
                    return (JournalPicture("story_page"), has ? number : null, has ? StorySwitch.IsOn ? "Read it under Stories" : "You have this page" : page.Hint, () => { storyShown = page.Story.Id; ShowJournal(JournalTab.Stories); });
                case SetKind.Recipes:
                    var made = database.FindAction(piece).Item;
                    return (made.Icon, has ? made.DisplayName : null, has ? "See it under Secret recipes" : SecretRecipes.Find(piece)?.Hint, () => ShowJournal(JournalTab.Recipes));
                case SetKind.Monsters:
                    var enemy = MonsterOf(piece);
                    if (!currentSession.Finds.IsMet(piece))
                        return (null, null, $"Not met yet\nLevel {enemy.Level}, {currentSession.Book.PlacesOf(piece).FirstOrDefault()?.Name}. Click to go there.", () => { CloseFightWindow(); GoToMonster(piece); });
                    return (enemy.Icon, enemy.DisplayName, has ? "Open it in your monster book" : "Not beaten yet. Click to see where it lives.", () => ShowRecords("monster", piece));
                default:
                    var item = database.FindItem(piece);
                    if (currentSession.Finds.IsKnown(item)) return (item.Icon, item.DisplayName, null, () => ShowItemInfo(item));
                    string from = currentSession.Finds.HintFor(item);
                    return (null, null, "Not found yet" + (from.Length > 0 ? "\n" + from : ""), null);
            }
        }

        // The set of all monsters asks for each of them.
        private Dictionary<string, CombatEnemyDefinition> monsterOf;
        private CombatEnemyDefinition MonsterOf(string id) => (monsterOf ??= RecordEnemies().ToDictionary(e => e.Id))[id];

        private void ClaimSet(ItemSet set)
        {
            if (currentSession.ItemSets.Claim(set.Id) > 0) TellAboutClaim($"Reward for {set.Name}: {RewardText(set)}.{(set.Title != null ? " " + WearTitleHint : "")}");
        }

        private void ClaimAllSets()
        {
            var ready = currentSession.ItemSets.All.Where(s => currentSession.ItemSets.CanClaim(s.Id)).ToList();
            if (ready.Count == 1) { ClaimSet(ready[0]); return; }
            long gold = ready.Sum(s => currentSession.ItemSets.Claim(s.Id));
            if (gold > 0) TellAboutClaim($"Rewards for {ready.Count} sets: {gold:N0} gold.");
        }

        private void TellAboutClaim(string text)
        {
            notifications.AddEvent(text, DateTime.Now);
            ShowNotice(text, false);
            SoundEffects.PlayCue(Cue.Claim);
        }

        /// <summary>A list that is drawn again stays where the player had it.</summary>
        private static void KeepScroll(ScrollView scroll, Vector2 at, Action<Vector2> moved)
        {
            scroll.schedule.Execute(() =>
            {
                scroll.scrollOffset = at;
                scroll.verticalScroller.valueChanged += _ => moved(scroll.scrollOffset);
            });
        }
    }
}
