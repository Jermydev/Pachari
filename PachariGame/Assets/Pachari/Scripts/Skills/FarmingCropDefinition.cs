using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>Static crop data used by the passive farming plots.</summary>
    [System.Serializable]
    public class FarmingCropDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, Range(1, XpTable.MaxLevel)] private int requiredLevel = 1;
        [SerializeField, Min(0.1f)] private float growthHours = 1f;
        [SerializeField, Min(0)] private int xp = 8;
        [SerializeField, Min(1)] private int harvestQuantity = 1;
        [SerializeField, Min(0)] private int seedReturn = 1;
        [SerializeField] private ItemDefinition seedItem;
        [SerializeField] private ItemDefinition produceItem;

        public string Id => id;
        public string DisplayName => displayName;
        public int RequiredLevel => requiredLevel;
        public float GrowthHours => growthHours;
        public int Xp => SkillPace.Apply(xp, "farming", SkillGroup.Gathering, requiredLevel);
        public int HarvestQuantity => harvestQuantity;
        public int SeedReturn => seedReturn;
        public ItemDefinition SeedItem => seedItem;
        public ItemDefinition ProduceItem => produceItem;

        public FarmingCropDefinition(string id, string displayName, int requiredLevel, float growthHours, int xp,
            int harvestQuantity, int seedReturn, ItemDefinition seedItem, ItemDefinition produceItem)
        {
            this.id = id;
            this.displayName = displayName;
            this.requiredLevel = requiredLevel;
            this.growthHours = growthHours;
            this.xp = xp;
            this.harvestQuantity = harvestQuantity;
            this.seedReturn = seedReturn;
            this.seedItem = seedItem;
            this.produceItem = produceItem;
        }
    }
}
