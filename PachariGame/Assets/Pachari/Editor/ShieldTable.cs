using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Editor
{
    /// <summary>Writes level and armour of every shield from the table in Shields.cs into the items, and takes the speed off them. Run it after anything that makes shields.</summary>
    public static class ShieldTable
    {
        [MenuItem("Pachari/Shields From The Table")]
        public static void Write()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            foreach (var forged in Shields.All)
            {
                database.FindItem(forged.Id).EditorSetRequiredSkillLevel(forged.Level);
                Armour(database.FindItem(forged.Id), forged.Armour);
            }
            foreach (var (id, armour) in Shields.ArmourOfRare) Armour(database.FindItem(id), armour);
            // The makers of the gear give everything the same speed. A shield is there to block: it makes nobody faster.
            foreach (var shield in database.AllItems)
                if (shield != null && shield.IsShield) { shield.EditorSetActionSpeed(0); EditorUtility.SetDirty(shield); }
            AssetDatabase.SaveAssets();
        }

        private static void Armour(ItemDefinition shield, int armour)
        {
            shield.EditorSetCombatStats(shield.CombatPower, armour);
            EditorUtility.SetDirty(shield);
        }
    }
}
