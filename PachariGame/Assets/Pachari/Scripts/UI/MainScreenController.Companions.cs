using System;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Companions tab of the Quest Board: every pet as a card (a silhouette until found) and a choice of one.</summary>
    public partial class MainScreenController
    {
        private void BindCompanions(GameSession session)
        {
            session.Companions.Found += OnCompanionFound;
            session.Companions.Changed += OnContentChanged;
            session.Companions.Grew += OnCompanionGrew;
        }

        private void UnbindCompanions()
        {
            currentSession.Companions.Found -= OnCompanionFound;
            currentSession.Companions.Changed -= OnContentChanged;
            currentSession.Companions.Grew -= OnCompanionGrew;
        }

        private void OnCompanionFound(Companion pet)
        {
            string text = $"{pet.Name} the {pet.Kind} joined you while you trained {SkillName(pet.SkillId)}.";
            notifications.AddEvent($"New companion: {pet.Name} the {pet.Kind}", DateTime.Now);
            TellRareMoment(new RareMoment
            {
                Picture = CompanionArt.Icon(pet), Above = "A new companion", Title = $"{pet.Name} the {pet.Kind}", Text = text, Sound = Cue.QuestDone, Seconds = 5f,
                Open = () => OpenBoardTab(BoardTab.Companions),
            });
        }

        private void OnCompanionGrew(Companion pet, CompanionGrowth.Step step)
        {
            string text = MainText.Grew(pet, step);
            notifications.AddEvent(text, DateTime.Now);
            ShowContentToast(CompanionArt.Icon(pet, step.Stage), "Your companion grows", text, () => OpenBoardTab(BoardTab.Companions));
        }

        /// <summary>The bar of its growth and what comes next, for a companion that is not full grown.</summary>
        private static VisualElement GrowthBar(Companions pets, Companion pet)
        {
            var box = Div("pet-growth");
            double hours = pets.GrowthSeconds(pet.Id) / 3600;
            var bar = Div("pet-growth__bar");
            var fill = Div("pet-growth__fill");
            fill.style.width = Length.Percent((float)(100 * hours / CompanionGrowth.GrownHours));
            bar.Add(fill);
            foreach (var step in CompanionGrowth.Steps)
            {
                if (step.Hours is 0 or CompanionGrowth.GrownHours) continue;
                var mark = Div("pet-growth__mark");
                mark.style.left = Length.Percent(100f * step.Hours / CompanionGrowth.GrownHours);
                bar.Add(mark);
            }
            box.Add(bar);
            box.Add(Words(pets.NextStep(pet.Id) is { } next
                ? $"{CompanionGrowth.StageName(pets.StageOf(pet.Id))}, {Math.Floor(hours):0} of {next.Hours} hours. Then {next.Xp}% XP and {next.Speed}% faster."
                : "Full grown", "pet-growth__text"));
            return box;
        }

        private void DrawCompanions()
        {
            var pets = currentSession.Companions;
            questActBanner.text = "COMPANIONS";
            questCountLabel.text = $"{pets.FoundCount} of {CompanionCatalog.All.Count} found";
            questBoardStatus.text = "Now and then a companion joins you while you train. Take one along: it grows while you work, and then it helps twice as much.";

            var chosen = pets.Active;
            var summary = Div("quest-card", "pet-summary");
            var summaryBody = Div("quest-card__body");
            summaryBody.Add(Words("YOUR COMPANION", "quest-card__eyebrow"));
            summaryBody.Add(Words(chosen == null ? "None chosen" : $"{chosen.Name} the {pets.KindOf(chosen)}", "quest-card__title"));
            summaryBody.Add(Words(chosen == null
                ? pets.FoundCount > 0 ? "Pick one below to take it along." : "None has joined you yet. Keep training any skill."
                : $"+{pets.StepOf(chosen.Id).Xp}% {SkillName(chosen.SkillId)} XP and {pets.StepOf(chosen.Id).Speed}% faster work while it is with you.", "quest-card__description"));
            summary.Add(summaryBody);
            if (chosen != null)
            {
                var send = new Button(() => pets.Dismiss()) { text = "Send home", tooltip = "It waits here until you take it along again" };
                send.AddToClassList("button");
                send.AddToClassList("quest-card__action");
                summary.Add(send);
            }
            questList.Add(summary);

            var grid = Div("pet-grid");
            foreach (var pet in CompanionCatalog.All)
            {
                bool known = pets.Has(pet.Id), active = pets.ActiveId == pet.Id;
                var card = Div("quest-card", "pet-card");
                if (!known) card.AddToClassList("quest-card--locked");
                if (active) card.AddToClassList("pet-card--chosen");
                var icon = new Image { image = CompanionArt.Icon(pet, pets.StageOf(pet.Id)), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                if (!known) icon.tintColor = CompanionArt.SilhouetteTint;
                icon.AddToClassList("pet-card__icon");
                card.Add(icon);
                var body = Div("pet-card__body");
                body.Add(Words(known ? $"{pet.Name} the {pets.KindOf(pet)}" : "Not found yet", "quest-card__title", "pet-card__name"));
                body.Add(Words(known ? pet.Blurb : $"May join you while you train {SkillName(pet.SkillId)}, for sure after {Companions.SureHours} hours ({pets.HoursToward(pet.SkillId)} done).", "quest-card__description", "pet-card__text"));
                if (known) body.Add(Words($"+{pets.StepOf(pet.Id).Xp}% {SkillName(pet.SkillId)} XP · {pets.StepOf(pet.Id).Speed}% faster", "quest-card__rewards"));
                if (known) body.Add(GrowthBar(pets, pet));
                if (active) body.Add(Words("With you now", "pet-card__with"));
                else if (known)
                {
                    var button = new Button(() => pets.TryChoose(pet.Id)) { text = "Take along" };
                    button.AddToClassList("button");
                    button.AddToClassList("button--primary");
                    button.AddToClassList("pet-card__button");
                    body.Add(button);
                }
                card.Add(body);
                grid.Add(card);
            }
            questList.Add(grid);
        }

    }
}
