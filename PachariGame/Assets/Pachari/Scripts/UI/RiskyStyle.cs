using Pachari.Game;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>In a raid or the tower: changing to a style in which one blow can take all health takes a second click.</summary>
    public sealed class RiskyStyle
    {
        private const float Seconds = 6f;
        private string style;
        private float until;

        /// <summary>The style the page asks about now, or null.</summary>
        public string Asked => Time.realtimeSinceStartup < until ? style : null;

        /// <summary>A style was clicked. True when it is not taken yet, because the page asks first.</summary>
        public bool Asks(string clicked, bool isRisky)
        {
            bool asks = isRisky && Asked != clicked;
            style = asks ? clicked : null;
            until = asks ? Time.realtimeSinceStartup + Seconds : 0;
            return asks;
        }

        public static string Question(string style) => $"Your {CombatManager.StyleName(style)} armor is far too weak here: one blow can take all your health. Click {CombatManager.StyleName(style)} again to change anyway.";
    }
}
