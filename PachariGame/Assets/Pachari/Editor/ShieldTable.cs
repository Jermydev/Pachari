using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Editor
{
    /// <summary>Writes level and armour of every shield from the table in Shields.cs into the items.</summary>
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
            AssetDatabase.SaveAssets();
        }

        private static void Armour(ItemDefinition shield, int armour)
        {
            shield.EditorSetCombatStats(shield.CombatPower, armour);
            EditorUtility.SetDirty(shield);
        }
    }
}
