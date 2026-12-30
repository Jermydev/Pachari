using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The dungeons. On the computer their chests stand on a shelf, and below it the waves of the chosen one stand in a row toward the boss and the chest. On a
    /// phone they are a list with a card beside it.
    /// </summary>
    public sealed partial class CombatPanel
    {
        private sealed class DungeonCard
        {
            public DungeonDefinition Dungeon;
            public Button Tab, Start, Potions, Best;
            public VisualElement Root, Head, Waves, ChestAtTheEnd, Chest;
            public VisualElement Foot, Help, Go; // only on the computer
            public SupplyText Bring;
            public Label Title, Level, Kind, Taken, Description, ChestHeading;
            public BossRuleCard Rule;
            public readonly List<(CombatEnemyDefinition enemy, int count, bool isBoss, Image picture, Label name, Label info, VisualElement root)> Wave = new();
        }

        // The large pictures of the place that is looked at, and of the waves of the dungeon that is fought.
        private readonly PicturesAhead placeAhead = new(), fightAhead = new();
        private readonly List<DungeonCard> dungeonCards = new(); // in the order of dungeonChoices
        private VisualElement dungeonHead;
        private bool? dungeonsOnPhone;

        /// <summary>The dungeon whose card is open on the page, so that its picture can stand behind the whole page. Null in a fight, on another list, and on a phone.</summary>
        public DungeonDefinition DungeonInSight => ChoiceOnStage && shownList == FightList.Dungeons && selectedDungeon < dungeonChoices.Count ? dungeonChoices[selectedDungeon] : null;

        private void BuildDungeonView()
        {
            dungeonView.Clear();
            SoftShade.Behind(dungeonView); // not in the card, which would then be longer and scroll
            dungeonChoices.Clear();
            dungeonCards.Clear();
            dungeonsOnPhone = null;
            dungeonView.Add(dungeonHead = Box("enemies__head"));
            dungeonHead.Add(BackToPlaces("dungeons-back"));
            dungeonHead.Add(Text("Dungeons", "combat-region__title"));
            dungeonView.Add(DungeonExtras);

            var layout = Box("combat-browser-layout");
            layout.Add(dungeonPicker = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            dungeonPicker.AddToClassList("combat-area-picker");
            layout.Add(dungeonDetails = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            dungeonDetails.AddToClassList("combat-enemy-browser");
            dungeonView.Add(layout);
            foreach (var dungeon in database.Dungeons)
            {
                if (dungeon == null) continue;
                var card = CreateDungeonCard(dungeon, dungeonCards.Count);
                dungeonChoices.Add(dungeon);
                dungeonCards.Add(card);
                dungeonPicker.Add(card.Tab);
                dungeonDetails.Add(card.Root);
            }
            PlaceDungeons();
            SelectDungeon(selectedDungeon);
        }

        private DungeonCard CreateDungeonCard(DungeonDefinition dungeon, int index)
        {
            var card = new DungeonCard { Dungeon = dungeon, Root = Box("dungeon-card"), Head = Box("dungeon-card__header") };
            card.Tab = new Button(() => SelectDungeon(index)) { name = "dungeon-tab-" + dungeon.Id };
            card.Tab.AddToClassList("combat-area-choice");
            card.Tab.AddToClassList("dungeon-tab");
            var chest = new Image { image = dungeon.Chest?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            chest.AddToClassList("dungeon-tab__chest");
            card.Tab.Add(chest);
            var level = Box("dungeon-tab__level");
            level.pickingMode = PickingMode.Ignore;
            level.Add(Text("Level", "dungeon-tab__word"));
            level.Add(Text(dungeon.RecommendedLevel.ToString()));
            card.Tab.Add(level);

            card.Head.Add(card.Title = new Label(dungeon.DisplayName));
            card.Title.AddToClassList("dungeon-card__title");
            card.Head.Add(card.Level = Text(DungeonLevelText(dungeon), "combat-region__level"));
            card.Start = new Button(() =>
            {
                if (combat != null && combat.StartDungeon(dungeon, selectedCombatSkill)) { HideEncounters(); DungeonEntered?.Invoke(); } else ShowStartProblem();
            }) { text = "Enter Dungeon" };
            foreach (string look in new[] { "button", "button--primary", "dungeon-start" }) card.Start.AddToClassList(look);
            card.Bring = new SupplyText("dungeon-bring") { name = "dungeon-bring" };
            card.Potions = new Button(() => PotionsWanted?.Invoke()) { text = "Get potions", name = "dungeon-potions" };
            card.Potions.AddToClassList("button");
            card.Potions.style.alignSelf = Align.FlexStart;
            card.Potions.style.display = DisplayStyle.None;
            card.Kind = Text("", "dungeon-kind");
            card.Taken = Text("", "dungeon-kind");
            card.Best = BestButton("dungeon-best", () => card.Taken.text = TakeBest?.Invoke(selectedCombatSkill, null, dungeon));
            card.Description = Text(dungeon.Description, "combat-region__description");

            card.Waves = Box("dungeon-waves");
            foreach (var wave in dungeon.Waves) AddWave(card, wave?.Enemy, wave?.Count ?? 0);
            var end = Box("dungeon-wave", "dungeon-wave--chest");
            var closed = new Image { image = dungeon.Chest?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            closed.AddToClassList("dungeon-wave__icon");
            end.Add(closed);
            card.Waves.Add(card.ChestAtTheEnd = end);

            card.Rule = new BossRuleCard();
            card.Chest = Box("dungeon-preview");
            card.Chest.Add(card.ChestHeading = Text("", "encounter-kicker"));
            var drops = Box("dungeon-preview__drops");
            card.Chest.Add(drops);
            foreach (var drop in dungeon.ChestDrops)
                if (drop?.Item != null) drops.Add(CreateDropChip(drop, withoutName: true));
            (card.Foot, card.Help, card.Go) = (Box("dungeon-foot"), Box("dungeon-foot__help"), Box("dungeon-foot__go"));
            SoftShade.Behind(card.Head);
            foreach (var part in new[] { card.Help, card.Chest, card.Go }) card.Foot.Add(part);
            return card;
        }

        private static void AddWave(DungeonCard card, CombatEnemyDefinition enemy, int count)
        {
            var root = Box("dungeon-wave");
            var picture = new Image { image = enemy?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("dungeon-wave__icon");
            root.Add(picture);
            // As many as come at once. They stand behind the first one.
            for (int i = 1; i < count; i++)
            {
                var another = new Image { image = enemy?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                another.AddToClassList("dungeon-wave__another");
                picture.RegisterCallback<GeometryChangedEvent>(e => another.style.height = e.newRect.height * .87f); // a little further away than the first
                root.Insert(0, another);
            }
            var words = Box("dungeon-wave__words");
            var name = new Label();
            name.AddToClassList("dungeon-wave__name");
            var info = new Label();
            info.AddToClassList("dungeon-wave__info");
            words.Add(name);
            words.Add(info);
            root.Add(words);
            card.Waves.Add(root);
            bool isBoss = enemy?.IsBoss == true && card.Wave.Count == card.Dungeon.Waves.Count - 1;
            root.EnableInClassList("dungeon-wave--boss", isBoss);
            card.Wave.Add((enemy, count, isBoss, picture, name, info, root));
        }

        /// <summary>The same parts for both: on the computer the way through the dungeon in the middle and what to do about it below, on a phone one long card.</summary>
        private void PlaceDungeons()
        {
            bool phone = OnPhone();
            if (dungeonsOnPhone == phone || dungeonHead == null) return;
            dungeonsOnPhone = phone;
            NameTheWayBack(phone);
            if (phone) dungeonView.Insert(1, DungeonExtras); else dungeonHead.Add(DungeonExtras);
            foreach (var card in dungeonCards)
            {
                foreach (var part in new VisualElement[] { card.Head, card.Start, card.Bring, card.Potions, card.Kind, card.Best, card.Taken, card.Description, card.Waves, card.Rule, card.Chest, card.Foot })
                    part.RemoveFromHierarchy();
                if (phone)
                    foreach (var part in new VisualElement[] { card.Head, card.Start, card.Bring, card.Potions, card.Kind, card.Best, card.Taken, card.Description, card.Waves, card.Rule, card.Chest })
                        card.Root.Add(part);
                else
                {
                    foreach (var part in new VisualElement[] { card.Head, card.Bring, card.Potions, card.Waves, card.Foot }) card.Root.Add(part);
                    foreach (var part in new VisualElement[] { card.Rule, card.Kind }) card.Help.Add(part);
                    foreach (var part in new VisualElement[] { card.Taken, card.Best, card.Start }) card.Go.Add(part);
                    card.Foot.Insert(card.Foot.IndexOf(card.Go), card.Chest);
                }
                card.Title.tooltip = phone ? "" : card.Dungeon.Description;
                string chest = card.Dungeon.Chest?.DisplayName ?? "Sealed chest";
                card.ChestHeading.text = phone ? $"{chest}  ·  you get one of these" : "One of these is in the chest";
                card.ChestAtTheEnd.tooltip = phone ? "" : chest;
                Grounds.Lay(card.Waves, phone ? null : card.Dungeon.Id, 58f, 92f, fromBottom: true);
                foreach (var wave in card.Wave)
                    foreach (var one in wave.root.Children().OfType<Image>()) Grounds.Stand(one, phone ? null : wave.enemy?.Id);
                WriteWaves(card, phone);
            }
        }

        private static void WriteWaves(DungeonCard card, bool phone)
        {
            for (int i = 0; i < card.Wave.Count; i++)
            {
                var (enemy, count, isBoss, _, name, info, root) = card.Wave[i];
                string who = enemy?.DisplayName ?? "Unknown";
                string weak = enemy == null ? "" : enemy.WeakTo.Count > 0 ? "weak to " + DamageWords.Kinds(enemy.WeakTo) : "no weakness";
                string moves = enemy != null && !StoryNames.IsHidden(enemy.Id) && BossMoves.Of(enemy.Id) is { Count: > 0 } known
                    ? "Its moves:\n" + string.Join("\n", known.Select(m => $"{m.Name}: {m.Text}")) : "";
                root.EnableInClassList("dungeon-wave--unknown", enemy != null && StoryNames.IsHidden(enemy.Id));
                name.text = phone ? $"{(isBoss ? "BOSS" : $"WAVE {i + 1}")}  ·  {count} × {who}" : count > 1 ? $"{count} × {who}" : who;
                info.text = enemy == null ? "" : phone ? $"Level {enemy.Level} · {enemy.MaximumHealth:N0} health · {weak}" : $"Level {enemy.Level}";
                string dodges = enemy == null ? "" : DamageWords.ElementAndDodge(enemy.Spot);
                root.tooltip = enemy == null ? "" : phone ? string.Join("\n\n", new[] { dodges, moves }.Where(t => t.Length > 0))
                    : $"{enemy.MaximumHealth:N0} health, {weak}. {dodges}".TrimEnd() + (moves.Length > 0 ? "\n" : "") + moves;
            }
        }

        private void SelectDungeon(int index)
        {
            if (dungeonCards.Count == 0) return;
            selectedDungeon = Mathf.Clamp(index, 0, dungeonCards.Count - 1);
            dungeonDetails.scrollOffset = Vector2.zero;
            if (shownList == FightList.Dungeons) placeAhead.Ask(dungeonChoices[selectedDungeon]);
            ShowDungeonScene();
            if (combat != null) RefreshDungeonGates();
        }

        /// <summary>The dungeon's own picture: behind the whole page, or in the window only behind the list.</summary>
        private void ShowDungeonScene()
        {
            dungeonView.style.backgroundImage = ChoiceOnStage ? StyleKeyword.Null : DungeonScenes.Style(DungeonScenes.Of(dungeonChoices[selectedDungeon].Id) ?? database.DungeonBackdrop);
            if (DungeonInSight == toldInSight) return;
            toldInSight = DungeonInSight;
            DungeonSceneChanged?.Invoke();
        }
        private DungeonDefinition toldInSight;

        private void RefreshDungeonGates()
        {
            for (int i = 0; i < dungeonCards.Count; i++)
            {
                var card = dungeonCards[i];
                var dungeon = card.Dungeon;
                bool levelMet = combat != null && combat.CanEnter(dungeon.RecommendedLevel, selectedCombatSkill);
                bool unlocked = levelMet && combat.Gate(dungeon.Id).Length == 0;
                bool selected = i == selectedDungeon;
                var gate = (combat?.Gate(dungeon.Id) ?? "").Replace(" · ", "\n"); // one thing to do on each line
                string level = levelMet ? "" : $"{GateWord} {CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel}";
                string missing = $"{level}{(level.Length > 0 && gate.Length > 0 ? "\n" : "")}{gate}";
                if (dungeonsOnPhone == true) card.Tab.text = $"{dungeon.DisplayName}\n{(unlocked ? $"<color=#9ed788>Level {dungeon.RecommendedLevel} and up</color>" : $"<color=#ff9186>{missing}</color>")}";
                else
                {
                    card.Tab.text = "";
                    card.Tab.tooltip = unlocked ? dungeon.DisplayName : $"{dungeon.DisplayName}\n{missing}";
                }
                card.Tab.EnableInClassList("dungeon-tab--locked", !unlocked);
                card.Tab.EnableInClassList("combat-area-choice--selected", selected);
                SetDisplay(card.Root, selected);
                card.Root.EnableInClassList("dungeon-card--locked", !unlocked);
                card.Start.SetEnabled(unlocked);
                card.Rule.Show(BossRules.ToShow(dungeon, combat), selectedCombatSkill, combat, database);
                if (selected) { ShowWhatToBring(card, unlocked); RefreshBestForDungeon(card); }
                // On the page the boss stands there large. Only the chosen one: these pictures are loaded when they are asked for.
                var boss = card.Wave[^1];
                boss.picture.image = selected && ChoiceOnStage && shownList == FightList.Dungeons ? boss.enemy?.Picture : boss.enemy?.Icon;
                card.Level.text = unlocked ? DungeonLevelText(dungeon) : NeedsText(DungeonLevelText(dungeon), levelMet, gate);
                card.Start.text = unlocked ? "Enter the dungeon" : levelMet ? "Closed" : $"{GateWord} {CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel}";
            }
        }

        /// <summary>How well prepared the player is, in words, and the way to the shop when it is the potions.</summary>
        private void ShowWhatToBring(DungeonCard card, bool unlocked)
        {
            SetDisplay(card.Bring, unlocked);
            SetDisplay(card.Potions, false);
            isTryingOut = false;
            if (!unlocked) return;
            var dungeon = card.Dungeon;
            var (text, ready) = combat.WhatToBringSoon(dungeon, selectedCombatSkill, out bool known);
            isTryingOut = !known;
            // Below it how long everything lasts in there. Whoever can't do it at all falls before.
            bool lasts = known && !combat.CanBeCrushed(dungeon, selectedCombatSkill) && combat.NeedOf(dungeon, selectedCombatSkill).CanFinish;
            ShowBring(card.Bring, combat, dungeon, selectedCombatSkill, text, ready, lasts);
            card.Bring.EnableInClassList("dungeon-bring--bad", !ready);
            if (known && !ready && combat.LacksPotions(dungeon, selectedCombatSkill) && !combat.LacksAmmo(dungeon, selectedCombatSkill)) SetDisplay(card.Potions, true);
        }

        // Somebody who is prepared reads it in green. But what runs out before the end of the dungeon stands in the colour of a card that is not ready (dungeon-bring--bad).
        internal static void ShowBring(SupplyText line, CombatManager combat, DungeonDefinition dungeon, string style, string text, bool ready, bool lasts)
        {
            string warning = ready ? combat.AmmoWarning(dungeon, style) : "";
            if (warning.Length > 0) text = text.Replace(warning, $"<color=#ffb278>{warning}</color>");
            line.Show(text, lasts ? combat.SuppliesFor(null, dungeon, style) : null, combat, style, lacksAmmo: warning.Length > 0);
        }

        private string DungeonLevelText(DungeonDefinition dungeon) => $"{CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel} and up";
    }
}
