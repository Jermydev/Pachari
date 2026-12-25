using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// An item in a line of words: its small picture, and the words beside it. Both show the item card. For the places that named an
    /// item in words only; rows with a picture of their own use <see cref="ItemHover.MarkRow"/>.
    /// </summary>
    public static class ItemChip
    {
        /// <param name="item">Null for gold, which has the coin and no card.</param>
        public static VisualElement Of(ItemDefinition item, string words, string wordStyles)
        {
            var text = new Label { enableRichText = false, text = words };
            foreach (string style in wordStyles.Split(' ')) text.AddToClassList(style);
            var chip = new VisualElement();
            chip.AddToClassList("item-chip");
            var picture = Picture(item);
            chip.Add(picture);
            chip.Add(text);
            if (item != null) ItemHover.MarkRow(chip, () => item, picture, text);
            return chip;
        }

        /// <summary>Only the small picture, for a button that has its own words.</summary>
        public static Image Picture(ItemDefinition item)
        {
            var picture = new Image { image = item?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("item-chip__picture");
            picture.EnableInClassList("item-chip__picture--gold", item == null);
            return picture;
        }
    }
}
