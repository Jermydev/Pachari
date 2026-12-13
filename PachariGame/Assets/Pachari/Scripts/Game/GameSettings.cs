using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Local preferences, kept outside profile saves so display settings are device-specific.</summary>
    public static class GameSettings
    {
        private const string MasterVolumeKey = "pachari.settings.master-volume";
        private const string MasterMuteKey = "pachari.settings.master-muted";
        private const string ResolutionWidthKey = "pachari.settings.resolution-width";
        private const string ResolutionHeightKey = "pachari.settings.resolution-height";
        private const string DisplayModeKey = "pachari.settings.display-mode";
        private const string QualityKey = "pachari.settings.quality";
        private const string FrameRateKey = "pachari.settings.frame-rate";
        private const string VSyncKey = "pachari.settings.vsync";
        private const string UiScaleKey = "pachari.settings.ui-scale";
        private const string CompactNumbersKey = "pachari.settings.compact-numbers";
        private const string SkillListCollapsedKey = "pachari.settings.skill-list-collapsed";
        private const string BackgroundMotionKey = "pachari.settings.background-motion";
        private const string ActionAnimationsKey = "pachari.settings.action-animations";
        private const string ItemNotificationsKey = "pachari.settings.item-notifications";
        private const string LanguageKey = "pachari.settings.language";
        private const string LanguageSelectedKey = "pachari.settings.language-selected";

        public static event System.Action MasterVolumeChanged;
        public static event System.Action MasterMutedChanged;

        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
            set
            {
                float next = Mathf.Clamp01(value);
                if (Mathf.Approximately(next, MasterVolume)) return;
                PlayerPrefs.SetFloat(MasterVolumeKey, next);
                MasterVolumeChanged?.Invoke();
            }
        }
        public static bool MasterMuted
        {
            get => PlayerPrefs.GetInt(MasterMuteKey, 0) == 1;
            set
            {
                if (value == MasterMuted) return;
                PlayerPrefs.SetInt(MasterMuteKey, value ? 1 : 0);
                MasterMutedChanged?.Invoke();
            }
        }
        public static int ResolutionWidth => PlayerPrefs.GetInt(ResolutionWidthKey, Screen.currentResolution.width);
        public static int ResolutionHeight => PlayerPrefs.GetInt(ResolutionHeightKey, Screen.currentResolution.height);
        public static int DisplayModeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(DisplayModeKey, 0), 0, 2);
            set => PlayerPrefs.SetInt(DisplayModeKey, Mathf.Clamp(value, 0, 2));
        }
        public static int QualityIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            set
            {
                int level = Mathf.Clamp(value, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
                PlayerPrefs.SetInt(QualityKey, level);
                QualitySettings.SetQualityLevel(level, true);
            }
        }
        public static int FrameRateLimit
        {
            get => PlayerPrefs.GetInt(FrameRateKey, 60);
            set
            {
                PlayerPrefs.SetInt(FrameRateKey, value);
                Application.targetFrameRate = value <= 0 ? -1 : value;
            }
        }
        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
                QualitySettings.vSyncCount = value ? 1 : 0;
            }
        }
        public static float UiScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(UiScaleKey, 1f), 0.8f, 1.2f);
            set => PlayerPrefs.SetFloat(UiScaleKey, Mathf.Clamp(value, 0.8f, 1.2f));
        }
        public static bool CompactNumbers
        {
            get => PlayerPrefs.GetInt(CompactNumbersKey, 0) == 1;
            set => PlayerPrefs.SetInt(CompactNumbersKey, value ? 1 : 0);
        }
        /// <summary>Desktop: the skill list folded down to icons, levels and percents.</summary>
        public static bool SkillListCollapsed
        {
            get => PlayerPrefs.GetInt(SkillListCollapsedKey, 0) == 1;
            set => PlayerPrefs.SetInt(SkillListCollapsedKey, value ? 1 : 0);
        }
        public static bool BackgroundMotion
        {
            get => PlayerPrefs.GetInt(BackgroundMotionKey, 1) == 1;
            set => PlayerPrefs.SetInt(BackgroundMotionKey, value ? 1 : 0);
        }
        public static bool ActionAnimations
        {
            get => PlayerPrefs.GetInt(ActionAnimationsKey, 1) == 1;
            set => PlayerPrefs.SetInt(ActionAnimationsKey, value ? 1 : 0);
        }
        public static bool ItemNotifications
        {
            get => PlayerPrefs.GetInt(ItemNotificationsKey, 1) == 1;
            set => PlayerPrefs.SetInt(ItemNotificationsKey, value ? 1 : 0);
        }
        public static string Language
        {
            get => PlayerPrefs.GetString(LanguageKey, "en");
            set => PlayerPrefs.SetString(LanguageKey, string.IsNullOrEmpty(value) ? "en" : value);
        }
        public static bool HasSelectedLanguage
        {
            get => PlayerPrefs.GetInt(LanguageSelectedKey, 0) == 1;
            set => PlayerPrefs.SetInt(LanguageSelectedKey, value ? 1 : 0);
        }

        public static void SetResolution(int width, int height)
        {
            if (width < 640 || height < 360) return;
            PlayerPrefs.SetInt(ResolutionWidthKey, width);
            PlayerPrefs.SetInt(ResolutionHeightKey, height);
            ApplyDisplayMode();
        }

        public static void ApplyDisplayMode()
        {
            var mode = DisplayModeIndex switch
            {
                1 => FullScreenMode.FullScreenWindow,
                2 => FullScreenMode.Windowed,
                _ => FullScreenMode.ExclusiveFullScreen,
            };
            Screen.SetResolution(ResolutionWidth, ResolutionHeight, mode);
        }

        public static void Apply()
        {
            QualitySettings.SetQualityLevel(QualityIndex, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = FrameRateLimit <= 0 ? -1 : FrameRateLimit;
            ApplyDisplayMode();
        }
    }
}
