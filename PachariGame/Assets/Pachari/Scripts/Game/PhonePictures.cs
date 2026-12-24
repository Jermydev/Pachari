#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Puts a picture into the phone's own gallery, in the album Pachari. Apps may add there without asking since Android 10.</summary>
    internal static class PhonePictures
    {
        /// <summary>Where the phone keeps it, or null when it did not take it.</summary>
        public static string Save(string name, byte[] png)
        {
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (version.GetStatic<int>("SDK_INT") < 29) return null; // older phones want a permission for it
                using var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media");
                using var gallery = media.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI");
                using var values = new AndroidJavaObject("android.content.ContentValues");
                values.Call("put", "_display_name", name + ".png");
                values.Call("put", "mime_type", "image/png");
                values.Call("put", "relative_path", "Pictures/Pachari");
                using var files = UnityEngine.Android.AndroidApplication.currentActivity.Call<AndroidJavaObject>("getContentResolver");
                using var place = files.Call<AndroidJavaObject>("insert", gallery, values);
                if (place == null) return null;
                using var stream = files.Call<AndroidJavaObject>("openOutputStream", place);
                stream.Call("write", (sbyte[])(Array)png);
                stream.Call("close");
                return place.Call<string>("toString");
            }
            catch (AndroidJavaException e)
            {
                Debug.LogWarning($"The picture could not be saved: {e.Message}");
                return null;
            }
        }
    }
}
#endif
