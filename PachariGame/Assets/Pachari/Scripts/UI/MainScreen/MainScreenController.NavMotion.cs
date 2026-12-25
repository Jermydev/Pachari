using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The pictures in the top bar come alive under the mouse: the fire flickers, the chest bounces, the awning sways.
    /// A few classes take turns and the stylesheet (WoodTheme.uss, only with "Screen effects" on) glides between them,
    /// so nothing runs and nothing is made while the mouse is elsewhere. Every clickable thing in the bar has one (TopBarTests).
    /// </summary>
    public partial class MainScreenController
    {
        private static readonly string[] NavMoves = { "nav-move--a", "nav-move--b", "nav-move--c", "nav-move--d", "nav-move--e" };
        private const long NavMoveMs = 150, GlintMs = 260;

        internal static void AddNavMotion(VisualElement tile, VisualElement icon, int steps = 2, long every = NavMoveMs, Func<bool> allowed = null)
        {
            int step = -1;
            void Show()
            {
                for (int i = 0; i < steps; i++) icon.EnableInClassList(NavMoves[i], i == step);
            }
            var timer = icon.schedule.Execute(() => { step = (step + 1) % steps; Show(); }).Every(every);
            timer.Pause();
            tile.RegisterCallback<PointerEnterEvent>(_ => { if (Pachari.Game.GameSettings.ScreenEffects && allowed?.Invoke() != false) timer.Resume(); });
            tile.RegisterCallback<PointerLeaveEvent>(_ => { timer.Pause(); step = -1; Show(); });
        }

        // The right side of the bar. The phone's bar stays still there.
        private void SetupBarMotion(VisualElement root)
        {
            bool Allowed() => !phoneLayout;
            if (totalLevelBadge?.Q(className: "total-badge__icon") is { } book && book.childCount == 0)
            {
                book.Add(new NavGlint());
                AddNavMotion(totalLevelBadge, book, 4, GlintMs, Allowed);
            }
            if (headerRelicArt != null) AddNavMotion(headerPachari, headerRelicArt, allowed: Allowed);
            if (headerMoreButton.Q(className: "header-picture--more") is { } more)
            {
                foreach (string dot in new[] { "a", "b", "c" }) // each lies on its own dot of the picture
                {
                    var one = Div("more-dot", "more-dot--" + dot);
                    one.pickingMode = PickingMode.Ignore;
                    more.Add(one);
                }
                AddNavMotion(headerMoreButton, more, 5, allowed: Allowed);
            }
            if (root.Q(className: "gold-wallet") is { } wallet && wallet.Q(className: "gold-wallet__coin") is { childCount: 0 } coin)
            {
                coin.Add(new NavGlint());
                AddNavMotion(wallet, coin, 4, GlintMs, Allowed);
                void Lit(bool on) => wallet.EnableInClassList("gold-wallet--lit", on);
                var off = wallet.schedule.Execute(() => Lit(false));
                off.Pause();
                wallet.RegisterCallback<PointerEnterEvent>(_ => { if (GameSettingsAllow()) { Lit(true); off.ExecuteLater(500); } });
                wallet.RegisterCallback<PointerLeaveEvent>(_ => Lit(false));
                bool GameSettingsAllow() => Pachari.Game.GameSettings.ScreenEffects && Allowed();
            }
        }

        // The peddler's picture is a cut of his portrait: turned or lifted, its edge would show. The cut itself moves: he leans closer and looks left and right.
        private static readonly Rect PeddlerHood = new(.283f, .681f, .479f, .319f); // hood and shoulders only: the whole figure is too small to know at this size
        private const float PeddlerCloser = .92f, PeddlerSide = .014f, PeddlerSwaySeconds = 1.2f;

        internal static Rect PeddlerLook(float seconds)
        {
            float near = Mathf.Lerp(1f, PeddlerCloser, Mathf.SmoothStep(0f, 1f, seconds / .25f));
            float width = PeddlerHood.width * near, height = PeddlerHood.height * near;
            float side = PeddlerSide * Mathf.Sin(seconds / PeddlerSwaySeconds * 2f * Mathf.PI);
            return new Rect(PeddlerHood.center.x - width / 2f + side, PeddlerHood.yMax - height, width, height); // the top of the hood stays where it is
        }

        private void AddPeddlerMotion(VisualElement tile, Image icon)
        {
            icon.uv = PeddlerHood;
            float seconds = 0f;
            var timer = icon.schedule.Execute(time => { seconds += Mathf.Min(time.deltaTime, 100) / 1000f; icon.uv = PeddlerLook(seconds); }).Every(16);
            timer.Pause();
            tile.RegisterCallback<PointerEnterEvent>(_ => { if (Pachari.Game.GameSettings.ScreenEffects && !phoneLayout) timer.Resume(); });
            tile.RegisterCallback<PointerLeaveEvent>(_ => { timer.Pause(); seconds = 0f; icon.uv = PeddlerHood; });
        }
    }

    /// <summary>A small star that shines up for a moment on the metal of a picture (nav-glint in WoodTheme.uss).</summary>
    public sealed class NavGlint : VisualElement
    {
        public NavGlint()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("nav-glint");
            generateVisualContent += context =>
            {
                var middle = contentRect.center;
                float far = Mathf.Min(contentRect.width, contentRect.height) / 2f, near = far * .2f;
                if (far < 1f) return;
                var pen = context.painter2D;
                pen.fillColor = new Color32(255, 250, 224, 255);
                pen.BeginPath();
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4f, reach = i % 2 == 0 ? far : near;
                    var at = middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                    if (i == 0) pen.MoveTo(at); else pen.LineTo(at);
                }
                pen.ClosePath();
                pen.Fill();
            };
        }
    }
}
