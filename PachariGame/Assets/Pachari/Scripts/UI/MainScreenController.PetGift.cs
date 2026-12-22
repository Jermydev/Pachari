using System;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The window for the companion that comes as the reward for Act 1. It says that this is the only one that is ever given,
    /// so it stays until its button is pressed. The story comes first: how the act ended and how the next one begins. It never covers another window, a raid or the tower: it waits, also until the
    /// next start of the game (see Companions.FreeNews).
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement petGift;

        private bool IsPetGiftOpen => petGift != null;

        private void SetupPetGift(VisualElement root) => root.schedule.Execute(ShowPetGift).Every(500);

        private bool MustPetGiftWait => IsWindowOpen() || IsHelpOpen || IsSkillPartyOpen || SomeoneCalls || GameSettings.InBackground || GameSettings.SmallWindow || !IsShown(mainScreen)
            || currentSession.Raids.IsFighting || currentSession.Tower.IsRunning || IsTyping(shortcutKeys?.focusController?.focusedElement as VisualElement);

        private void ShowPetGift()
        {
            if (IsPetGiftOpen || IsActEndingOpen || currentSession?.Companions.FreeNews != true || currentSession.Quests.ActNews > 0 || MustPetGiftWait) return;
            var pet = CompanionCatalog.Find(currentSession.Companions.FreeId);
            HideEquipmentTooltip();
            hoverBox?.Hide();
            petGift = Div("modal", "skill-party");
            petGift.name = "pet-gift";
            var column = Div("skill-party__column");
            var card = Div("modal__panel", "skill-party__card", "skill-party__card--in", "pet-gift__card");
            card.Add(Words("ACT 1 FINISHED", "pet-gift__eyebrow"));
            var picture = new Image { image = CompanionArt.Icon(pet), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("pet-gift__picture");
            card.Add(picture);
            card.Add(Words($"{pet.Name} the {pet.Kind} joined you!", "modal__title", "pet-gift__title"));
            card.Add(Words(HelpOf(pet), "pet-gift__help"));
            card.Add(Words(MainText.FreePet, "pet-gift__text"));
            card.Add(Words(MainText.OtherPets, "pet-gift__text"));
            var close = new Button(ClosePetGift) { text = $"Welcome, {pet.Name}!", name = "pet-gift-close" };
            foreach (string style in new[] { "button", "button--primary", "skill-party__button", "pet-gift__button" }) close.AddToClassList(style);
            card.Add(close);
            column.Add(card);
            petGift.Add(column);
            uiRoot.Add(petGift);
            petGift.BringToFront();
            close.Focus(); // Enter and the controller's button close it too
            SoundEffects.PlayCue(Cue.Legendary);
        }

        private void ClosePetGift()
        {
            if (petGift == null) return;
            currentSession?.Companions.FreeSeen();
            RemovePetGift();
        }

        // Another profile, or none: the news stays unread.
        private void RemovePetGift()
        {
            petGift?.RemoveFromHierarchy();
            petGift = null;
        }
    }
}
