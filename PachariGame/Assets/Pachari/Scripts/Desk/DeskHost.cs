using System.IO;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Desk
{
    /// <summary>
    /// Ties the icon by the clock, the Windows messages and the quiet drawing to the running game: it watches where the
    /// window is, and decides what closing it means. It makes itself and lives as long as the game.
    /// </summary>
    public sealed class DeskHost : MonoBehaviour
    {
        private const float LookEvery = 0.25f;
        public static DeskHost Instance { get; private set; }
        public DeskMessages Messages { get; } = new();
        /// <summary>Asks the player before the window goes into the icon for the first time. The screen sets it.</summary>
        public System.Action Explain { get; set; }

        private GameManager game;
        private bool quitting;
        private float nextLook;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if (Application.isMobilePlatform || Instance != null) return;
            var host = new GameObject("Desk") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<DeskHost>();
        }

        private void Awake()
        {
            Application.wantsToQuit += MayQuit;
            Application.quitting += ClockIcon.Close;
            ClockIcon.Prepare(Application.productName, Path.Combine(Application.persistentDataPath, "clock_icon.txt"));
            if (ClockIcon.Available && ClockIcon.WakeHiddenGame()) { QuitReally(); return; } // the hidden game opens instead of a second one
            RefreshIcon();
        }

        private void OnDestroy()
        {
            Application.wantsToQuit -= MayQuit;
            Application.quitting -= ClockIcon.Close;
            ClockIcon.Close();
            if (Instance == this) Instance = null;
        }

        private GameManager Game => game != null ? game : game = FindAnyObjectByType<GameManager>();

        /// <summary>After the switch in the settings.</summary>
        public static void RefreshIcon()
        {
            if (DeskSettings.ClockIcon) ClockIcon.Show(true); else if (ClockIcon.IsShown) ClockIcon.Show(false);
        }

        public void QuitReally()
        {
            quitting = true;
            Application.Quit();
        }

        /// <summary>The window goes; the game works on in the icon.</summary>
        public void Hide()
        {
            if (!ClockIcon.IsShown) { QuitReally(); return; } // no icon, no way back
            DeskSettings.ClockIconExplained = true;
            if (Game != null) Game.SaveNow();
            PlayerPrefs.Save();
            ClockIcon.HideWindow();
            GameSettings.Place = WindowPlace.Hidden;
        }

        // The X of the window, or Alt and F4.
        private bool MayQuit()
        {
            bool stays = DeskSettings.ClockIcon && ClockIcon.IsShown && !quitting && !ClockIcon.WindowsIsClosing && Game != null && Game.Current != null;
            if (!stays) return true;
            if (DeskSettings.ClockIconExplained || Explain == null) Hide(); else Explain();
            return false;
        }

        private void Update()
        {
            while (ClockIcon.Clicks.TryDequeue(out var click))
                switch (click)
                {
                    case IconClick.Open: LookAtWindow(); break;
                    case IconClick.MuteMusic: MusicPlayer.Muted = !MusicPlayer.Muted; break;
                    case IconClick.Quit: QuitReally(); break;
                    case IconClick.WindowsCloses:
                        if (Game != null) Game.SaveNow();
                        PlayerPrefs.Save();
                        ClockIcon.Saved();
                        break;
                }
            ClockIcon.MusicMuted = MusicPlayer.Muted;
            bool front = Application.isFocused && GameSettings.Place == WindowPlace.Front;
            if (front) Messages.Take(0, true);
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            if (front) { GameSettings.WatchScreen(); return; }
            LookAtWindow();
            var (title, text) = Messages.Take(Time.realtimeSinceStartupAsDouble, Application.isFocused);
            if (text != null) ClockIcon.Say(title, text);
        }

        // GameManager hears when the window comes to the front or goes behind another one; whether it can be seen at all is asked here.
        private static void LookAtWindow()
        {
            if (Application.isFocused && !ClockIcon.IsWindowGone()) { GameSettings.Place = WindowPlace.Front; return; }
            GameSettings.Place = ClockIcon.IsWindowGone() ? WindowPlace.Hidden : GameSettings.SmallWindow ? WindowPlace.Strip : WindowPlace.Behind;
        }
    }
}
