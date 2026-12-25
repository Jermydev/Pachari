using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class MainScreenController
    {
        private VisualElement recordsOverlay;
        private bool IsRecordsOpen => recordsOverlay != null;

        private void CloseRecords()
        {
            recordsOverlay?.RemoveFromHierarchy();
            recordsOverlay = null;
        }

        private static T RecordElement<T>(VisualElement parent, T element, string style) where T : VisualElement
        {
            element.AddToClassList("records-" + style);
            parent.Add(element);
            return element;
        }

        private static Button RecordButton(VisualElement parent, string title, Action action) =>
            RecordElement(parent, new Button(action) { text = PhoneWords.For(title) }, "button");

        private static Label RecordLabel(VisualElement parent, string text, string style) =>
            RecordElement(parent, new Label(PhoneWords.For(text)) { enableRichText = false }, style);

        private static string RecordTime(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (t.Days > 0) return $"{t.Days:N0}d {t.Hours:00}h {t.Minutes:00}m";
            return t.TotalHours >= 1 ? $"{(long)t.TotalHours:N0}h {t.Minutes:00}m" : $"{t.Minutes}m {t.Seconds:00}s";
        }

        private static VisualElement RecordRow(VisualElement parent, string title, string note, string value,
            Texture2D image = null, bool muted = false, Action open = null)
        {
            VisualElement row = open == null ? new VisualElement() : new Button(open);
            RecordElement(parent, row, "row");
            if (muted) row.AddToClassList("records-muted");
            if (image != null)
                RecordElement(row, new Image { image = image, scaleMode = ScaleMode.ScaleToFit }, "icon");
            var body = RecordElement(row, new VisualElement(), "body");
            RecordLabel(body, title, "name");
            if (!string.IsNullOrEmpty(note)) RecordLabel(body, note, "note");
            RecordLabel(row, value, "value");
            return row;
        }

        /// <summary>A row for an item the player knows: all of it shows the item card.</summary>
        private void RecordItem(VisualElement parent, Pachari.Items.ItemDefinition item, string note, string value, bool muted = false) =>
            RegisterItemTooltip(RecordRow(parent, item.DisplayName, note, value, item.Icon, muted), item);

        private static void UnknownRow(ScrollView list, string hint)
        {
            RecordRow(list, Finds.Unknown, hint, "Not found yet", null, true);
            var row = list[list.childCount - 1];
            row.Insert(0, UnknownPicture("records-icon"));
            row.Q<Label>(className: "records-name").AddToClassList("unknown-name");
        }

        private IEnumerable<CombatEnemyDefinition> RecordEnemies() =>
            database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves).Select(w => w.Enemy))
                .Where(e => e != null).GroupBy(e => e.Id).Select(g => g.First());

        private void ShowRecords(string page, string skillId = null)
        {
            CloseRecords();
            if (uiRoot == null || currentSession == null || database == null) return;
            var skills = database.Skills.Where(s => s != null).ToList();
            var selectedSkill = skills.FirstOrDefault(s => s.Id == skillId);
            if (page == "skill" && selectedSkill == null) page = "skills";
            var selectedEnemy = page == "monster" ? RecordEnemies().FirstOrDefault(e => e.Id == skillId) : null;
            if (page == "monster" && selectedEnemy == null) page = "monsters";
            var stats = currentSession.Statistics;
            var shade = recordsOverlay = RecordElement(uiRoot, new VisualElement { name = "records-overlay", focusable = true }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseRecords(); });
            shade.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Escape) return;
                e.StopPropagation();
                CloseRecords();
            });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("you-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordElement(header, new VisualElement(), "book");
            RecordLabel(header, "You", "title");
            RecordButton(header, "Close", CloseRecords);
            var tabs = RecordElement(panel, new VisualElement(), "tabs");
            foreach (var tab in new[] { "you", "skills", "items", "monsters", "quests", "pets", "titles", "achievements", "progress", "stats" })
            {
                string name = tab == "you" ? "Overview" : tab == "stats" ? "Statistics" : tab == "pets" ? "Companions" : char.ToUpperInvariant(tab[0]) + tab.Substring(1);
                var button = RecordButton(tabs, name, () => ShowRecords(tab));
                button.EnableInClassList("records-selected", page == tab || (page == "skill" && tab == "skills") || (page == "monster" && tab == "monsters") || ((page == "sets" || page == "set") && tab == "items"));
            }

            var summary = RecordElement(panel, new VisualElement(), "summary");
            var heading = RecordLabel(summary, "", "heading");
            var count = RecordLabel(summary, "", "count");
            var bar = RecordElement(panel, new VisualElement(), "bar");
            var fill = RecordElement(bar, new VisualElement(), "fill");
            void Progress(string label, int amount, int total)
            {
                heading.text = label;
                float percent = total > 0 ? 100f * amount / total : 0;
                count.text = $"{amount:N0} / {total:N0}  ({Math.Floor(percent * 10) / 10:0.#}%)";
                fill.style.width = Length.Percent(percent);
            }
            var controls = RecordElement(panel, new VisualElement(), "controls");
            var list = RecordElement(panel, new ScrollView(ScrollViewMode.Vertical), "list");
            void Section(string title) => RecordLabel(list, title, "section");
            void SkillRows()
            {
                foreach (var skill in skills)
                {
                    long xp = playerSkills.GetXp(skill.Id);
                    int level = playerSkills.GetLevel(skill.Id);
                    RecordRow(list, skill.DisplayName, level >= XpTable.MaxLevel ? $"{xp:N0} XP" : $"{xp:N0} XP  ·  {XpPercent(xp):0.0}% of the way to level {XpTable.MaxLevel}",
                        $"Level {level}   >", skill.Icon, false, () => ShowRecords("skill", skill.Id));
                }
            }

            switch (page)
            {
                case "items":
                {
                    // What is unknown is "???" here as well, and not in the order of its names.
                    var seen = database.AllItems.Where(i => i != null && currentSession.ItemSets.HasItem(i.Id)).Select(i => i.Id).ToHashSet();
                    var items = database.AllItems.Where(i => i != null).OrderByDescending(i => seen.Contains(i.Id))
                        .ThenBy(i => seen.Contains(i.Id) ? i.DisplayName : "").ToList();
                    Progress("Items found", items.Count(i => seen.Contains(i.Id)), items.Count);
                    RecordButton(controls, "Sets in your journal", () => { CloseRecords(); ShowJournal(JournalTab.Sets); });
                    RecordBrowser(controls, list, items, i => i.DisplayName, i => seen.Contains(i.Id), "Found", i =>
                    {
                        bool found = seen.Contains(i.Id);
                        if (!found && !currentSession.Finds.IsKnown(i)) { UnknownRow(list, currentSession.Finds.HintFor(i)); return; }
                        RecordItem(list, i, i.Rarity, found ? "Found" : "Not found yet", !found);
                        GearLook.MarkName(list[list.childCount - 1].Q<Label>(), i);
                    });
                    break;
                }
                case "monsters":
                {
                    var enemies = RecordEnemies().OrderBy(e => e.Level).ToList();
                    var book = currentSession.Book;
                    bool Fought(CombatEnemyDefinition e) => stats.MonstersFought.TryGetValue(e.Id, out long n) && n > 0;
                    Progress("Monsters fought", enemies.Count(Fought), enemies.Count);
                    count.text += $"  ·  {book.FinishedPlaces} of {book.Places.Count} places finished" + (book.TotalGoldPercentFromPlaces > 0 ? $"  ·  +{book.TotalGoldPercentFromPlaces}% gold from fights" : "");
                    RecordBrowser(controls, list, enemies, e => e.DisplayName, Fought, "Fought", e =>
                    {
                        long kills = book.Kills(e.Id);
                        stats.MonstersFought.TryGetValue(e.Id, out long n);
                        long golden = currentSession.Combat.GoldenCount(e.Id);
                        RecordRow(list, e.DisplayName, $"Level {e.Level}" + (e.IsBoss ? "   /   Boss" : "") + (golden > 0 ? $"   /   {GoldenText(golden)}" : ""),
                            n > 0 || kills > 0 ? StepsText(e, kills) + "   >" : "Not fought yet   >", e.Icon, n <= 0 && kills <= 0,
                            () => ShowRecords("monster", e.Id));
                    });
                    break;
                }
                case "monster":
                    DrawMonsterPage(selectedEnemy, list, controls, heading, count, fill);
                    break;
                case "you":
                    DrawYouPage(list, heading, count, bar);
                    break;
                case "achievements":
                    DrawAchievementRecords(list, controls, Progress);
                    break;
                case "titles":
                    DrawTitlesPage(list, controls, Progress);
                    break;
                case "quests":
                {
                    var quests = currentSession.Quests;
                    var done = new HashSet<string>(quests.GetCompleted().Select(q => q.Id));
                    Progress("Quests completed", done.Count, quests.Definitions.Count);
                    RecordBrowser(controls, list, quests.Shown.ToList(), q => q.Title, q => done.Contains(q.Id), "Completed", q =>
                        RecordRow(list, q.Title, $"Act {q.ActNumber}   /   {q.ActTitle}",
                            done.Contains(q.Id) ? "Done" : "Not done yet", null, !done.Contains(q.Id), HasStoryText(q) ? () => ReadQuest(q) : null));
                    break;
                }
                case "pets":
                    heading.text = "Companions";
                    count.text = $"{currentSession.Companions.FoundCount} of {Pachari.Game.CompanionCatalog.All.Count} found";
                    bar.style.display = DisplayStyle.None;
                    // The same words and pictures as on the Quest Board.
                    foreach (var pet in Pachari.Game.CompanionCatalog.All)
                    {
                        bool known = currentSession.Companions.Has(pet.Id);
                        RecordRow(list, known ? $"{pet.Name} the {currentSession.Companions.KindOf(pet)}" : "Not found yet", known ? $"{CompanionGrowth.StageName(currentSession.Companions.StageOf(pet.Id))}. {pet.Blurb}" : $"May join you while you train {SkillName(pet.SkillId)}.",
                            known ? "Found" : "", CompanionArt.Icon(pet, currentSession.Companions.StageOf(pet.Id)), !known);
                        if (!known && list.contentContainer.Children().Last().Q<Image>() is { } picture) picture.tintColor = CompanionArt.SilhouetteTint;
                    }
                    break;
                case "progress":
                    DrawProgressPage(list, heading, count, bar);
                    break;
                case "stats":
                    heading.text = currentSession.ProfileName;
                    count.text = $"Total level {playerSkills.TotalLevel(skills):N0}";
                    bar.style.display = DisplayStyle.None;
                    int days = Math.Max(0, (DateTime.UtcNow - currentSession.CreatedUtc).Days);
                    RecordRow(list, "Profile age", "Started on " + currentSession.CreatedUtc.ToLocalTime().ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture),
                        days == 1 ? "1 day" : $"{days:N0} days");
                    RecordRow(list, "Time played", "", RecordTime(stats.PlaytimeSeconds));
                    RecordRow(list, "Work with the game open", "Farming counts beside other work.", RecordTime(skills.Sum(s => stats.ForSkill(s.Id).OnlineSeconds)));
                    RecordRow(list, "Work with the game closed", "", RecordTime(skills.Sum(s => stats.ForSkill(s.Id).OfflineSeconds)));
                    RecordRow(list, "Actions completed", "", skills.Sum(s => stats.ForSkill(s.Id).ActionsCompleted).ToString("N0"));
                    RecordRow(list, "Total XP", "", skills.Sum(s => playerSkills.GetXp(s.Id)).ToString("N0"));
                    RecordRow(list, "Gold", "What you have now.", currentSession.Gold.ToString("N0"));
                    Section("Your skills");
                    SkillRows();
                    break;
                case "skill":
                    var detail = stats.ForSkill(selectedSkill.Id);
                    int lv = playerSkills.GetLevel(selectedSkill.Id);
                    heading.text = selectedSkill.DisplayName + "  ·  Level " + lv;
                    long experience = playerSkills.GetXp(selectedSkill.Id);
                    if (currentSession.Maxed.Of(selectedSkill.Id) is { } maxed)
                    {
                        var again = new Button(() => { CloseRecords(); ShowSkillParty(maxed, false); }) { text = $"See your level {XpTable.MaxLevel} card", name = "records-level99" };
                        again.AddToClassList("button");
                        again.AddToClassList("records__level99");
                        controls.Add(again);
                    }
                    count.text = $"{experience:N0} XP" + (lv >= XpTable.MaxLevel ? "" : $"  ·  {XpPercent(experience):0.0}% of the way to level {XpTable.MaxLevel}");
                    fill.style.width = Length.Percent(XpPercent(experience));
                    RecordRow(list, "Work with the game open", "", RecordTime(detail.OnlineSeconds));
                    RecordRow(list, "Work with the game closed", "", RecordTime(detail.OfflineSeconds));
                    RecordRow(list, "Actions completed", "", detail.ActionsCompleted.ToString("N0"));
                    RecordSkillItems(list, selectedSkill, detail.FoundItemIds);
                    var fought = RecordEnemies().Where(e => detail.MonstersFought.ContainsKey(e.Id)).ToList();
                    if (fought.Count > 0)
                    {
                        Section("Monsters fought");
                        foreach (var e in fought)
                            RecordRow(list, e.DisplayName, "", detail.MonstersFought[e.Id].ToString("N0"), e.Icon);
                    }
                    break;
                default:
                    Progress("Skills at max level", skills.Count(s => playerSkills.GetLevel(s.Id) >= XpTable.MaxLevel), skills.Count);
                    SkillRows();
                    break;
            }
            if (controls.childCount == 0) controls.style.display = DisplayStyle.None;
            shade.Focus();
        }

        private void RecordSkillItems(ScrollView list, SkillDefinition skill, IEnumerable<string> ids)
        {
            var special = new HashSet<string>();
            foreach (var action in skill.Actions)
            {
                if (action == null) continue;
                foreach (var drop in action.ChanceDrops)
                    if (drop.item != null) special.Add(drop.item.Id);
                foreach (var table in action.RodTables)
                    if (table?.catches != null)
                        foreach (var fish in table.catches)
                            if (fish.rare && fish.item != null) special.Add(fish.item.Id);
            }
            foreach (var enemy in RecordEnemies())
                foreach (var drop in enemy.Drops)
                    if (drop?.Item != null && drop.ChancePercent < 100) special.Add(drop.Item.Id);
            foreach (var dungeon in database.Dungeons)
                foreach (var drop in dungeon.ChestDrops)
                    if (drop?.Item != null) special.Add(drop.Item.Id);

            var found = ids.Distinct().Select(database.FindItem).Where(i => i != null).OrderBy(i => i.DisplayName).ToList();
            bool Special(Pachari.Items.ItemDefinition item) => special.Contains(item.Id) ||
                item.Rarity is "Rare" or "Trophy" or "Valuable" or "Unique" or "Chest";
            var highlights = found.Where(Special).ToList();
            RecordLabel(list, $"Special finds   /   {highlights.Count:N0}", "section");
            if (highlights.Count == 0) RecordLabel(list, "No special finds recorded yet.", "empty");
            foreach (var item in highlights)
                RecordItem(list, item, "", string.IsNullOrEmpty(item.Rarity) ? "Bonus loot" : item.Rarity);
            var regular = found.Where(i => !Special(i)).ToList();
            if (regular.Count == 0) return;
            RecordLabel(list, $"Other items found   /   {regular.Count:N0}", "section");
            foreach (var item in regular) RecordItem(list, item, "", "Found");
        }

        // Build a single page at a time, including when filtering a large item catalogue.
        private static void RecordBrowser<T>(VisualElement controls, ScrollView list, IReadOnlyList<T> entries,
            Func<T, string> name, Func<T, bool> complete, string filter, Action<T> draw)
        {
            const int size = 40;
            int index = 0;
            bool onlyComplete = false;
            var query = RecordElement(controls, new TextField("Search"), "search");
            var toggle = RecordButton(controls, filter + " only", null);
            var prev = RecordButton(controls, "<", null);
            var pageLabel = RecordLabel(controls, "", "page");
            var next = RecordButton(controls, ">", null);
            toggle.clicked += () =>
            {
                onlyComplete = !onlyComplete;
                toggle.EnableInClassList("records-selected", onlyComplete);
                index = 0;
                Render();
            };
            prev.clicked += () => { index--; Render(); };
            next.clicked += () => { index++; Render(); };
            query.RegisterValueChangedCallback(_ => { index = 0; Render(); });
            Render();

            void Render()
            {
                var text = query.value?.Trim() ?? "";
                var matches = entries.Where(e => (!onlyComplete || complete(e)) &&
                    name(e).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                int pages = Math.Max(1, (matches.Count + size - 1) / size);
                index = Mathf.Clamp(index, 0, pages - 1);
                pageLabel.text = $"{index + 1} / {pages}";
                prev.SetEnabled(index > 0);
                next.SetEnabled(index + 1 < pages);
                list.Clear();
                list.scrollOffset = Vector2.zero;
                if (matches.Count == 0) RecordLabel(list, "No matching records.", "empty");
                foreach (var item in matches.Skip(index * size).Take(size)) draw(item);
            }
        }
    }
}
