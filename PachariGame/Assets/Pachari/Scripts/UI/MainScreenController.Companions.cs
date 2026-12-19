using System;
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
        }

        private void UnbindCompanions()
        {
            currentSession.Companions.Found -= OnCompanionFound;
            currentSession.Companions.Changed -= OnContentChanged;
        }

        private void OnCompanionFound(Companion pet)
        {
            string text = $"{pet.Name} the {pet.Kind} joined you while you trained {SkillName(pet.SkillId)}.";
            notifications.AddEvent($"New companion: {pet.Name} the {pet.Kind}", DateTime.Now);
            ShowContentToast(CompanionArt.Icon(pet), "A companion joined you!", text, () => OpenBoardTab(BoardTab.Companions));
        }

        private void DrawCompanions()
        {
            var pets = currentSession.Companions;
            questActBanner.text = "COMPANIONS";
            questCountLabel.text = $"{pets.FoundCount} / {CompanionCatalog.All.Count} found";
            questBoardStatus.text = "Rare companions turn up now and then while you train, even while the game is closed. " +
                "One companion at a time gives its skill a little extra XP and speed.";

            var chosen = pets.Active;
            var summary = Div("quest-card", "pet-summary");
            var summaryBody = Div("quest-card__body");
            summaryBody.Add(Words("YOUR COMPANION", "quest-card__eyebrow"));
            summaryBody.Add(Words(chosen == null ? "None chosen" : $"{chosen.Name} the {chosen.Kind}", "quest-card__title"));
            summaryBody.Add(Words(chosen == null
                ? "Find a companion, then choose it here."
                : $"+{Companions.XpPercent}% {SkillName(chosen.SkillId)} XP and +{Companions.SpeedPercent}% faster while chosen.", "quest-card__description"));
            summary.Add(summaryBody);
            if (chosen != null)
            {
                var send = new Button(() => pets.Dismiss()) { text = "Send home" };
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
                var icon = new Image { image = CompanionArt.Icon(pet), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                if (!known) icon.tintColor = CompanionArt.SilhouetteTint;
                icon.AddToClassList("pet-card__icon");
                card.Add(icon);
                var body = Div("pet-card__body");
                body.Add(Words(known ? pet.Name : "???", "quest-card__title", "pet-card__name"));
                body.Add(Words(known ? $"{pet.Kind}. {pet.Blurb}" : $"Found while you train {SkillName(pet.SkillId)}.", "quest-card__description", "pet-card__text"));
                if (known) body.Add(Words($"+{Companions.XpPercent}% {SkillName(pet.SkillId)} XP, +{Companions.SpeedPercent}% speed", "quest-card__rewards"));
                var button = new Button { text = active ? "Chosen" : known ? "Choose" : "Not found yet" };
                button.AddToClassList("button");
                button.AddToClassList("pet-card__button");
                if (known && !active)
                {
                    button.AddToClassList("button--primary");
                    button.clicked += () => pets.TryChoose(pet.Id);
                }
                else button.SetEnabled(false);
                body.Add(button);
                card.Add(body);
                grid.Add(card);
            }
            questList.Add(grid);
        }

    }
}
