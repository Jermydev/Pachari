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
        /// What a hit does, as a multiple. Bows and staffs have less power than swords of the same tier, so more than one does not mean stronger.
        /// </summary>
        public static float Damage(string style, int level) => style == "ranged" ? Archer(level) : style == "magic" ? Mage(level) : .95f;

        /// <summary>
        /// An archer with the bow and the arrows of their level is halfway between a knight and a mage with theirs, at every level: the damage a second, both usual
        /// weapons of each class together. The bows, the swords and the staffs do not get better in the same steps, so this has a number for every ten levels and
        /// goes evenly from one to the next. ClassBalanceTests measures it.
        /// </summary>
        private static readonly float[] ArcherEveryTenLevels = { 1.23f, 1.26f, 1.195f, 1.23f, 1.115f, 1.02f, 1.005f, 1.005f, 1.03f, 1.055f, 1.05f };
        private static float Archer(int level) => Between(ArcherEveryTenLevels, level);

        private static float Between(float[] everyTenLevels, int level)
        {
            float at = Mathf.Clamp(level, 0, 100) / 10f;
            int step = Mathf.Min((int)at, everyTenLevels.Length - 2);
            return Mathf.Lerp(everyTenLevels[step], everyTenLevels[step + 1], at - step);
        }

        /// <summary>
        /// A mage with the runes of their level hits as hard as before there were runes: what the best runes of the six elements add on average at a level, this takes away, and
        /// what the staffs and wands got more so that each is clearly better than the one before. Over time a mage does about a tenth more than a knight, with the weapons of their
        /// levels. It falls so slowly that a level more never makes a mage weaker (RuneTests).
        /// </summary>
        private static readonly float[] MageEveryTenLevels = { 1.14f, 1.25f, 1.17f, 1.04f, 1.03f, 1.02f, .95f, .95f, .96f, .91f, .86f };
        private static float Mage(int level) => Between(MageEveryTenLevels, level);
        private const float MageBeforeRunes = 1.14f;

        /// <summary>For the time away from before the game knew that arrows and runes run out (CombatManager.OldArrowRule and OldRuneRule): the same at every level.</summary>
        public static float Old(string style) => style == "magic" ? MageBeforeRunes : 1.07f;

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
