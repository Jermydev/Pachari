using Pachari.Desk;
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
        private const string TextPercentKey = "pachari.settings.text-percent";
        private const string HandheldKey = "pachari.settings.handheld-defaults";
        private const string CompactNumbersKey = "pachari.settings.compact-numbers";
        private const string SkillListCollapsedKey = "pachari.settings.skill-list-collapsed";
        private const string BackgroundMotionKey = "pachari.settings.background-motion";
        private const string ActionAnimationsKey = "pachari.settings.action-animations";
        private const string ItemNotificationsKey = "pachari.settings.item-notifications";
        private const string FriendStatusKey = "pachari.settings.friend-status";
        private const string FriendMomentsKey = "pachari.settings.friend-moments";
        private const string ScreenEffectsKey = "pachari.settings.screen-effects";
        private const string FightEffectsKey = "pachari.settings.fight-effects";
        private const string ShowEverythingKey = "pachari.settings.show-everything";
        private const string RandomEventsKey = "pachari.settings.random-events";
        private const string HoverSoundsKey = "pachari.settings.hover-sounds";
        private const string MuteBehindKey = "pachari.settings.mute-behind";
        private const string AutoSellExplainedKey = "pachari.settings.auto-sell-explained";
        private const string SmallWindowKey = "pachari.settings.small-window";
        private const string SmallWindowTopKey = "pachari.settings.small-window-top";
        private const string PreviousWindowKey = "pachari.settings.small-window-previous";
        private const string TutorialsKey = "pachari.settings.help-opens"; // the name from when it only stopped the help
        private const string LanguageKey = "pachari.settings.language";
        private const string LanguageSelectedKey = "pachari.settings.language-selected";

        public static event System.Action MasterVolumeChanged;
        public static event System.Action MasterMutedChanged;
        public static event System.Action ScreenEffectsChanged;
        public static event System.Action ShowEverythingChanged;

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
        /// <summary>The player picked a screen size or mode in Settings.</summary>
        public static bool HasDisplayChoice => PlayerPrefs.HasKey(DisplayModeKey) || PlayerPrefs.HasKey(ResolutionWidthKey);
        public static int DisplayModeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(DisplayModeKey, IndexOf(Screen.fullScreenMode)), 0, 2); // not picked yet: what it is now
            set => PlayerPrefs.SetInt(DisplayModeKey, Mathf.Clamp(value, 0, 2));
        }
        private static int IndexOf(FullScreenMode mode) => mode switch { FullScreenMode.ExclusiveFullScreen => 0, FullScreenMode.Windowed => 2, _ => 1 };
        public static int QualityIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            set
            {
                int level = Mathf.Clamp(value, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
                PlayerPrefs.SetInt(QualityKey, level);
                SetQuality(level);
                ApplyFrameRate(); // each quality level brings its own vsync setting
            }
        }
        public static int FrameRateLimit
        {
            get => PlayerPrefs.GetInt(FrameRateKey, 60);
            set
            {
                PlayerPrefs.SetInt(FrameRateKey, value);
                ApplyFrameRate();
            }
        }
        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
                ApplyFrameRate();
            }
        }
        public static float UiScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(UiScaleKey, 1f), 0.8f, 1.2f);
            set => PlayerPrefs.SetFloat(UiScaleKey, Mathf.Clamp(value, 0.8f, 1.2f));
        }
        /// <summary>The steps of "Larger text" in Settings. Tools/text_sizes.py has the same.</summary>
        public static readonly int[] TextPercents = { 100, 110, 125, 140 };
        /// <summary>"Larger text" in Settings: how large the letters are, always one of <see cref="TextPercents"/>. UiScale is another thing: it makes the whole screen larger, buttons and pictures too.</summary>
        public static int TextPercent
        {
            get { int saved = PlayerPrefs.GetInt(TextPercentKey, 100); return System.Array.IndexOf(TextPercents, saved) < 0 ? 100 : saved; }
            set => PlayerPrefs.SetInt(TextPercentKey, System.Array.IndexOf(TextPercents, value) < 0 ? 100 : value);
        }
        /// <summary>A font size as "Larger text" makes it, for the few that are set in code. The styles have it from UI/TextSizes.uss: text up to 16 grows by the whole step, larger text by as many pixels as that.</summary>
        public static float TextSize(float size) => size + Mathf.Min(size, 16f) * (TextPercent - 100) / 100f;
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
        /// <summary>"Combat animations" in Settings: the fighters on the fight page breathe, strike and flinch. It was called "Action animations", and is still stored under that name.</summary>
        public static bool ActionAnimations
        {
            get => PlayerPrefs.GetInt(ActionAnimationsKey, 1) == 1;
            set => PlayerPrefs.SetInt(ActionAnimationsKey, value ? 1 : 0);
        }
        /// <summary>
        /// "Screen effects" in Settings: buttons that bounce, windows that fade in, hits that shake. For looks only:
        /// with it off everything still works, at once. Anything that moves for show asks this first.
        /// </summary>
        public static bool ScreenEffects
        {
            get => PlayerPrefs.GetInt(ScreenEffectsKey, 1) == 1;
            set
            {
                if (value == ScreenEffects) return;
                PlayerPrefs.SetInt(ScreenEffectsKey, value ? 1 : 0);
                ScreenEffectsChanged?.Invoke();
            }
        }
        /// <summary>
        /// "Show everything" in Settings: all cards large, every group open and a frame round everything, as it was before the pages got calmer.
        /// Off for everybody. It belongs to this PC, not to a profile. What a page leaves out for calm asks this first.
        /// </summary>
        public static bool ShowEverything
        {
            get => PlayerPrefs.GetInt(ShowEverythingKey, 0) == 1;
            set
            {
                if (value == ShowEverything) return;
                PlayerPrefs.SetInt(ShowEverythingKey, value ? 1 : 0);
                ShowEverythingChanged?.Invoke();
            }
        }
        /// <summary>"Fight effects" in Settings: damage numbers, the flash on a hit and the shake of a boss's blow.</summary>
        public static bool FightEffects
        {
            get => PlayerPrefs.GetInt(FightEffectsKey, 1) == 1;
            set => PlayerPrefs.SetInt(FightEffectsKey, value ? 1 : 0);
        }
        /// <summary>The small things that happen now and then while training (RandomEvents).</summary>
        public static bool RandomEvents
        {
            get => PlayerPrefs.GetInt(RandomEventsKey, 1) == 1;
            set => PlayerPrefs.SetInt(RandomEventsKey, value ? 1 : 0);
        }
        /// <summary>The very soft tick when the mouse moves onto a button.</summary>
        public static bool HoverSounds
        {
            get => PlayerPrefs.GetInt(HoverSoundsKey, 1) == 1;
            set => PlayerPrefs.SetInt(HoverSoundsKey, value ? 1 : 0);
        }
        /// <summary>"Tutorials" in Settings: the help that opens by itself on a new page, and the beginner tips. The ? button works either way.</summary>
        public static bool Tutorials
        {
            get => PlayerPrefs.GetInt(TutorialsKey, 1) == 1;
            set => PlayerPrefs.SetInt(TutorialsKey, value ? 1 : 0);
        }
        /// <summary>No music and no sounds while another window is in front (QuietBehind). Computers only.</summary>
        public static bool MuteBehind
        {
            get => PlayerPrefs.GetInt(MuteBehindKey, 0) == 1;
            set => PlayerPrefs.SetInt(MuteBehindKey, value ? 1 : 0);
        }
        public static bool ItemNotifications
        {
            get => PlayerPrefs.GetInt(ItemNotificationsKey, 1) == 1;
            set => PlayerPrefs.SetInt(ItemNotificationsKey, value ? 1 : 0);
        }
        /// <summary>A golden message for a friend's big moment.</summary>
        public static bool FriendMoments
        {
            get => PlayerPrefs.GetInt(FriendMomentsKey, 1) == 1;
            set => PlayerPrefs.SetInt(FriendMomentsKey, value ? 1 : 0);
        }
        /// <summary>Steam friends see what the player is doing.</summary>
        public static bool FriendStatus
        {
            get => PlayerPrefs.GetInt(FriendStatusKey, 1) == 1;
            set => PlayerPrefs.SetInt(FriendStatusKey, value ? 1 : 0);
        }
        /// <summary>Set once the player has confirmed "sell automatically" for the first time.</summary>
        public static bool AutoSellExplained
        {
            get => PlayerPrefs.GetInt(AutoSellExplainedKey, 0) == 1;
            set => PlayerPrefs.SetInt(AutoSellExplainedKey, value ? 1 : 0);
        }
        /// <summary>The game is a thin strip (small window mode). Only the Windows game remembers it; the editor never saves it.</summary>
        public static bool SmallWindow
        {
            get => PlayerPrefs.GetInt(SmallWindowKey, 0) == 1;
            set { if (!Application.isEditor) PlayerPrefs.SetInt(SmallWindowKey, value ? 1 : 0); }
        }
        /// <summary>The strip sits at the top edge of the screen instead of the bottom.</summary>
        public static bool SmallWindowAtTop
        {
            get => PlayerPrefs.GetInt(SmallWindowTopKey, 0) == 1;
            set { if (!Application.isEditor) PlayerPrefs.SetInt(SmallWindowTopKey, value ? 1 : 0); }
        }
        /// <summary>The window size and mode before the strip, as "width,height,mode", so the full window comes back as it was.</summary>
        public static string PreviousWindow
        {
            get => PlayerPrefs.GetString(PreviousWindowKey, "");
            set { if (!Application.isEditor) PlayerPrefs.SetString(PreviousWindowKey, value ?? ""); }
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

        public const float HandheldUiScale = 1.2f;
        /// <summary>A small laptop screen (1366x768, 1280x720): at 100% its letters would be 9 pixels high.</summary>
        public static bool IsSmallScreen(int height) => height > 0 && height <= 800;
        /// <summary>The first start on a small handheld screen: larger text, unless the player has chosen a size. Only once, so going back to 100% stays. True if it changed something.</summary>
        public static bool UseHandheldDefaults()
        {
            if (PlayerPrefs.GetInt(HandheldKey, 0) == 1) return false;
            PlayerPrefs.SetInt(HandheldKey, 1);
            if (!Mathf.Approximately(UiScale, 1f)) return false;
            UiScale = HandheldUiScale;
            return true;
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
            int width = ResolutionWidth, height = ResolutionHeight;
            if (mode == FullScreenMode.Windowed && !Application.isEditor)
            {
                var free = Screen.mainWindowDisplayInfo.workArea; // without the taskbar
                int title = Mathf.CeilToInt(40f * Mathf.Max(96f, Screen.dpi) / 96f);
                (width, height) = FitWindow(width, height, free.width - 16, free.height - title);
            }
            Screen.SetResolution(width, height, mode);
        }

        /// <summary>A window as large as the screen would hang over its lower edge, with the bar at the bottom out of sight. It keeps its shape and gets just small enough.</summary>
        public static (int width, int height) FitWindow(int width, int height, int roomWidth, int roomHeight)
        {
            if (roomWidth < 640 || roomHeight < 360 || width <= roomWidth && height <= roomHeight) return (width, height);
            float by = Mathf.Min((float)roomWidth / width, (float)roomHeight / height);
            return (Mathf.RoundToInt(width * by), Mathf.RoundToInt(height * by));
        }

        /// <summary>At the start of the game: how well and how often to draw, as chosen last time. Unity remembers only the window by itself.</summary>
        public static void ApplyDrawing()
        {
            if (!Application.isEditor) SetQuality(QualityIndex); // in the editor it would change the project
            ApplyFrameRate();
        }

        private static void SetQuality(int level)
        {
            QualitySettings.SetQualityLevel(level, true);
            // A phone starts at Medium. Without this the middle of a small button, where its picture is squeezed most, is drawn from a tiny blurred copy.
            if (Application.isMobilePlatform) QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        }

        private static double screenRate;
        private static FullScreenMode screenMode;
        private static readonly ScreenPace pace = new();
        /// <summary>The window may have gone to another screen, or the screen has another refresh rate now: 60 frames are another share of it.</summary>
        public static void WatchScreen()
        {
            if (Screen.currentResolution.refreshRateRatio.value != screenRate || Screen.fullScreenMode != screenMode) { pace.Forget(); ApplyFrameRate(); }
            else if (!Application.isEditor && pace.Watch(Time.frameCount, Time.realtimeSinceStartupAsDouble, QualitySettings.vSyncCount, FrameRateLimit, screenRate)) ApplyFrameRate();
        }

        private static WindowPlace place;

        /// <summary>Where the window is. The game carries on everywhere, drawing as much as can be seen there (QuietDrawing).</summary>
        public static WindowPlace Place
        {
            get => place;
            set
            {
                if (place == value) return;
                place = value;
                ApplyFrameRate();
                QuietDrawing.Apply(place);
            }
        }

        /// <summary>Set while another window is in front.</summary>
        public static bool InBackground
        {
            get => place != WindowPlace.Front;
            set => Place = !value ? WindowPlace.Front : SmallWindow ? WindowPlace.Strip : WindowPlace.Behind;
        }

        private static void ApplyFrameRate()
        {
            int cap = QuietDrawing.FramesFor(place, FrameRateLimit);
            screenRate = Screen.currentResolution.refreshRateRatio.value;
            screenMode = Screen.fullScreenMode;
            QualitySettings.vSyncCount = VSync && place == WindowPlace.Front && !pace.CapAlone(cap)
                ? VSyncCountFor(cap, screenRate) : 0;
            Application.targetFrameRate = cap <= 0 ? -1 : cap;
            pace.CountAnew();
        }

        /// <summary>
        /// Unity ignores the frame cap while vsync is on, so a fast screen would draw far more often than
        /// the cap. Waiting for every 2nd, 3rd or 4th refresh keeps both: 60 on a 240 Hz screen is every
        /// 4th. 0 (no vsync, the cap alone) when the screen is too fast for that.
        /// </summary>
        public static int VSyncCountFor(int cap, double refreshRate)
        {
            if (cap <= 0 || refreshRate <= 0) return 1;
            int count = Mathf.Max(1, Mathf.RoundToInt((float)(refreshRate / cap)));
            return count <= 4 ? count : 0;
        }
    }
}
