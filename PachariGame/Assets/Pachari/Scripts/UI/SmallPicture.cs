using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pachari.UI
{
    /// <summary>
    /// The pixel pictures of the skills and buttons are 32 pixels and drawn with hard edges. Drawn at half that size, every second row
    /// is simply left out and only noise remains. In such small places the same picture is used with smooth scaling.
    /// </summary>
    internal static class SmallPicture
    {
        private static readonly Dictionary<Texture2D, Texture2D> Made = new();

        public static Texture2D Of(Texture2D picture)
        {
            if (picture == null || picture.filterMode != FilterMode.Point || SystemInfo.copyTextureSupport == CopyTextureSupport.None) return picture;
            if (Made.TryGetValue(picture, out var made) && made != null) return made;
            made = new Texture2D(picture.width, picture.height, picture.graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
                { name = picture.name + " small", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            made.Apply(false, true);
            Graphics.CopyTexture(picture, 0, 0, made, 0, 0); // on the graphics card: the picture itself cannot be read
            return Made[picture] = made;
        }
    }
}
