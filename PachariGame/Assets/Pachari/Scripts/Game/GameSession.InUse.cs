using Pachari.Items;

namespace Pachari.Game
{
    /// <summary>
    /// The potions, arrows and bait in their slots, and the runes a mage casts with now. They lie in the bank like all goods, but the player uses them: no single click
    /// gives them away, only a yes to a question that says what they are.
    /// </summary>
    public partial class GameSession
    {
        /// <summary>This stack is in a potion, ammo or bait slot, or these are the runes of the next spell.</summary>
        public bool IsInUse(string itemId) => skillDatabase?.FindItem(itemId) is { } item
            && (item.IsRune ? Combat.AmmoFor("magic") == item : Equipment.Wears(itemId) && (item.IsAmmo || item.IsBait || item.HealingAmount > 0));

        /// <summary>"These are the potions you fight with. Give 150 of 160?", on two lines.</summary>
        public string InUseQuestion(string itemId, long give) => $"{InUseText(itemId)}\nGive {give:N0} of {Inventory.Count(itemId):N0}?";

        private string InUseText(string itemId)
        {
            var item = skillDatabase.FindItem(itemId);
            return item.IsBait ? "This is the bait you fish with." : item.IsRune ? "These are the runes you cast with." : item.IsBoltAmmo ? "These are the bolts you fight with." : item.IsAmmo ? "These are the arrows you fight with."
                : (item.Id.EndsWith("_potion") || item.Id.EndsWith("_tonic") || item.Id.EndsWith("_elixir")) ? "These are the potions you fight with." : "This is the food you fight with.";
        }

        /// <summary>What a yes would leave behind.</summary>
        public string InUseRest(string itemId, long give) => Inventory.Count(itemId) - give is > 0 and var rest ? $"{rest:N0} stay in your slot." : "Your slot will be empty then.";
    }
}
