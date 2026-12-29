using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The list of dungeons: their cards, what opens them and what to bring.</summary>
    public sealed partial class CombatPanel
    {
        // The large pictures of the place that is looked at, and of the waves of the dungeon that is fought.
        private readonly PicturesAhead placeAhead = new(), fightAhead = new();

        private void BuildDungeonView()
        {
            dungeonView.Clear();
            dungeonChoices.Clear();
            dungeonLevelLabels.Clear();
            dungeonRules.Clear();
            dungeonBrings.Clear();
            dungeonPotions.Clear();
            dungeonSlots.Clear();
            dungeonKinds.Clear();
            dungeonTaken.Clear();
            dungeonStartButtons.Clear();
            if (database.DungeonBackdrop != null) dungeonView.style.backgroundImage = new StyleBackground(database.DungeonBackdrop);
            var head = Box("enemies__head");
            head.Add(BackToPlaces("dungeons-back"));
            head.Add(Text("Dungeons", "combat-region__title"));
            dungeonView.Add(head);
            dungeonView.Add(DungeonExtras);

            dungeonTabs.Clear();
            var layout = new VisualElement();
            layout.AddToClassList("combat-browser-layout");
            var picker = dungeonPicker = new ScrollView(ScrollViewMode.Vertical);
            picker.AddToClassList("combat-area-picker");
            dungeonDetails = new ScrollView(ScrollViewMode.Vertical);
            dungeonDetails.AddToClassList("combat-enemy-browser");
            layout.Add(picker);
            layout.Add(dungeonDetails);
            dungeonView.Add(layout);
            foreach (var dungeon in database.Dungeons)
            {
                if (dungeon == null) continue;
                var card = new VisualElement();
                card.AddToClassList("dungeon-card");
                var top = new VisualElement();
                top.AddToClassList("dungeon-card__header");
                var title = new Label(dungeon.DisplayName);
                title.AddToClassList("dungeon-card__title");
                var level = new Label(DungeonLevelText(dungeon));
                dungeonLevelLabels.Add(level);
                level.AddToClassList("combat-region__level");
                top.Add(title);
                top.Add(level);
                card.Add(top);
                var start = new Button(() =>
                {
                    if (combat != null && combat.StartDungeon(dungeon, selectedCombatSkill)) HideEncounters(); else ShowStartProblem();
                }) { text = "Enter Dungeon" };
                start.AddToClassList("button");
                start.AddToClassList("button--primary");
                start.AddToClassList("dungeon-start");
                card.Add(start);
                // Before everything that has to be scrolled to: how safe it is belongs to the click.
                var bring = new Label { name = "dungeon-bring" };
                bring.AddToClassList("dungeon-bring");
                dungeonBrings.Add(bring);
                card.Add(bring);
                dungeonPotions.Add(ButtonBelow(card, "dungeon-potions", () => PotionsWanted?.Invoke()));
                dungeonPotions[^1].text = "Get potions";
                Button slot = null;
                slot = ButtonBelow(card, "dungeon-slot", () => PutPotionIn(slot, start));
                dungeonSlots.Add(slot);
                AddBestForDungeon(card, dungeon);
                var description = new Label(dungeon.Description);
                description.AddToClassList("combat-region__description");
                card.Add(description);
                var waveList = new VisualElement();
                waveList.AddToClassList("dungeon-waves");
                int waveIndex = 0;
                foreach (var wave in dungeon.Waves)
                {
                    waveIndex++;
                    var waveRow = new VisualElement();
                    waveRow.AddToClassList("dungeon-wave");
                    var image = new Image { image = wave?.Enemy?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    image.AddToClassList("dungeon-wave__icon");
                    var waveText = new VisualElement();
                    waveText.style.flexShrink = 1;
                    waveText.style.minWidth = 0;
                    var waveName = new Label($"{(wave?.Enemy?.IsBoss == true && waveIndex == dungeon.Waves.Count ? "BOSS" : $"WAVE {waveIndex}")}  ·  {wave?.Count ?? 0} × {wave?.Enemy?.DisplayName ?? "Unknown"}");
                    waveName.AddToClassList("dungeon-wave__name");
                    var waveInfo = new Label(wave?.Enemy == null ? "" : $"Level {wave.Enemy.Level} · {wave.Enemy.MaximumHealth:N0} health · {(wave.Enemy.WeakTo.Count > 0 ? "weak to " + DamageWords.Kinds(wave.Enemy.WeakTo) : "no weakness")}");
                    waveInfo.AddToClassList("dungeon-wave__info");
                    if (wave?.Enemy != null && !StoryNames.IsHidden(wave.Enemy.Id) && BossMoves.Of(wave.Enemy.Id) is { Count: > 0 } moves)
                        waveRow.tooltip = "Its moves:\n" + string.Join("\n", moves.Select(m => $"{m.Name}: {m.Text}"));
                    waveText.Add(waveName);
                    waveText.Add(waveInfo);
                    waveRow.Add(image);
                    waveRow.Add(waveText);
                    waveList.Add(waveRow);
                }
                card.Add(waveList);
                var rule = new BossRuleCard();
                dungeonRules.Add(rule);
                card.Add(rule);
                var chestPreview = new VisualElement();
                chestPreview.AddToClassList("dungeon-preview");
                var chestHeading = new Label($"{dungeon.Chest?.DisplayName ?? "Sealed chest"}  ·  you get one of these");
                chestHeading.AddToClassList("encounter-kicker");
                chestPreview.Add(chestHeading);
                foreach (var drop in dungeon.ChestDrops)
                    if (drop?.Item != null) chestPreview.Add(CreateDropChip(drop));
                card.Add(chestPreview);
                dungeonChoices.Add(dungeon);
                dungeonStartButtons.Add(start);
                int index = dungeonTabs.Count;
                var tab = new Button(() => SelectDungeon(index));
                tab.AddToClassList("combat-area-choice");
                tab.AddToClassList("dungeon-tab");
                picker.Add(tab);
                dungeonTabs.Add(tab);
                dungeonDetails.Add(card);
            }
            SelectDungeon(selectedDungeon);
        }

        // Below the line that says how well prepared the player is. Hidden until that line needs it.
        private static Button ButtonBelow(VisualElement card, string name, System.Action clicked)
        {
            var button = new Button(clicked) { name = name };
            button.AddToClassList("button");
            button.style.alignSelf = Align.FlexStart;
            button.style.marginBottom = 8; // the line "Best here" below it belongs to the next button
            button.style.display = DisplayStyle.None;
            card.Add(button);
            return button;
        }

        // Only what stands on the button goes in. Then it is gone, so the controller goes on to the way in.
        private void PutPotionIn(Button button, Button start)
        {
            if (combat == null || button.userData is not ItemDefinition potion || !combat.TryEquipItem("combat", EquipmentSlot.Potion, potion)) return;
            if (start.enabledSelf) start.Focus();
            RefreshDungeonGates();
        }

        private void SelectDungeon(int index)
        {
            if (dungeonTabs.Count == 0) return;
            selectedDungeon = Mathf.Clamp(index, 0, dungeonTabs.Count - 1);
            dungeonDetails.scrollOffset = Vector2.zero;
            if (shownList == FightList.Dungeons) placeAhead.Ask(dungeonChoices[selectedDungeon]);
            dungeonView.style.backgroundImage = DungeonScenes.Style(DungeonScenes.Of(dungeonChoices[selectedDungeon].Id) ?? database.DungeonBackdrop);
            if (combat != null) RefreshDungeonGates();
        }

        private void RefreshDungeonGates()
        {
            for (int i = 0; i < dungeonStartButtons.Count && i < dungeonChoices.Count; i++)
            {
                var dungeon = dungeonChoices[i];
                bool levelMet = combat != null && combat.CanEnter(dungeon.RecommendedLevel, selectedCombatSkill);
                bool unlocked = levelMet && combat.Gate(dungeon.Id).Length == 0;
                var tab = dungeonTabs[i];
                bool selected = i == selectedDungeon;
                var gate = (combat?.Gate(dungeon.Id) ?? "").Replace(" · ", "\n"); // one thing to do on each line
                string level = levelMet ? "" : $"Needs {CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel}";
                var status = unlocked ? $"<color=#9ed788>Level {dungeon.RecommendedLevel} and up</color>"
                    : $"<color=#ff9186>{level}{(level.Length > 0 && gate.Length > 0 ? "\n" : "")}{gate}</color>";
                tab.text = $"{dungeon.DisplayName}\n{status}";
                tab.EnableInClassList("dungeon-tab--locked", !unlocked);
                tab.EnableInClassList("combat-area-choice--selected", selected);
                dungeonStartButtons[i].parent.style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
                dungeonStartButtons[i].parent.EnableInClassList("dungeon-card--locked", !unlocked);
                dungeonStartButtons[i].SetEnabled(unlocked);
                dungeonRules[i].Show(BossRules.ToShow(dungeon, combat), selectedCombatSkill, combat, database);
                if (selected) { ShowWhatToBring(dungeonBrings[i], dungeon, unlocked); RefreshBestForDungeon(i, dungeon); }
                if (i < dungeonLevelLabels.Count)
                    dungeonLevelLabels[i].text = unlocked ? DungeonLevelText(dungeon) : NeedsText(DungeonLevelText(dungeon), levelMet, gate);
                dungeonStartButtons[i].text = unlocked ? "Enter the dungeon" : levelMet ? "Closed" : $"Needs {CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel}";
            }
        }

        /// <summary>Under "Enter the dungeon": how well prepared the player is, in words. When it is the potions, a button puts in the ones of the bank that will do, or leads to the shop.</summary>
        private void ShowWhatToBring(Label line, DungeonDefinition dungeon, bool unlocked)
        {
            line.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
            int card = dungeonBrings.IndexOf(line);
            var toShop = dungeonPotions[card];
            var toSlot = dungeonSlots[card];
            toShop.style.display = toSlot.style.display = DisplayStyle.None;
            isTryingOut = false;
            if (!unlocked) return;
            var (text, ready) = combat.WhatToBringSoon(dungeon, selectedCombatSkill, out bool known);
            isTryingOut = !known;
            // Below it how long everything lasts in there. Whoever can't do it at all falls before.
            bool lasts = known && !combat.CanBeCrushed(dungeon, selectedCombatSkill) && combat.NeedOf(dungeon, selectedCombatSkill).CanFinish;
            line.text = BringText(combat, dungeon, selectedCombatSkill, text, ready, lasts);
            line.EnableInClassList("dungeon-bring--bad", !ready);
            if (!known || ready || !combat.LacksPotions(dungeon, selectedCombatSkill) || combat.LacksArrows(dungeon, selectedCombatSkill)) return;
            var better = combat.PotionToPutIn(dungeon, selectedCombatSkill, out bool isFound);
            isTryingOut = !isFound; // with an empty slot the line is there at once, and the kinds of the bank are still tried out
            if (!isFound || better == null && text.Contains(CombatManager.OldArmourText)) return; // then no potion that can be bought now makes up for the armour
            toSlot.userData = better;
            toSlot.text = better == null ? "" : $"Put {better.DisplayName}s in the slot";
            (better == null ? toShop : toSlot).style.display = DisplayStyle.Flex;
        }

        // Somebody who is prepared reads it in green. But what runs out before the end of the dungeon stands in the colour of a card that is not ready (dungeon-bring--bad).
        internal static string BringText(CombatManager combat, DungeonDefinition dungeon, string style, string text, bool ready, bool lasts)
        {
            string warning = ready ? combat.AmmoWarning(dungeon, style) : "";
            string Warn(string words) => $"<color=#ffb278>{words}</color>";
            if (warning.Length > 0) text = text.Replace(warning, Warn(warning));
            if (!lasts) return text;
            return text + "\n" + string.Join("\n", combat.SuppliesFor(null, dungeon, style).Select(s => warning.Length > 0 && s.Name != Supply.Potions ? Warn(s.Line) : s.Line));
        }

        private string DungeonLevelText(DungeonDefinition dungeon) => $"{CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel} and up";
    }
}
