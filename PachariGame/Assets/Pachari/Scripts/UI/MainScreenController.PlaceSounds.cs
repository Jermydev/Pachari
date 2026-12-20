using Pachari.Audio;
using Pachari.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Tells the background sounds which place is on the screen, and their line in the settings (see PlaceSounds).</summary>
    public partial class MainScreenController
    {
        private const float PlaceLookSeconds = .2f;
        private float placeNextLook;
        private Slider placeVolume;
        private Button placeButton;

        private void SetupPlaceSounds(VisualElement root)
        {
            root.Q("place-sounds-row")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            var after = sfxVolume?.parent;
            if (after?.parent == null) return;
            var row = new VisualElement { name = "place-sounds-row" };
            row.AddToClassList("sound-panel__row");
            var label = new Label { name = "settings-place-label" };
            label.AddToClassList("sound-panel__label");
            label.AddToClassList("sound-panel__label--two-lines");
            PachariLocalization.BindLabel(label, "settings.background_sounds", "Background sounds");
            placeVolume = new Slider(0f, 1f) { name = "place-volume", tooltip = "The quiet sounds of the place you are at: wind, water, a fire" };
            placeVolume.AddToClassList("sound-panel__volume");
            placeVolume.SetValueWithoutNotify(PlaceSounds.Volume);
            placeVolume.RegisterValueChangedCallback(e =>
            {
                PlaceSounds.Volume = e.newValue;
                if (e.newValue > 0f && PlaceSounds.Muted) PlaceSounds.Muted = false;
                ShowPlaceSwitch(PlaceSounds.Muted);
            });
            placeButton = new Button(SwitchPlaceSounds) { name = "place-button", tooltip = "Turn the background sounds on or off" };
            placeButton.AddToClassList("button");
            placeButton.AddToClassList("sound-panel__toggle");
            row.Add(label);
            row.Add(placeVolume);
            row.Add(placeButton);
            after.parent.Insert(after.parent.IndexOf(after) + 1, row);
            ShowPlaceSwitch(PlaceSounds.Muted);
        }

        private void SwitchPlaceSounds()
        {
            bool off = PlaceSounds.Muted || PlaceSounds.Volume <= 0f;
            if (off && PlaceSounds.Volume <= 0f)
            {
                PlaceSounds.Volume = PlaceSounds.DefaultVolume; // "On" with the slider at 0 would change nothing
                placeVolume.SetValueWithoutNotify(PlaceSounds.Volume);
            }
            PlaceSounds.Muted = !off;
            ShowPlaceSwitch(PlaceSounds.Muted);
        }

        private void ShowPlaceSwitch(bool muted) => ShowMuted(placeButton, placeVolume, muted || PlaceSounds.Volume <= 0f);

        // Called from Update. The page decides, also when something else is being worked on.
        private void TickPlaceSounds()
        {
            if (Time.unscaledTime < placeNextLook) return;
            placeNextLook = Time.unscaledTime + PlaceLookSeconds;
            PlaceSounds.Place = SoundPlaceNow();
        }

        internal SoundPlace SoundPlaceNow()
        {
            if (currentSession == null) return SoundPlace.None;
            if (camp != null && camp.Visible) return SoundPlace.Camp;
            if (raidView != null && raidView.Visible) return SoundPlaces.OfDungeon(currentSession.Raids.Fighter?.Boss.Dungeon?.Id);
            if (towerView != null && towerView.Visible) return SoundPlace.Dungeon;
            if (selected == null) return SoundPlace.Town; // the bank, the quest board, the shop and the town itself
            if (!IsCombatSkill(selected.Id)) return SoundPlaces.OfSkill(selected.Id);
            bool fights = combat != null && combat.IsActive;
            return SoundPlaces.OfFight(fights ? combat.ActiveAreaId : null, fights ? combat.ActiveDungeonId : null);
        }
    }
}
