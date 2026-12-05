using UnityEngine;

namespace Pachari.Items
{
    /// <summary>Static data for one item: logs, ore, fish, herbs, and later gear.</summary>
    [CreateAssetMenu(menuName = "Pachari/Item Definition", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Tooltip("Gold value. Used for selling and for the trade fee.")]
        [SerializeField, Min(0)] private int baseValue;
        [SerializeField] private Sprite icon;

        public string Id => id;
        public string DisplayName => displayName;
        public int BaseValue => baseValue;
        public Sprite Icon => icon;

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, int newBaseValue)
        {
            id = newId;
            displayName = newName;
            baseValue = newBaseValue;
        }
#endif
    }
}
