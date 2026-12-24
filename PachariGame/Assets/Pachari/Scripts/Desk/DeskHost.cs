using System.IO;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Desk
{
    /// <summary>
    /// Ties the Windows messages and the quiet drawing to the running game: it watches where the window is, and saves when
    /// Windows shuts down. It makes itself and lives as long as the game.
    /// </summary>
    public sealed class DeskHost : MonoBehaviour
    {
        private const float LookEvery = 0.25f;
        public static DeskHost Instance { get; private set; }
        public DeskMessages Messages { get; } = new();

        private GameManager game;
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
            if (SecondStart.ShouldGo(Application.productName)) { Application.Quit(); return; } // the first one opens instead
            Application.quitting += WindowsDesk.Close;
            WindowsDesk.Prepare(Application.productName, Path.Combine(Application.persistentDataPath, "clock_icon.txt"));
        }

        private void OnDestroy()
        {
            Application.quitting -= WindowsDesk.Close;
            WindowsDesk.Close();
            if (Instance == this) Instance = null;
        }

        private GameManager Game => game != null ? game : game = FindAnyObjectByType<GameManager>();

        private void Update()
        {
            while (WindowsDesk.Calls.TryDequeue(out var call))
                switch (call)
                {
                    case DeskCall.Open: LookAtWindow(); break;
                    case DeskCall.Quit: Application.Quit(); break;
                    case DeskCall.WindowsCloses:
                        if (Game != null) Game.SaveNow();
                        PlayerPrefs.Save();
                        WindowsDesk.Saved();
                        break;
                }
            bool front = Application.isFocused && GameSettings.Place == WindowPlace.Front;
            if (front) Messages.Take(0, true);
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            if (front) { GameSettings.WatchScreen(); return; }
            LookAtWindow();
            var (title, text) = Messages.Take(Time.realtimeSinceStartupAsDouble, Application.isFocused);
            if (text != null) WindowsDesk.Say(title, text);
        }

        // GameManager hears when the window comes to the front or goes behind another one; whether it can be seen at all is asked here.
        private static void LookAtWindow()
        {
            if (Application.isFocused && !WindowsDesk.IsWindowGone()) { GameSettings.Place = WindowPlace.Front; return; }
            GameSettings.Place = WindowsDesk.IsWindowGone() ? WindowPlace.Hidden : GameSettings.SmallWindow ? WindowPlace.Strip : WindowPlace.Behind;
        }
    }
}
