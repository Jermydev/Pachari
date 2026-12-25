using System;
using UnityEngine;

namespace Pachari.Camp
{
    /// <summary>
    /// The rendered camp art (Art/Camp/build_camp.py). To swap in new player models, replace
    /// <see cref="figureFront"/> / <see cref="figureBack"/>: their fire lighting and shadows are
    /// generated at runtime by <see cref="FireLighting"/>.
    /// </summary>
    [Serializable]
    public class CampArt
    {
        [Tooltip("The camp in full firelight. The flicker is a warm shade over it, see CampLight.")]
        public Texture2D lightCenter;
        [Tooltip("What sits in front of the animated flame (near stones, front firewood), moonlit.")]
        public Texture2D fireFront;
        [Tooltip("The same, firelit. Cross-faded over fireFront with the flicker.")]
        public Texture2D fireFrontLit;
        [Tooltip("Player sprite facing the camera (back-row seats). Greyscale, tinted per player.")]
        public Texture2D figureFront;
        [Tooltip("Player sprite seen from behind (front-row seats, facing the fire).")]
        public Texture2D figureBack;
        [Tooltip("camp_layout.json: seat, fire and figure anchor positions.")]
        public TextAsset layout;

        public bool IsComplete => lightCenter != null && fireFront != null && fireFrontLit != null &&
                                  figureFront != null && figureBack != null && layout != null;
    }
}
