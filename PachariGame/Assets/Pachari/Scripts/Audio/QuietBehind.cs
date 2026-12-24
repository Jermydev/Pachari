using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;

namespace Pachari.Audio
{
    /// <summary>
    /// "Mute when the game isn't in front": everything fades out while another window is used, and comes back with the game.
    /// It turns down what is heard as a whole (the listener), so the player's volumes and mutes are never touched.
    /// </summary>
    public static class QuietBehind
    {
        public const float FadeSeconds = .4f;

        /// <summary>Faded out: nothing can be heard until the game is in front again.</summary>
        public static bool Silent { get; private set; }

        private static float heard = 1f;

        /// <summary>The next step of the fade, from 0 (silent) to 1.</summary>
        public static float Next(float now, bool quiet, float seconds) => Mathf.MoveTowards(now, quiet ? 0f : 1f, seconds / FadeSeconds);

        /// <summary>Every frame, by DeskHost.</summary>
        public static void Tick(bool inFront, float seconds)
        {
            bool quiet = !inFront && GameSettings.MuteBehind;
            float next = Next(heard, quiet, seconds);
            Silent = quiet && next <= 0f;
            if (next == heard) return;
            heard = next;
            AudioListener.volume = heard;
        }

        /// <summary>Everything can be heard again: at the start, and when nobody calls Tick any more.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            Silent = false;
            heard = 1f;
            AudioListener.volume = 1f;
        }
    }

    public partial class MusicPlayer
    {
        private readonly List<AudioSource> heldBehind = new();
        private bool holdsBehind;

        /// <summary>While the game is silent behind another window the songs stand still, and then go on from the same second. True while they do.</summary>
        private bool HoldBehind()
        {
            if (QuietBehind.Silent == holdsBehind) return holdsBehind;
            holdsBehind = QuietBehind.Silent;
            if (holdsBehind)
            {
                foreach (var source in GetComponents<AudioSource>())
                    if (source.isPlaying) { source.Pause(); heldBehind.Add(source); }
                return true;
            }
            foreach (var source in heldBehind) if (source != null) source.UnPause();
            heldBehind.Clear();
            return false;
        }
    }
}
