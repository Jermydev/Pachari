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
        [Tooltip("32x32 pixel-art icon (Art/Icons/build_icons.py), shown at 2x in the bank.")]
        [SerializeField] private Texture2D icon;

        public string Id => id;
        public string DisplayName => displayName;
        public int BaseValue => baseValue;
        public Texture2D Icon => icon;

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, int newBaseValue)
        {
            id = newId;
            displayName = newName;
            baseValue = newBaseValue;
        }

        public void EditorSetIcon(Texture2D newIcon) => icon = newIcon;
#endif
    }
}
