using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// On Windows every method of the game is turned into machine code the first time it runs. Opening a profile runs thousands
    /// of them for the first time: that was about half of the wait after pressing Play, and part of why each page is slower to
    /// open once. So the title screen does it ahead, a few milliseconds in each frame, while the player looks at it.
    /// Before that it lets the graphics card get ready for the light of special gear.
    /// </summary>
    public sealed class ReadyAhead : MonoBehaviour
    {
        /// <summary>A frame has about 16 milliseconds and the title screen needs 2 or 3 of them.</summary>
        internal const double MillisecondsPerFrame = 4;

        private IEnumerator<MethodBase> methods;
        private System.Collections.IEnumerator lights;

        // The editor would do it again after every change of the code, and phones get machine code from the start.
#if ENABLE_MONO && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            var worker = new GameObject("Ready Ahead") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(worker);
            worker.AddComponent<ReadyAhead>();
        }
#endif

        private void Update()
        {
            if (Time.frameCount < 3) return; // the title screen comes first
            lights ??= UI.LivingGear.ReadyAhead();
            if (lights.MoveNext()) return; // one step in each frame, some of them long the first time on a PC
            methods ??= Methods(typeof(ReadyAhead).Assembly).GetEnumerator();
            if (!Work(methods, MillisecondsPerFrame)) Destroy(gameObject);
        }

        /// <summary>Makes methods ready until the time is up. False when none is left.</summary>
        internal static bool Work(IEnumerator<MethodBase> methods, double milliseconds)
        {
            var clock = Stopwatch.StartNew();
            do
            {
                if (!methods.MoveNext()) return false;
                // It stays on the main thread, because this also runs what a class sets up once, and that may ask Unity for things.
                try { methods.Current.MethodHandle.GetFunctionPointer(); }
                catch (Exception) { } // whatever is wrong with it shows when the game really calls it
            }
            while (clock.Elapsed.TotalMilliseconds < milliseconds);
            return true;
        }

        /// <summary>The methods of the game that can be made ready: the rules first, which open a profile, then the screens.</summary>
        internal static IEnumerable<MethodBase> Methods(Assembly game)
        {
            const BindingFlags own = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var type in game.GetTypes().Where(t => !t.ContainsGenericParameters).OrderBy(Turn))
            {
                foreach (var method in type.GetMethods(own)) if (CanBeReady(method)) yield return method;
                foreach (var maker in type.GetConstructors(own & ~BindingFlags.Static)) if (CanBeReady(maker)) yield return maker;
            }
        }

        private static int Turn(Type type) => type.Namespace switch
        {
            "Pachari.Game" or "Pachari.Items" or "Pachari.Skills" or "Pachari.Save" => 0,
            "Pachari.UI" => 1,
            _ => 2,
        };

        // Not those without code of their own: abstract ones, and those Windows or Unity itself brings.
        private static bool CanBeReady(MethodBase method) => !method.IsAbstract && !method.ContainsGenericParameters &&
            (method.Attributes & MethodAttributes.PinvokeImpl) == 0 &&
            (method.MethodImplementationFlags & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) == 0;
    }
}
