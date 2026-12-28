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
        public static float Damage(string style, int level) => style == "ranged" ? 1.07f * (1f + ArcherRise * Mathf.Max(0, ArcherRiseEnds - level)) : style == "magic" ? 1.14f : .95f;

        /// <summary>
        /// Stone arrows add nothing and each better kind 2%, where the first ones once added 10% and the last ones 15%. So that no archer with the arrows of their
        /// level hits weaker than then, their own hits do a little more: 12.6% at level 1, and less with every level until it ends.
        /// </summary>
        public const float ArcherRise = .0017f;
        public const int ArcherRiseEnds = 75;

        /// <summary>
        /// A greatsword: each blow does this much more and takes this much longer than one with the sword of the same metal. Without a shield a knight takes clearly more,
        /// and with both hands on the sword he is about as quick as an archer.
        /// </summary>
        public const float GreatswordDamage = 1.48f, GreatswordInterval = 1.34f;

        /// <summary>
        /// How much of a blow lands. Archers and mages fight from a distance, so a blow on them is weaker than on a knight in the thick of it: up to level 50
        /// that is 28% less for archers and 25% for mages, then it shrinks to 18% and 23% at level 95. A knight has metal, a shield and his blocks instead, and a
        /// little less from here, so that his longer fights cost him no more potions: nothing at level 1, where bare hands must stay too little, and 8% from level 8 on. With a greatsword his fights are no longer, and he gets none of it.
        /// </summary>
        public static float Taken(string style, int enemyLevel, bool bothHands = false) =>
            style == "ranged" ? Mathf.Lerp(.72f, .82f, Mathf.InverseLerp(50, 95, enemyLevel)) : style == "magic" ? Mathf.Lerp(.75f, .77f, Mathf.InverseLerp(50, 95, enemyLevel)) : bothHands ? 1f : Mathf.Lerp(1f, .92f, Mathf.InverseLerp(1, 8, enemyLevel));
    }
}
