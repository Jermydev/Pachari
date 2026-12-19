namespace Pachari.Skills
{
    /// <summary>Chances the shop's upgrades add to each round of an action, in percent.</summary>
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
    }
}
