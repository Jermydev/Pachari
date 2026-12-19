using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// One line on the camp screen while something of the player's is held: goods of a trade they were cut off from, or
    /// supplies for a camp that has not answered. It says what, for whom and for how long, also when they are alone.
    /// </summary>
    public partial class MainScreenController
    {
        private Label heldGoodsLabel;

        private void RefreshHeldGoods()
        {
            if (tradeRow?.parent == null) return;
            if (heldGoodsLabel == null || heldGoodsLabel.parent != tradeRow.parent)
            {
                heldGoodsLabel?.RemoveFromHierarchy();
                heldGoodsLabel = new Label { name = "camp-held-goods", enableRichText = false }; // it shows names other players chose
                heldGoodsLabel.AddToClassList("camp-held-goods");
                tradeRow.parent.Insert(tradeRow.parent.IndexOf(tradeRow) + 1, heldGoodsLabel);
                heldGoodsLabel.schedule.Execute(RefreshHeldGoods).Every(1000); // an answer can come at any time
            }
            string trade = tradeLink?.HeldText ?? "", supplies = currentSession?.Raids.HeldText ?? "";
            heldGoodsLabel.text = trade.Length > 0 && supplies.Length > 0 ? trade + "\n" + supplies : trade + supplies;
            SetDisplay(heldGoodsLabel, heldGoodsLabel.text.Length > 0);
        }
    }
}
