using UnityEngine;

namespace Pachari.UI
{
    /// <summary>Millions are never spent on one slip of the mouse: the first click on a dear look or upgrade only asks.</summary>
    public partial class MainScreenController
    {
        internal const long BigBuyFrom = 5_000_000;
        private const float BigBuySeconds = 8f;
        private string bigBuyAsked;
        private float bigBuyUntil;

        private bool IsBigBuyAsked(string id) => bigBuyAsked == id && Time.unscaledTime < bigBuyUntil;

        /// <summary>True when this click should only ask. The same button clicked again within a few seconds buys.</summary>
        private bool AsksBigBuy(string id, string name, long gold)
        {
            if (gold < BigBuyFrom || currentSession.Gold < gold || IsBigBuyAsked(id)) { bigBuyAsked = null; return false; }
            bigBuyAsked = id;
            bigBuyUntil = Time.unscaledTime + BigBuySeconds;
            shopStatus.text = $"{name} costs {gold:N0} gold. Click once more to buy it.";
            RefreshShopView();
            shopStatus.schedule.Execute(() => { if (bigBuyAsked == id && !IsBigBuyAsked(id)) { bigBuyAsked = null; shopStatus.text = ""; RefreshShopView(); } }).StartingIn((long)(BigBuySeconds * 1000) + 100);
            return true;
        }
    }
}
