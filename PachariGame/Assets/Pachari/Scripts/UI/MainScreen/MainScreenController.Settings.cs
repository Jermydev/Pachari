using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class MainScreenController
    {
        private Slider masterVolume, uiVolume, uiScaleSlider;
        private Button masterButton, uiSoundButton, firstLanguageConfirm;
        private DropdownField resolutionPicker, displayModePicker, qualityPicker, frameRatePicker, languagePicker, firstLanguagePicker;
        private Toggle vsyncToggle, compactNumbersToggle, backgroundMotionToggle, actionAnimationsToggle, screenEffectsToggle, showEverythingToggle, fightEffectsToggle, randomEventsToggle, hoverSoundsToggle, itemNotificationsToggle;
        private VisualElement firstLanguageModal, settingsRoot;
        private Label settingsTitle, settingsAudioHeading, settingsDisplayHeading, settingsInterfaceHeading, settingsLanguageHeading;
        private string pendingFirstLanguage = "en";
        private readonly List<(int width, int height, string text)> screenResolutions = new();
        private static readonly string[] FrameRateChoices = { "30 FPS", "60 FPS", "120 FPS", "144 FPS", "Unlimited" };

        private void SetupGameSettingsUi(VisualElement root)
        {
            settingsRoot = root;
            firstLanguageModal = root.Q("language-first-run-modal");
            firstLanguageConfirm = root.Q<Button>("language-first-run-confirm");
            firstLanguagePicker = root.Q<DropdownField>("language-first-run-choice");
            resolutionPicker = root.Q<DropdownField>("settings-resolution");
            displayModePicker = root.Q<DropdownField>("settings-display-mode");
            qualityPicker = root.Q<DropdownField>("settings-quality");
            frameRatePicker = root.Q<DropdownField>("settings-frame-rate");
            languagePicker = root.Q<DropdownField>("settings-language");
            masterVolume = root.Q<Slider>("master-volume");
            uiVolume = root.Q<Slider>("ui-volume");
            uiScaleSlider = root.Q<Slider>("settings-ui-scale");
            SetUpLargerText(root);
            masterButton = root.Q<Button>("master-button");
            uiSoundButton = root.Q<Button>("ui-button");
            vsyncToggle = root.Q<Toggle>("settings-vsync");
            compactNumbersToggle = root.Q<Toggle>("settings-compact-numbers");
            backgroundMotionToggle = root.Q<Toggle>("settings-background-motion");
            actionAnimationsToggle = root.Q<Toggle>("settings-action-animation");
            screenEffectsToggle = root.Q<Toggle>("settings-screen-effects");
            showEverythingToggle = root.Q<Toggle>("settings-show-everything");
            hoverSoundsToggle = root.Q<Toggle>("settings-hover-sounds");
            fightEffectsToggle = root.Q<Toggle>("settings-fight-effects");
            randomEventsToggle = root.Q<Toggle>("settings-random-events");
            itemNotificationsToggle = root.Q<Toggle>("settings-item-notifications");
            settingsTitle = root.Q<Label>(className: "settings-panel__title");
            settingsAudioHeading = root.Q<Label>("settings-audio-heading");
            settingsDisplayHeading = root.Q<Label>("settings-display-heading");
            settingsInterfaceHeading = root.Q<Label>("settings-interface-heading");
            settingsLanguageHeading = root.Q<Label>("settings-language-heading");
            var languageChoices = PachariLocalizationContent.Languages.Select(language => language.NativeName).ToList();
            if (firstLanguagePicker != null) firstLanguagePicker.choices = languageChoices;
            if (languagePicker != null) languagePicker.choices = languageChoices;
            if (displayModePicker != null) displayModePicker.choices = BuildDisplayModeChoices();
            if (frameRatePicker != null) frameRatePicker.choices = FrameRateChoices.ToList();
            if (qualityPicker != null) qualityPicker.choices = (QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Default" }).ToList();
            BuildResolutionChoices();
            LoadSettingsValues();
            RefreshSettingsDropdownText();
            BindSettingsStrings(root);
            PachariLocalization.Initialize();
            PachariLocalization.LocaleChanged -= OnPachariLocaleChanged;
            PachariLocalization.LocaleChanged += OnPachariLocaleChanged;
            PachariLocalization.ApplyFont(root);
            RefreshSettingsDropdownText();
            if (!GameSettings.HasSelectedLanguage) SetDisplay(firstLanguageModal, true);
            else SetDisplay(firstLanguageModal, false);
        }

        private void HookGameSettingsUi()
        {
            masterVolume?.RegisterValueChangedCallback(change => GameSettings.MasterVolume = change.newValue);
            uiVolume?.RegisterValueChangedCallback(change => SoundEffects.UiVolume = change.newValue);
            masterButton?.RegisterCallback<ClickEvent>(_ => GameSettings.MasterMuted = !GameSettings.MasterMuted);
            uiSoundButton?.RegisterCallback<ClickEvent>(_ => { SoundEffects.UiMuted = !SoundEffects.UiMuted; RefreshUiSoundButton(); });
            resolutionPicker?.RegisterValueChangedCallback(change => ApplyResolutionChoice(change.newValue));
            displayModePicker?.RegisterValueChangedCallback(change =>
            {
                int index = BuildDisplayModeChoices().IndexOf(change.newValue);
                if (index >= 0) { GameSettings.DisplayModeIndex = index; GameSettings.ApplyDisplayMode(); }
            });
            qualityPicker?.RegisterValueChangedCallback(change =>
            {
                int index = (QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Default" }).ToList().IndexOf(change.newValue);
                if (index >= 0) GameSettings.QualityIndex = index;
            });
            frameRatePicker?.RegisterValueChangedCallback(change =>
            {
                int index = FrameRateChoices.ToList().IndexOf(change.newValue);
                if (index >= 0) GameSettings.FrameRateLimit = index == FrameRateChoices.Length - 1 ? -1 : new[] { 30, 60, 120, 144 }[index];
            });
            vsyncToggle?.RegisterValueChangedCallback(change => GameSettings.VSync = change.newValue);
            foreach (var volume in new[] { masterVolume, musicVolume, sfxVolume, uiVolume }) SliderTip.On(volume, SliderTip.Percent);
            uiScaleSlider?.RegisterValueChangedCallback(change => { if (IsDraggingUiScale) NameUiScale(change.newValue); else ApplyUiScale(change.newValue); });
            uiScaleSlider?.RegisterCallback<PointerCaptureOutEvent>(_ => ApplyUiScale(uiScaleSlider.value), TrickleDown.TrickleDown);
            compactNumbersToggle?.RegisterValueChangedCallback(change =>
            {
                GameSettings.CompactNumbers = change.newValue;
                mainScreen?.EnableInClassList("screen--compact-numbers", change.newValue);
                QueueForecastRefresh();
            });
            backgroundMotionToggle?.RegisterValueChangedCallback(change => GameSettings.BackgroundMotion = change.newValue);
            actionAnimationsToggle?.RegisterValueChangedCallback(change => GameSettings.ActionAnimations = change.newValue);
            screenEffectsToggle?.RegisterValueChangedCallback(change => GameSettings.ScreenEffects = change.newValue);
            showEverythingToggle?.RegisterValueChangedCallback(change => GameSettings.ShowEverything = change.newValue);
            hoverSoundsToggle?.RegisterValueChangedCallback(change => GameSettings.HoverSounds = change.newValue);
            fightEffectsToggle?.RegisterValueChangedCallback(change => GameSettings.FightEffects = change.newValue);
            randomEventsToggle?.RegisterValueChangedCallback(change => GameSettings.RandomEvents = change.newValue);
            itemNotificationsToggle?.RegisterValueChangedCallback(change => GameSettings.ItemNotifications = change.newValue);
            languagePicker?.RegisterValueChangedCallback(change => PachariLocalization.SelectLocale(PachariLocalization.CodeForLanguageName(change.newValue)));
            firstLanguagePicker?.RegisterValueChangedCallback(change => pendingFirstLanguage = PachariLocalization.CodeForLanguageName(change.newValue));
            firstLanguageConfirm?.RegisterCallback<ClickEvent>(_ =>
            {
                if (!string.IsNullOrEmpty(pendingFirstLanguage)) GameSettings.Language = pendingFirstLanguage;
                PachariLocalization.SelectLocale(GameSettings.Language);
                GameSettings.HasSelectedLanguage = true;
                PlayerPrefs.Save();
                SetDisplay(firstLanguageModal, false);
            });
            GameSettings.MasterVolumeChanged -= RefreshMasterMuteUi;
            GameSettings.MasterMutedChanged -= RefreshMasterMuteUi;
            GameSettings.MasterVolumeChanged += RefreshMasterMuteUi;
            GameSettings.MasterMutedChanged += RefreshMasterMuteUi;
            RefreshMasterMuteUi();
        }

        private void BuildResolutionChoices()
        {
            screenResolutions.Clear();
            foreach (var resolution in Screen.resolutions)
            {
                if (resolution.width < 640 || resolution.height < 360) continue;
                if (screenResolutions.Any(entry => entry.width == resolution.width && entry.height == resolution.height)) continue;
                screenResolutions.Add((resolution.width, resolution.height, $"{resolution.width} × {resolution.height}"));
            }
            if (screenResolutions.Count == 0)
            {
                var current = Screen.currentResolution;
                screenResolutions.Add((Mathf.Max(640, current.width), Mathf.Max(360, current.height),
                    $"{Mathf.Max(640, current.width)} × {Mathf.Max(360, current.height)}"));
            }
            screenResolutions.Sort((left, right) => left.width != right.width ? left.width.CompareTo(right.width) : left.height.CompareTo(right.height));
            if (resolutionPicker != null) resolutionPicker.choices = screenResolutions.Select(entry => entry.text).ToList();
        }

        private void LoadSettingsValues()
        {
            masterVolume?.SetValueWithoutNotify(GameSettings.MasterVolume);
            uiVolume?.SetValueWithoutNotify(SoundEffects.UiVolume);
            vsyncToggle?.SetValueWithoutNotify(GameSettings.VSync);
            uiScaleSlider?.SetValueWithoutNotify(GameSettings.UiScale);
            LoadLargerText();
            compactNumbersToggle?.SetValueWithoutNotify(GameSettings.CompactNumbers);
            backgroundMotionToggle?.SetValueWithoutNotify(GameSettings.BackgroundMotion);
            actionAnimationsToggle?.SetValueWithoutNotify(GameSettings.ActionAnimations);
            screenEffectsToggle?.SetValueWithoutNotify(GameSettings.ScreenEffects);
            showEverythingToggle?.SetValueWithoutNotify(GameSettings.ShowEverything);
            hoverSoundsToggle?.SetValueWithoutNotify(GameSettings.HoverSounds);
            fightEffectsToggle?.SetValueWithoutNotify(GameSettings.FightEffects);
            randomEventsToggle?.SetValueWithoutNotify(GameSettings.RandomEvents);
            itemNotificationsToggle?.SetValueWithoutNotify(GameSettings.ItemNotifications);
            var displayChoices = BuildDisplayModeChoices();
            if (displayModePicker != null) displayModePicker.SetValueWithoutNotify(displayChoices[GameSettings.DisplayModeIndex]);
            int quality = Mathf.Clamp(GameSettings.QualityIndex, 0, Math.Max(0, qualityPicker?.choices.Count - 1 ?? 0));
            if (qualityPicker != null && qualityPicker.choices.Count > 0) qualityPicker.SetValueWithoutNotify(qualityPicker.choices[quality]);
            int frame = GameSettings.FrameRateLimit switch { 30 => 0, 60 => 1, 120 => 2, 144 => 3, _ => 4 };
            frameRatePicker?.SetValueWithoutNotify(FrameRateChoices[frame]);
            string targetResolution = $"{GameSettings.ResolutionWidth} × {GameSettings.ResolutionHeight}";
            var match = screenResolutions.FirstOrDefault(entry => entry.text == targetResolution);
            resolutionPicker?.SetValueWithoutNotify(string.IsNullOrEmpty(match.text) ? screenResolutions[screenResolutions.Count - 1].text : match.text);
            string languageName = PachariLocalization.LanguageName(GameSettings.Language);
            languagePicker?.SetValueWithoutNotify(languageName);
            firstLanguagePicker?.SetValueWithoutNotify(languageName);
            pendingFirstLanguage = GameSettings.Language;
            mainScreen?.EnableInClassList("screen--compact-numbers", GameSettings.CompactNumbers);
            ApplyUiScale(GameSettings.UiScale);
        }

        private void RefreshSettingsDropdownText()
        {
            SetDropdownText(resolutionPicker);
            SetDropdownText(displayModePicker);
            SetDropdownText(qualityPicker);
            SetDropdownText(frameRatePicker);
            SetDropdownText(largerTextPicker);
            SetDropdownText(languagePicker);
            SetDropdownText(firstLanguagePicker);
        }

        private static void SetDropdownText(DropdownField picker)
        {
            if (picker == null) return;
            var text = picker.Q<TextElement>(className: "unity-base-popup-field__text");
            if (text != null) text.text = picker.value;
        }

        private void ApplyResolutionChoice(string choice)
        {
            var resolution = screenResolutions.FirstOrDefault(entry => entry.text == choice);
            if (resolution.width > 0) GameSettings.SetResolution(resolution.width, resolution.height);
        }

        // While the mouse drags it, only the number follows: a slider that changes its own size would run away from the mouse.
        private bool IsDraggingUiScale => uiScaleSlider.Q("unity-drag-container")?.HasMouseCapture() == true || uiScaleSlider.Q("unity-dragger")?.HasMouseCapture() == true;

        private void NameUiScale(float scale)
        {
            if (uiScaleSlider != null) uiScaleSlider.label = $"{PachariLocalization.Get("settings.ui_scale", "UI scale")}: {Mathf.RoundToInt(scale * 100f)}%";
        }

        private void ApplyUiScale(float scale)
        {
            scale = Mathf.Round(scale * 100f) / 100f; // whole percents
            uiScaleSlider?.SetValueWithoutNotify(scale);
            NameUiScale(scale);
            GameSettings.UiScale = scale;
            ApplyPanelScale();
        }

        private void RefreshMasterMuteUi()
        {
            if (masterButton == null) return;
            masterButton.text = GameSettings.MasterMuted ? PachariLocalization.Get("settings.off") : PachariLocalization.Get("settings.on");
            masterButton.EnableInClassList("sound-panel__toggle--off", GameSettings.MasterMuted);
            masterVolume?.SetEnabled(!GameSettings.MasterMuted);
        }

        private void BindSettingsStrings(VisualElement root)
        {
            PachariLocalization.BindLabel(settingsTitle, "settings.title", "SETTINGS");
            PachariLocalization.BindLabel(settingsAudioHeading, "settings.audio", "AUDIO");
            PachariLocalization.BindLabel(settingsDisplayHeading, "settings.display", "DISPLAY");
            PachariLocalization.BindLabel(settingsInterfaceHeading, "settings.interface", "INTERFACE");
            PachariLocalization.BindLabel(settingsLanguageHeading, "settings.language", "LANGUAGE");
            PachariLocalization.BindLabel(root.Q<Label>("language-first-run-title"), "language.choose", "CHOOSE YOUR LANGUAGE");
            PachariLocalization.BindLabel(root.Q<Label>("language-first-run-copy"), "language.change_later", "You can change this later in Settings.");
            if (firstLanguageConfirm != null) firstLanguageConfirm.text = PachariLocalization.Get("language.continue", "Continue");
            if (soundButton != null) soundButton.text = PachariLocalization.Get("button.settings", "Settings");
            var labels = new[]
            {
                (root.Q<Label>("settings-master-label"), "settings.master", "Master"),
                (root.Q<Label>("settings-music-label"), "settings.music", "Music"),
                (root.Q<Label>("settings-effects-label"), "settings.effects", "Effects"),
                (root.Q<Label>("settings-ui-sounds-label"), "settings.ui_sounds", "UI sounds")
            };
            foreach (var (label, key, fallback) in labels) PachariLocalization.BindLabel(label, key, fallback);
            if (resolutionPicker != null) resolutionPicker.label = PachariLocalization.Get("settings.resolution", "Resolution");
            if (displayModePicker != null) displayModePicker.label = PachariLocalization.Get("settings.display_mode", "Display mode");
            if (displayModePicker != null) displayModePicker.choices = BuildDisplayModeChoices();
            if (qualityPicker != null) qualityPicker.label = PachariLocalization.Get("settings.quality", "Quality");
            if (frameRatePicker != null) frameRatePicker.label = PachariLocalization.Get("settings.frame_rate", "Frame cap");
            // The settings section already has a LANGUAGE heading, so a second inline label is redundant.
            if (languagePicker != null) languagePicker.label = string.Empty;
            if (firstLanguagePicker != null) firstLanguagePicker.label = PachariLocalization.Get("settings.language", "Language");
            NameUiScale(GameSettings.UiScale);
            if (vsyncToggle != null) vsyncToggle.label = PachariLocalization.Get("settings.vsync", "Vertical sync");
            if (compactNumbersToggle != null) compactNumbersToggle.label = PachariLocalization.Get("settings.compact_numbers", "Compact large numbers");
            if (backgroundMotionToggle != null) backgroundMotionToggle.label = PachariLocalization.Get("settings.background_motion", "Background motion");
            if (actionAnimationsToggle != null) actionAnimationsToggle.label = PachariLocalization.Get("settings.action_animations", "Combat animations");
            if (screenEffectsToggle != null) screenEffectsToggle.label = PachariLocalization.Get("settings.screen_effects", "Screen effects");
            if (showEverythingToggle != null) showEverythingToggle.label = PachariLocalization.Get("settings.show_everything", "Show everything");
            if (hoverSoundsToggle != null) hoverSoundsToggle.label = PachariLocalization.Get("settings.hover_sounds", "Soft tick when pointing at a button");
            if (fightEffectsToggle != null) fightEffectsToggle.label = PachariLocalization.Get("settings.fight_effects", "Fight effects");
            if (randomEventsToggle != null) randomEventsToggle.label = PachariLocalization.Get("settings.random_events", "Random events");
            if (itemNotificationsToggle != null) itemNotificationsToggle.label = PachariLocalization.Get("settings.item_notifications", "Item notifications");
            RefreshUiSoundButton();
            ShowMuted(musicButton, musicVolume, MusicPlayer.Muted);
            ShowMuted(sfxButton, sfxVolume, SoundEffects.Muted);
            RefreshMasterMuteUi();
        }

        private void RefreshUiSoundButton()
        {
            if (uiSoundButton == null) return;
            uiSoundButton.text = PachariLocalization.Get(SoundEffects.UiMuted ? "settings.off" : "settings.on", SoundEffects.UiMuted ? "Off" : "On");
            uiSoundButton.EnableInClassList("sound-panel__toggle--off", SoundEffects.UiMuted);
        }

        private void OnPachariLocaleChanged()
        {
            BindSettingsStrings(settingsRoot);
            if (languagePicker != null) languagePicker.SetValueWithoutNotify(PachariLocalization.LanguageName(GameSettings.Language));
            if (firstLanguagePicker != null) firstLanguagePicker.SetValueWithoutNotify(PachariLocalization.LanguageName(GameSettings.Language));
            RefreshSettingsDropdownText();
            PachariLocalization.ApplyFont(settingsRoot);
            if (database != null && currentSession != null && playerSkills != null)
            {
                if (selected != null) Select(database.Get(selected.Id) ?? selected);
                else BuildSkillList();
                RefreshTotal();
            }
        }

        private List<string> BuildDisplayModeChoices() => new()
        {
            PachariLocalization.Get("settings.exclusive", "Fullscreen"),
            PachariLocalization.Get("settings.borderless", "Borderless fullscreen"),
            PachariLocalization.Get("settings.windowed", "Windowed")
        };

        private void ClearSettingsHooks()
        {
            GameSettings.MasterVolumeChanged -= RefreshMasterMuteUi;
            GameSettings.MasterMutedChanged -= RefreshMasterMuteUi;
            PachariLocalization.LocaleChanged -= OnPachariLocaleChanged;
        }
    }
}
