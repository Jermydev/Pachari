using Pachari.Game;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// The painted picture of a companion, loaded from Resources/Pachari/Pets/&lt;skill&gt;.png (512 px, smooth). A pet that is not found
    /// yet is shown as a dark silhouette: the same picture tinted nearly black, so it needs no second texture.
    /// </summary>
    public static class CompanionArt
    {
        private const string Folder = "Pachari/Pets/";

        /// <summary>The tint that turns the picture into a silhouette (an Image keeps the alpha and multiplies the colour).</summary>
        public static readonly Color SilhouetteTint = new(.07f, .08f, .11f, 1f);

        public static Texture2D Icon(Companion pet) => Resources.Load<Texture2D>(Folder + pet.SkillId);
    }
}
