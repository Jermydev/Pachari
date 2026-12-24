using System;
using System.IO;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Where pictures the player saves go: the folder "Pachari" in their own Pictures. While the game is being worked on in the editor, a temporary folder instead.</summary>
    public static class PictureFolder
    {
        /// <summary>Another folder, for tests.</summary>
        internal static string Instead;

        public static string Path
        {
            get
            {
                if (!string.IsNullOrEmpty(Instead)) return Instead;
                if (Application.isEditor) return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PachariPictures", Application.productName);
                string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                return System.IO.Path.Combine(string.IsNullOrEmpty(pictures) ? Application.persistentDataPath : pictures, "Pachari");
            }
        }

        /// <summary>A file name every computer takes, whatever the player called themselves.</summary>
        public static string SafeName(string name)
        {
            var text = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
                text.Append(char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' ? c : '_');
            string safe = text.ToString().Trim();
            return safe.Length == 0 ? "Pachari" : safe.Length > 80 ? safe[..80].Trim() : safe;
        }

        /// <summary>Writes a picture and gives back its path, or null when the folder can't be written to. Never replaces an older one.</summary>
        public static string Save(string name, byte[] png)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return PhonePictures.Save(SafeName(name), png);
#else
            try
            {
                Directory.CreateDirectory(Path);
                string safe = SafeName(name), file = System.IO.Path.Combine(Path, safe + ".png");
                for (int i = 2; File.Exists(file); i++) file = System.IO.Path.Combine(Path, $"{safe} {i}.png");
                File.WriteAllBytes(file, png);
                return file;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                Debug.LogWarning($"The picture could not be saved: {e.Message}");
                return null;
            }
#endif
        }

        /// <summary>Shows the folder in the file window of the computer. Not in the editor: nobody sits there. A phone has no such window: the picture is in its gallery.</summary>
        public static void Open()
        {
            if (!Application.isEditor && !Application.isMobilePlatform) Application.OpenURL(new Uri(Path + System.IO.Path.DirectorySeparatorChar).AbsoluteUri);
        }
    }
}
