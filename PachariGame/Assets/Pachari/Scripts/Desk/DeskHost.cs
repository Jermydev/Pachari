using System.IO;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Desk
{
    /// <summary>
    /// Ties the Windows messages, the level on the taskbar and the quiet drawing to the running game: it watches where the
    /// window is, and saves when Windows shuts down. It makes itself and lives as long as the game.
    /// </summary>
    public sealed class DeskHost : MonoBehaviour
    {
        private const float LookEvery = 0.25f, IconEvery = 1f;
        public static DeskHost Instance { get; private set; }
        public DeskMessages Messages { get; } = new();

        private GameManager game;
        private float nextLook, nextIcon;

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
            QuietBehind.Reset();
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
            if (Time.unscaledTime >= nextIcon)
            {
                nextIcon = Time.unscaledTime + IconEvery;
                if (WindowsDesk.Available) TaskbarIcon.Show(DeskSettings.LevelOnTaskbar && Game != null ? LookOf(Game.Current) : null, Time.realtimeSinceStartupAsDouble);
            }
            bool front = Application.isFocused && GameSettings.Place == WindowPlace.Front;
            QuietBehind.Tick(front, Time.unscaledDeltaTime);
            if (front) Messages.Take(0, true);
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            if (front) { GameSettings.WatchScreen(); return; }
            LookAtWindow();
            var (title, text) = Messages.Take(Time.realtimeSinceStartupAsDouble, Application.isFocused);
            if (text != null) WindowsDesk.Say(title, text);
        }

        /// <summary>The skill that is at work now, in a fight the fighting style in use. Null when nothing runs.</summary>
        public static LevelLook? LookOf(GameSession session)
        {
            string skill = session == null ? null : session.Raids.IsFighting ? session.Raids.Style : session.Tower.IsRunning ? session.Tower.Style
                : session.Combat.IsActive ? session.Combat.ActiveSkillId : session.Runner.Current?.Skill?.Id;
            if (string.IsNullOrEmpty(skill)) return null;
            Color32 colour = MainScreenController.ColourOfSkill(skill);
            long xp = session.Skills.GetXp(skill);
            return new LevelLook(XpTable.LevelForXp(xp), XpTable.ProgressInLevel(xp), colour.r, colour.g, colour.b);
        }

        // GameManager hears when the window comes to the front or goes behind another one; whether it can be seen at all is asked here.
        private static void LookAtWindow()
        {
            if (Application.isFocused && !WindowsDesk.IsWindowGone()) { GameSettings.Place = WindowPlace.Front; return; }
            GameSettings.Place = WindowsDesk.IsWindowGone() ? WindowPlace.Hidden : GameSettings.SmallWindow ? WindowPlace.Strip : WindowPlace.Behind;
        }
    }
}
