using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// The Sealkeeper's Lantern is a one-off reward and a death can destroy a worn charm for good. Once the story is
    /// finished, a player who no longer has it can buy it again at the quest board.
    /// </summary>
    public partial class GameSession
    {
        public const long LanternPrice = 250000;

        /// <summary>True when the story is done and the Lantern is neither in the bank nor worn.</summary>
        public bool CanBuyLantern => Quests.GetProgress(LastAct.Finale)?.claimed == true &&
            Inventory.Count(LastAct.LanternId) == 0 && !Equipment.Wears(LastAct.LanternId);

        /// <summary>Buys the Lantern again. False (nothing taken) if it is not offered, there is no room or too little gold.</summary>
        public bool TryBuyLantern()
        {
            if (!CanBuyLantern || Gold < LanternPrice || !AddBought(LastAct.LanternId, 1)) return false;
            Gold -= LanternPrice;
            GoldChanged?.Invoke(Gold);
            return true;
        }
    }
}
