using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// Whether the debug menu is there: in the editor, in development builds, and in builds made with PACHARI_TEST, which run as
    /// fast as the real game (Editor/AndroidBuild.cs sets it for the APK to try out). Never in what players get.
    /// </summary>
    public static class TestTools
    {
#if PACHARI_TEST
        public static bool On => true;
#else
        public static bool On => Debug.isDebugBuild;
#endif
    }
}
