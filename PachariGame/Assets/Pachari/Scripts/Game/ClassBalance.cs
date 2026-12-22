using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// What tells the three classes apart when their gear is equally good: the knight is the safest and the slowest, the mage the quickest and the
    /// riskiest, the archer between them. One number for the hits and one for the blows, and the only place for them: the live fight, the time away, the
    /// forecasts, raids and the tower all come here (CombatManager.PlayerDamage and IncomingDamageFrom). ClassBalanceTests holds the order.
    /// </summary>
    public static class ClassBalance
    {
        /// <summary>
        /// What a hit does, as a multiple. Bows and staffs have less power than swords of the same tier, so more than one does not mean stronger: a knight
        /// takes 8 to 10% longer for an enemy than an archer, a mage about 5% less.
        /// </summary>
        public static float Damage(string style) => style == "ranged" ? 1.07f : style == "magic" ? 1.14f : .945f;

        /// <summary>
        /// How much of a blow lands. Archers and mages fight from a distance, so a blow on them is weaker than on a knight in the thick of it: up to level 50
        /// that is 28% less for archers, then it shrinks to 18% at level 95, and 22% less for mages. A knight has metal, a
        /// shield and his blocks instead, and a little less from here: from as much as an archer at level 1 down to 8% at level 30. It more than makes up for his
        /// longer fights.
        /// </summary>
        public static float Taken(string style, int enemyLevel) =>
            style == "ranged" ? Mathf.Lerp(.72f, .82f, Mathf.InverseLerp(50, 95, enemyLevel)) : style == "magic" ? .78f : Mathf.Lerp(.72f, .92f, Mathf.InverseLerp(1, 30, enemyLevel));
    }
}
