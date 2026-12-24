using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The sound panel in the header, and the click beside it that closes it and the other menus.</summary>
    public partial class MainScreenController
    {
        /// <summary>Skill whose sound plays as a sample when the effects slider is let go.</summary>
        private string SampleSkillId => runner?.Current?.Skill != null ? runner.Current.Skill.Id
            : selected != null ? selected.Id : "mining";

        private bool IsSoundPanelOpen => soundPanel != null && soundPanel.ClassListContains("sound-panel--open") && !IsFadingOut(soundPanel);

        /// <summary>
        /// Hangs a drop-down just below the header control that opens it, right edges lined up, so
        /// it never covers its own button (or its neighbours) at any screen size or UI scale.
        /// </summary>
        private void PlaceUnder(VisualElement menu, VisualElement anchor)
        {
            if (headerMoreMenu != null && anchor?.parent == headerMoreMenu) anchor = headerMoreButton;
            if (menu?.parent == null || anchor == null || anchor.panel == null) return;
            var bounds = anchor.worldBound;
            var corner = menu.parent.WorldToLocal(new Vector2(bounds.xMax, bounds.yMax));
            menu.style.right = Mathf.Max(0f, menu.parent.layout.width - corner.x);
            menu.style.top = corner.y + 6f;
        }

        private void SetSoundPanelOpen(bool open)
        {
            if (open) PlaceUnder(soundPanel, soundButton);
            FadeMenu(soundPanel, open, on => soundPanel?.EnableInClassList("sound-panel--open", on));
            if (itemToastStack != null) itemToastStack.style.visibility = open ? Visibility.Hidden : StyleKeyword.Null; // not over the settings
            soundButton?.EnableInClassList("header__sound--open", open);
        }

        private void OnRootPointerDown(PointerDownEvent e)
        {
            if (e.target is not VisualElement target) return;
            // A click anywhere else closes the Settings, Debug Skills and skill completion drop-downs.
            // A press on the button that opened one is left alone: the button toggles it itself.
            if (IsSoundPanelOpen && !IsPressOn(soundPanel, target, e) && !IsPressOn(soundButton, target, e))
                SetSoundPanelOpen(false);
            if (IsDebugSkillsOpen && !IsPressOn(debugSkillsPanel, target, e) && !IsPressOn(debugSkillsButton, target, e))
                SetDebugSkillsOpen(false);
            if (IsCompletionOpen && !IsPressOn(completionPanel, target, e) && !IsPressOn(totalLevelBadge, target, e))
                SetCompletionOpen(false);
            if (IsGoalsOpen && !IsPressOn(goalPanel, target, e) && !IsPressOn(goalFold, target, e)) SetGoalsOpen(false);
            if (IsNotificationsOpen && !IsPressOn(notificationsPanel, target, e) && !IsPressOn(notificationsButton, target, e))
                SetNotificationsOpen(false);
        }

        /// <summary>
        /// Whether a press landed on an element. VisualElement.Contains only counts what is inside the
        /// element, not the element itself, and a press can arrive aimed elsewhere, so the area is
        /// checked too; otherwise a toggle button would close its menu on the press and open it
        /// again on the click.
        /// </summary>
        private static bool IsPressOn(VisualElement element, VisualElement target, PointerDownEvent e) =>
            element != null && (target == element || element.Contains(target) || element.worldBound.Contains(e.position));

        private void OnMusicMutedChanged(bool muted) => ShowMuted(musicButton, musicVolume, muted);

        private void OnSfxMutedChanged(bool muted) => ShowMuted(sfxButton, sfxVolume, muted);

        private static void ShowMuted(Button toggle, Slider volume, bool muted)
        {
            if (toggle != null)
            {
                toggle.text = PachariLocalization.Get(muted ? "settings.off" : "settings.on", muted ? "Off" : "On");
                toggle.EnableInClassList("sound-panel__toggle--off", muted);
            }
            volume?.EnableInClassList("sound-panel__volume--off", muted);
        }
    }
}
