namespace Pachari.Skills
{
    /// <summary>Chances that the shop's upgrades and special gear add to each round of an action, in percent.</summary>
    public struct ActionLuck
    {
        /// <summary>The action's item comes twice.</summary>
        public int DoublePercent;
        /// <summary>The round uses no materials.</summary>
        public int SavePercent;
        /// <summary>How much more often lucky finds and rare catches turn up.</summary>
        public int RarePercent;
        /// <summary>The byproducts come twice.</summary>
        public int SparePercent;
        /// <summary>An uncut gem turns up.</summary>
        public float GemPercent;
        // The ones below come from gear only.
        /// <summary>How much more often geodes and hollow logs turn up.</summary>
        public int TreasurePercent;
        /// <summary>A rare catch comes up twice.</summary>
        public int RareTwicePercent;
        /// <summary>A seed of a crop for the action's level turns up.</summary>
        public float SeedPercent;
        /// <summary>A cast uses no bait.</summary>
        public int BaitSavePercent;
        /// <summary>How much less junk comes up, and how much more often the best fish of the water.</summary>
        public int LessJunkPercent, BigFishPercent;
        /// <summary>The next better kind comes instead.</summary>
        public int BetterPercent;
        /// <summary>The round counts twice: the item and the XP, for the materials of one.</summary>
        public int AgainPercent;
        /// <summary>The round gives twice the XP.</summary>
        public int InsightPercent;
    }
}
