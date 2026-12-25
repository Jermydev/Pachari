using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Shows the picture of an item in an Image, and lets it live there when it is a special weapon or piece of armor. For the places where one piece is
    /// looked at: its card, its page in the library, the slots it is worn in, the window when it is found. Lists and grids keep their still pictures. So do phones.
    /// </summary>
    public static class GearPicture
    {
        /// <summary>"Lives" is false where a special piece has to stay still, as one of a set that is not complete.</summary>
        public static void Show(Image image, Texture2D picture, bool lives = true)
        {
            image.image = picture;
            var view = image.Q<LivingGearView>();
            lives &= picture != null && !Application.isMobilePlatform && GearEffects.For(picture.name) != null;
            if (lives && view == null)
            {
                view = new LivingGearView();
                view.style.position = Position.Absolute;
                image.Add(view);
                image.RegisterCallback<GeometryChangedEvent>(_ => Lay(image, view));
            }
            if (view == null) return;
            // The living one draws the whole piece, also while it rests: two of them over each other would show at the edges.
            view.style.display = lives ? DisplayStyle.Flex : DisplayStyle.None;
            view.Picture = lives ? picture : null;
            image.tintColor = lives ? Color.clear : Color.white;
            Lay(image, view);
        }

        // As large as the picture is drawn in its frame, and in the same place.
        private static void Lay(Image image, LivingGearView view)
        {
            var room = image.contentRect;
            if (view.Picture == null || !(room.width > 0f) || !(room.height > 0f)) return;
            float shape = view.Picture.width / (float)view.Picture.height, high = Mathf.Min(room.height, room.width / shape), wide = high * shape;
            // Places of a child are counted from inside the border.
            view.style.left = room.center.x - wide * .5f - image.resolvedStyle.borderLeftWidth;
            view.style.top = room.center.y - high * .5f - image.resolvedStyle.borderTopWidth;
            view.style.width = wide;
            view.style.height = high;
        }
    }
}
