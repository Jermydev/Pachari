using System;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Companions tab of the Quest Board: every pet as a card, a silhouette until found. Each helps in its own skill by itself.</summary>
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
            if (pet.Id == currentSession.Companions.FreeId)
            {
                notifications.AddEvent($"{pet.Name} the {pet.Kind} joined you for finishing Act 1", DateTime.Now);
                return; // it has a window of its own (PetGift)
            }
            string text = $"{pet.Name} the {pet.Kind} joined you. It helps whenever you train {SkillName(pet.SkillId)}.";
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

        private string petPicked;

        /// <summary>Lets this one sit beside the player at the camp, or takes it away again.</summary>
        private Button CampButton(Companion pet)
        {
            bool there = currentSession.Companions.AtCamp == pet;
            var button = new Button { name = "camp-choice-" + pet.SkillId, text = there ? "At your camp" : "Show at the camp", tooltip = there ? "Click to let nobody sit there" : "It sits beside you at the fire, and friends see it, too" };
            button.AddToClassList("button");
            button.AddToClassList("pet-card__camp");
            button.EnableInClassList("button--primary", there);
            button.clicked += () => { petPicked = button.name; currentSession.Companions.ToggleAtCamp(pet); };
            return button;
        }

        private void DrawCompanions()
        {
            var pets = currentSession.Companions;
            questActBanner.text = "COMPANIONS";
            questCountLabel.text = $"{pets.FoundCount} of {CompanionCatalog.All.Count} found";
            questBoardStatus.text = "Now and then a companion joins you while you train. It helps by itself whenever you train its skill, and grows until it helps twice as much. One of them can sit with you at the camp. That is only for show: all of them go on helping you.";

            if (!phoneLayout) DrawCompanionShelves(); else DrawCompanionCards();
            if (petPicked != null) questList.Q<Button>(petPicked)?.Focus(); // the page was drawn anew under whoever pressed the button
            petPicked = null;
        }

        private void DrawCompanionCards()
        {
            var pets = currentSession.Companions;
            var grid = Div("pet-grid");
            foreach (var pet in CompanionCatalog.All)
            {
                bool known = pets.Has(pet.Id);
                var card = Div("quest-card", "pet-card");
                if (!known) card.AddToClassList("quest-card--locked");
                var icon = new Image { image = CompanionArt.Icon(pet, pets.StageOf(pet.Id)), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                if (!known) icon.tintColor = CompanionArt.SilhouetteTint;
                icon.AddToClassList("pet-card__icon");
                card.Add(icon);
                var body = Div("pet-card__body");
                body.Add(Words(known ? $"{pet.Name} the {pets.KindOf(pet)}" : "Not found yet", "quest-card__title", "pet-card__name"));
                body.Add(Words(known ? pet.Blurb : $"May join you while you train {SkillName(pet.SkillId)}, for sure after {Companions.SureHours} hours ({pets.HoursToward(pet.SkillId)} done).", "quest-card__description", "pet-card__text"));
                body.Add(Words(HelpOf(pet), "quest-card__rewards"));
                if (known) body.Add(GrowthBar(pets, pet));
                if (known) body.Add(CampButton(pet));
                if (pet.Id == pets.FreeId) body.Add(Words("Joined you for finishing Act 1. It is the only one that is ever given for free.", "pet-card__gift"));
                card.Add(body);
                grid.Add(card);
            }
            questList.Add(grid);
        }

        /// <summary>What a companion does, in one line: "Helps in Mining: +2% XP, 1% faster".</summary>
        private string HelpOf(Companion pet)
        {
            var step = currentSession.Companions.StepOf(pet.Id);
            return $"Helps in {SkillName(pet.SkillId)}: +{step.Xp}% XP, {(pet.SkillId == Cauldrons.SkillId ? "your own brewing " : "")}{step.Speed}% faster";
        }

        // ---- In the bar at the bottom: the companion of the skill that is being worked ----

        private Image nowPet;
        private Texture2D nowPetShown;

        private void SetupNowPet()
        {
            nowPet?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            nowPet = new Image { name = "now-pet", scaleMode = ScaleMode.ScaleToFit };
            nowPet.AddToClassList("now-bar__pet");
            nowPetShown = null;
            SetDisplay(nowPet, false);
            resourceChangeBar.Insert(0, nowPet);
        }

        private void RefreshNowPet()
        {
            if (nowPet == null) return;
            var pets = currentSession.Companions;
            // A party fight and the tower are neither a skill at work nor helped by a companion.
            var pet = nowWorkWaits ? null : pets.HelperIn(currentSession.ActiveSkillId);
            var picture = pet == null ? null : CompanionArt.Icon(pet, pets.StageOf(pet.Id));
            if (pet != null) nowPet.tooltip = $"{pet.Name} the {pets.KindOf(pet)}. {HelpOf(pet)}";
            if (picture == nowPetShown) return;
            nowPet.image = nowPetShown = picture;
            SetDisplay(nowPet, picture != null);
        }
    }
}
