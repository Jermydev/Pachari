using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// One line on the camp screen while something of the player's is held: goods of a trade they were cut off from, or
    /// supplies for a camp that has not answered. It says what, for whom and for how long, also when they are alone.
    /// The same line says when trading and raids are closed because someone has another version of the game.
    /// </summary>
    public partial class MainScreenController
    {
        private Label heldGoodsLabel;
        private string campClosedText = "";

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
            string closed = game != null ? game.WhyCampClosed() : "";
            if (closed != campClosedText)
            {
                campClosedText = closed;
                tradeDirty = raidsDirty = true; // their buttons go by it
            }
            string text = closed;
            foreach (string held in new[] { tradeLink?.HeldText ?? "", currentSession?.Raids.HeldText ?? "" })
                if (held.Length > 0) text += text.Length > 0 ? "\n" + held : held;
            if (heldGoodsLabel.text != text) heldGoodsLabel.text = text;
            SetDisplay(heldGoodsLabel, text.Length > 0);
            RefreshCampTalk();
        }
    }
}
