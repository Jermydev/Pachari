using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Some dungeons have a picture of their own (Resources/Pachari/Dungeons). It is shown behind the fight in them and behind their page in the list.</summary>
    public static class DungeonScenes
    {
        internal const string Folder = "Pachari/Dungeons/";
        public static Texture2D Of(string dungeonId) => string.IsNullOrEmpty(dungeonId) ? null : Resources.Load<Texture2D>(Folder + dungeonId);
        /// <summary>For a dungeon that has no picture of its own: the forest at night.</summary>
        internal static Texture2D Night => Resources.Load<Texture2D>("Pachari/Backdrops/hunting");
        /// <summary>The camp of the party before a raid boss, and the inside of the Endless Tower.</summary>
        internal static Texture2D Field => Resources.Load<Texture2D>("Pachari/Backdrops/raid_field");
        internal static Texture2D Hall => Resources.Load<Texture2D>("Pachari/Backdrops/tower_inside");
        public static StyleBackground Style(Texture2D picture) => picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
    }

    /// <summary>
    /// The picture behind a skill's page. It is in memory only while its page is open or will probably be opened next: the skill that is worked on, the page
    /// before this one, and the one the mouse rests on in the list.
    /// </summary>
    public partial class MainScreenController
    {
        /// <summary>A mouse that only passes over the list on its way asks for nothing.</summary>
        private const long RestMs = 60;
        private readonly PagesAhead pagesAhead = new();
        private SkillDefinition skillShown, skillBefore, skillUnderMouse;

        private void ShowBackdrop()
        {
            if (skillShown != selected) (skillBefore, skillShown) = (skillShown, selected);
            var usual = IsCombatSkill(selected.Id) && combatPanel?.DungeonInSight != null ? database.DungeonBackdrop : selected.Backdrop;
            skillBackdrop.style.backgroundImage = DungeonScenes.Style(LargePictures.Of(PlaceFile(selected)) ?? usual);
            pageLife?.Look(); // or the moving picture of the last page would lie over it for another quarter of a second
        }

        // Shown instead of the skill's own picture: the water that is fished, and in a fight in a dungeon or on its card that dungeon. Not every dungeon has one.
        private string PlaceFile(SkillDefinition skill)
        {
            if (skill.Id == "fishing") return CastNow(WatersOf(skill))?.AreaScene is { Length: > 0 } water ? LargePictures.Folder + water : null;
            if (!IsCombatSkill(skill.Id)) return null;
            string dungeon = currentSession?.Combat.ActiveDungeonId is { Length: > 0 } fought ? fought : combatPanel?.DungeonInSight?.Id;
            return dungeon == null ? null : DungeonScenes.Folder + dungeon;
        }

        private void LoadPagesAhead() => pagesAhead.Ask(BackdropsAhead());

        internal IEnumerable<string> BackdropsAhead() => PagesNext().Where(s => s != null && s != selected).Distinct().SelectMany(BackdropFiles).Distinct();

        private IEnumerable<SkillDefinition> PagesNext()
        {
            if (currentSession == null) yield break;
            yield return runner?.Current?.Skill;
            if (combat?.CurrentEnemy != null) yield return database.Get(combat.ActiveSkillId);
            yield return skillBefore;
            yield return skillUnderMouse;
            // Before the first fight the Combat button opens the page with all three classes.
            if (skillUnderMouse != null && IsCombatSkill(skillUnderMouse.Id) && IsBeforeFirstFight)
                foreach (var (id, _) in ClassTexts) yield return database.Get(id);
        }

        private IEnumerable<string> BackdropFiles(SkillDefinition skill)
        {
            string place = PlaceFile(skill);
            if (place != null) yield return place;
            if (place == null || IsCombatSkill(skill.Id)) yield return skill.BackdropFile;
        }

        /// <summary>When the mouse rests on this button, the page it opens is loaded.</summary>
        private void LoadWhenPointedAt(VisualElement button, System.Func<SkillDefinition> page)
        {
            var rest = button.schedule.Execute(() =>
            {
                if (currentSession == null) return;
                skillUnderMouse = page();
                LoadPagesAhead();
            });
            rest.Pause();
            button.RegisterCallback<PointerEnterEvent>(_ => rest.ExecuteLater(RestMs));
            button.RegisterCallback<PointerLeaveEvent>(_ => rest.Pause());
        }

        private void OnDungeonSceneChanged()
        {
            if (selected != null && IsCombatSkill(selected.Id)) ShowBackdrop();
        }
    }
}
