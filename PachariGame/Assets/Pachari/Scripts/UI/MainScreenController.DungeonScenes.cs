using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Some dungeons have a picture of their own (Resources/Pachari/Dungeons). It is shown behind the fight in them and behind their page in the list.</summary>
    public static class DungeonScenes
    {
        public static Texture2D Of(string dungeonId) => string.IsNullOrEmpty(dungeonId) ? null : Resources.Load<Texture2D>("Pachari/Dungeons/" + dungeonId);
        public static StyleBackground Style(Texture2D picture) => picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
    }

    public partial class MainScreenController
    {
        /// <summary>The picture behind a skill's page: in a fight in a dungeon with its own picture, that one.</summary>
        private StyleBackground SkillPicture(SkillDefinition skill) =>
            DungeonScenes.Style((IsCombatSkill(skill.Id) ? DungeonScenes.Of(currentSession?.Combat.ActiveDungeonId) : null) ?? skill.Backdrop);

        private void OnDungeonSceneChanged()
        {
            if (selected != null && IsCombatSkill(selected.Id)) skillBackdrop.style.backgroundImage = SkillPicture(selected); }
    }
}
