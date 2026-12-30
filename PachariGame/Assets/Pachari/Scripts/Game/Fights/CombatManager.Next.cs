using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What is chosen in a fight and waits: a weapon, a shield, the points of the arrows or an element. It is put on in the moment the next enemy appears, in the
    /// tower with the next floor, and in a raid or a dungeon with others when that is over (see <see cref="FightsElsewhere"/>).
    /// </summary>
    public sealed partial class CombatManager
    {
        private readonly ItemDefinition[] nextWeapons = new ItemDefinition[4];
        private CombatDamageType? nextPoints, nextElement;

        /// <summary>The points of a ranger or the element of a mage that wait for the next enemy, or null.</summary>
        public CombatDamageType? NextType(string style) => style == "magic" ? nextElement : style == "ranged" ? nextPoints : null;

        /// <summary>The weapon of a class ("melee", "ranged", "magic") or the shield ("defence") that waits for the next enemy, or null. It lies in the bank until then.</summary>
        public ItemDefinition NextWeapon(string owner) => HandOf(owner) is >= 0 and var hand ? nextWeapons[hand] : null;

        private static int HandOf(string owner) => owner switch { "melee" => 0, "ranged" => 1, "magic" => 2, "defence" => 3, _ => -1 };
    }
}
