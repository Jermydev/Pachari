using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Uncommon, rare and legendary gear on the screens: its lines in the item tooltip, the sets in the equipment window, the
    /// big moment when a legendary turns up, the gold note for a rare one, and the window that adds up every bonus of a skill.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement gearMoment, gearMomentCard, gearMomentFlash, gearSetLines, bonusModal;
        private Image gearMomentIcon;
        private Label gearMomentName, gearMomentOwner, gearMomentEffects, gearMomentText, bonusTitle;
        private Button bonusButton;
        private ScrollView bonusList;

        private void SetupGear(VisualElement root)
        {
            foreach (string old in new[] { "gear-moment", "bonus-modal", "skill-bonus-button" }) root.Q(old)?.RemoveFromHierarchy();
            root.Query("gear-bonus-button").ToList().ForEach(old => old.RemoveFromHierarchy());
            root.Q(className: "equipment__sets")?.RemoveFromHierarchy();
            // The big moment: a golden flash over the whole screen and a card with the find.
            gearMoment = Div("modal", "gear-moment");
            gearMoment.name = "gear-moment";
            gearMomentCard = Div("modal__panel", "gear-moment__card", "gear--legendary");
            gearMomentIcon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            gearMomentIcon.AddToClassList("gear-moment__icon");
            gearMomentCard.Add(Words("LEGENDARY FIND", "gear-moment__heading"));
            gearMomentCard.Add(gearMomentIcon);
            gearMomentCard.Add(gearMomentName = Words("", "modal__title", "gear-moment__name"));
            gearMomentCard.Add(gearMomentOwner = Words("", "gear-moment__owner"));
            gearMomentCard.Add(gearMomentEffects = Words("", "gear-moment__effects"));
            gearMomentCard.Add(gearMomentText = Words("", "gear-moment__text"));
            var keep = new Button(CloseGearMoment) { text = "Wonderful!", name = "gear-moment-close" };
            keep.AddToClassList("button");
            keep.AddToClassList("button--primary");
            keep.AddToClassList("gear-moment__button");
            gearMomentCard.Add(keep);
            gearMomentFlash = Div("gear-moment__flash");
            gearMomentFlash.pickingMode = PickingMode.Ignore;
            gearMoment.Add(gearMomentCard);
            gearMoment.Add(gearMomentFlash);
            SetDisplay(gearMoment, false);
            root.Add(gearMoment);
            gearMoment.schedule.Execute(ShowNextFind).Every(50); // at once after the window before it, so nothing else slips in between

            // The sets being worn, under the slots in the equipment window, so the slots never move.
            gearSetLines = Div("equipment__sets");
            if (equipmentBonuses?.parent is { } drawer) drawer.Add(gearSetLines);

            // Everything that helps a skill, added up.
            bonusButton = new Button(ShowBonuses) { text = "Bonuses", name = "skill-bonus-button", tooltip = "Every bonus you have in this skill, and where it comes from" };
            bonusButton.AddToClassList("button");
            bonusButton.AddToClassList("skill-mastery-button");
            if (skillMasteryButton?.parent is { } header) header.Insert(header.IndexOf(skillMasteryButton) + 1, bonusButton);
            // The same window from the gear itself: in the equipment window, and beside the gear sets of the combat page.
            foreach (var place in new[] { equipmentBonuses?.parent, root.Q("combat-equipment-slots")?.parent })
            {
                if (place == null) continue;
                var more = new Button(ShowBonuses) { text = "All bonuses", name = "gear-bonus-button" };
                more.AddToClassList("button");
                more.AddToClassList("gear-bonus-button");
                place.Add(more);
                var better = new Button(() => ShowBetterGear()) { text = "Better gear for every skill", name = "gear-bonus-button", tooltip = "Everything in your bank that is better than what you wear, for all skills at once" };
                better.AddToClassList("button");
                better.AddToClassList("gear-bonus-button");
                place.Add(better);
            }
            bonusModal = Div("modal");
            bonusModal.name = "bonus-modal";
            var panel = Div("modal__panel", "bonus-window");
            var top = Div("bonus-window__top");
            top.Add(bonusTitle = Words("Bonuses", "modal__title"));
            var close = new Button(() => SetDisplay(bonusModal, false)) { text = "×", name = "bonus-close" };
            close.AddToClassList("button");
            close.AddToClassList("bonus-window__close");
            top.Add(close);
            panel.Add(top);
            panel.Add(bonusList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            bonusList.AddToClassList("bonus-window__list");
            bonusModal.Add(panel);
            bonusModal.RegisterCallback<PointerDownEvent>(e => { if (e.target == bonusModal) SetDisplay(bonusModal, false); });
            SetDisplay(bonusModal, false);
            root.Add(bonusModal);
        }

        private void ResetGear()
        {
            SetDisplay(gearMoment, false);
            SetDisplay(bonusModal, false);
        }

        // ---- The item tooltip ----

        private void AddGearTooltip(ItemDefinition item)
        {
            foreach (var part in item.GearPerks)
            {
                AddEquipmentTooltipStat(GearPerks.Sentence(part.perk, part.amount, item.EquipmentSkillId), "");
                MarkLastTooltipStatFullWidth();
                equipmentTooltipStats[equipmentTooltipStats.childCount - 1].AddToClassList("equipment-tooltip__stat--perk");
            }
            if (SkillSets.Of(item) is not { } set) return;
            int worn = set.CountWorn(equipment, database);
            AddEquipmentTooltipStat($"{set.Name} set", set.Progress(worn));
            MarkLastTooltipStatFullWidth();
            foreach (var (pieces, bonus) in set.Steps)
            {
                AddEquipmentTooltipStat($"With {pieces} pieces: {SkillSet.BonusText(bonus, set.SkillId)}", worn >= pieces ? "Active" : "");
                MarkLastTooltipStatFullWidth();
                equipmentTooltipStats[equipmentTooltipStats.childCount - 1].EnableInClassList("equipment-tooltip__stat--off", worn < pieces);
            }
        }

        /// <summary>The chances of gear in a chest, geode or hollow log, under its other finds.</summary>
        private void AddGearChances(GearOdds odds, GearFinds.WorkFind find)
        {
            if (find != null) AddEquipmentTooltipStat("Gold", $"{find.LeastGold:N0}–{find.MostGold:N0}");
            foreach (var rarity in new[] { GearRarity.Uncommon, GearRarity.Rare, GearRarity.Legendary })
                if (odds.Of(rarity) > 0) AddEquipmentTooltipStat($"{GearPerks.RarityName(rarity)} gear", $"{odds.Of(rarity):0.##}%");
        }

        // ---- The equipment window ----

        private void RefreshWornSets()
        {
            if (gearSetLines == null) return;
            gearSetLines.Clear();
            if (selected == null || currentSession == null) return;
            foreach (var (set, worn) in BonusOverview.Sets(currentSession, database, selected.Id))
            {
                bool active = worn >= SkillSet.FirstStep;
                var line = Words($"{set.Name}: {set.Progress(worn)}", "equipment__set");
                line.AddToClassList(set.IsLegendary ? "gear--legendary" : "gear--uncommon");
                line.EnableInClassList("equipment__set--active", active);
                gearSetLines.Add(line);
                foreach (var (pieces, bonus) in set.Steps)
                {
                    var step = Words($"{pieces} pieces: {SkillSet.BonusText(bonus, set.SkillId)}", "equipment__set-step");
                    step.EnableInClassList("equipment__set-step--active", worn >= pieces);
                    gearSetLines.Add(step);
                }
            }
        }

        // ---- Finds ----

        /// <summary>Shows rare and legendary finds one after the other, once nothing else asks for the player's eyes.</summary>
        private void ShowNextFind()
        {
            if (currentSession == null || currentSession.UnseenFinds.Count == 0 || !IsShown(mainScreen) || IsShortcutBlocked() || IsHelpOpen || IsItemInfoOpen || IsSearchOpen || IsChestWindowOpen) return;
            var item = currentSession.TakeUnseenFind();
            if (item == null) return;
            if (item.GearRarity == GearRarity.Legendary) ShowLegendary(item);
            else ShowRareFind(item);
        }

        private string GearOwnerName(ItemDefinition item) =>
            item.EquipmentSkillId == GearFinds.Fighters ? "combat" : database?.Get(item.EquipmentSkillId)?.DisplayName ?? item.EquipmentSkillId;

        private void ShowRareFind(ItemDefinition item)
        {
            TellRareMoment(new RareMoment
            {
                Picture = ItemImage(item), Above = "Rare find", Title = item.DisplayName, Look = GearLook.ClassOf(GearRarity.Rare), Sound = Cue.RareDrop, Seconds = 4f,
                Text = $"{GearPerks.SlotWord(item.EquipmentSlot)} for {GearOwnerName(item)}. {GearLook.Effects(item)}.", Open = () => ShowBankItem(item.Id),
            });
            notifications.AddEvent($"Rare find: {item.DisplayName}", System.DateTime.Now);
        }

        private void ShowLegendary(ItemDefinition item)
        {
            HideEquipmentTooltip();
            gearMomentIcon.image = ItemImage(item);
            gearMomentName.text = item.DisplayName;
            gearMomentOwner.text = $"{GearPerks.SlotWord(item.EquipmentSlot)} for {GearOwnerName(item)}" + (item.RequiredSkillLevel > 1 ? $", {(item.WearStyle != null ? item.WearStyleName + " " : "")}level {item.RequiredSkillLevel}" : "");
            gearMomentEffects.text = string.Join("\n", GearPerks.Of(item).Select(p => GearPerks.Sentence(p.perk, p.amount, item.EquipmentSkillId)));
            gearMomentText.text = item.Description;
            SetDisplay(gearMoment, true);
            gearMoment.BringToFront();
            bool lively = GameSettings.ScreenEffects;
            SetDisplay(gearMomentFlash, lively);
            gearMomentCard.EnableInClassList("gear-moment__card--in", !lively);
            if (lively)
            {
                // Gold over everything at once, then it fades while the card grows into place.
                gearMomentFlash.RemoveFromClassList("gear-moment__flash--out");
                gearMoment.schedule.Execute(() =>
                {
                    gearMomentFlash.AddToClassList("gear-moment__flash--out");
                    gearMomentCard.AddToClassList("gear-moment__card--in");
                }).StartingIn(60);
            }
            MusicPlayer.Dip(1.2f); // the song makes room for the fanfare
            SoundEffects.PlayCue(Cue.Legendary);
            notifications.AddEvent($"Legendary find: {item.DisplayName}", System.DateTime.Now);
            if (game != null) game.Finds?.Tell(item.Id);
        }

        private void CloseGearMoment() => SetDisplay(gearMoment, false);

        private void ShowBankItem(string itemId)
        {
            ShowBank();
            bank.Select(itemId);
        }

        // ---- Every bonus of a skill ----

        private void ShowBonuses()
        {
            if (selected == null || currentSession == null) return;
            bonusTitle.text = $"{selected.DisplayName} bonuses";
            bonusList.Clear();
            var lines = BonusOverview.For(currentSession, database, selected.Id);
            if (lines.Count == 0) bonusList.Add(Words("You have no bonuses here yet. Gear, tool upgrades in the shop, mastery and meals all give some.", "bonus-window__empty"));
            foreach (var line in lines)
            {
                var row = Div("bonus-row");
                row.Add(Words(line.Text, "bonus-row__total"));
                var parts = Div("bonus-row__parts");
                foreach (var (source, amount) in line.Parts)
                {
                    bool tenths = line.Kind is GearPerk.Seeds or GearPerk.Gems;
                    string number = line.Kind == GearPerk.LastStand ? "" : tenths ? $"{amount / 10f:0.#}%" : $"{amount}%";
                    parts.Add(Words(number.Length > 0 ? $"{source}: {number}" : source, "bonus-row__part"));
                }
                if (line.Note.Length > 0) parts.Add(Words(line.Note, "bonus-row__note"));
                row.Add(parts);
                bonusList.Add(row);
            }
            var sets = BonusOverview.Sets(currentSession, database, selected.Id);
            if (sets.Count > 0) bonusList.Add(Words("Sets", "bonus-window__heading"));
            foreach (var (set, worn) in sets)
            {
                var row = Div("bonus-row");
                row.Add(Words($"{set.Name}: {set.Progress(worn)}", "bonus-row__total", set.IsLegendary ? "gear--legendary" : "gear--uncommon"));
                var parts = Div("bonus-row__parts");
                foreach (var (pieces, bonus) in set.Steps)
                    parts.Add(Words($"{pieces} pieces: {SkillSet.BonusText(bonus, set.SkillId)}{(worn >= pieces ? "  (active)" : "")}", "bonus-row__part"));
                row.Add(parts);
                bonusList.Add(row);
            }
            SetDisplay(bonusModal, true);
            bonusModal.BringToFront();
        }
    }
}
