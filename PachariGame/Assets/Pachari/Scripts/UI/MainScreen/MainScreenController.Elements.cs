using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The window with the six elements of a mage. The one that is right for the enemy on the page has a gold edge.</summary>
    public partial class MainScreenController
    {
        private void ShowElements() => ShowElements(combatPanel?.ShownEnemy);

        private void ShowElements(CombatEnemyDefinition enemy)
        {
            if (uiRoot == null || currentSession == null) return;
            var panel = OpenFightWindow("element-window", "Choose your element", "combat");
            panel.AddToClassList("element-window");
            var grid = Div("elements");
            foreach (var element in DamageTypes.Elements)
            {
                bool isRight = enemy != null && DamageTypes.Bonus(enemy.WeakTo, element) > 0;
                var button = new Button(() => { currentSession.Combat.ChooseType(element); CloseFightWindow(); RefreshAfterElement(); })
                {
                    name = "element-" + DamageWords.Of(element),
                    text = DamageWords.Name(element) + (isRight ? $"\n<size=75%>Right for {NameWithArticle(enemy)}</size>" : currentSession.Combat.Element == element ? "\n<size=75%>Your element</size>" : ""),
                };
                button.AddToClassList("button");
                button.AddToClassList("element");
                button.EnableInClassList("element--right", isRight);
                button.EnableInClassList("element--mine", currentSession.Combat.Element == element);
                button.style.color = DamageColours.ForWords(element);
                grid.Add(button);
            }
            panel.Add(grid);
            panel.Add(Words(DamageTypePicker.ElementHelp, "elements__help"));
        }

        private string TakeBest(string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon)
        {
            if (currentSession == null) return "";
            var best = dungeon != null ? BestWeapon.For(currentSession, database, style, dungeon) : BestWeapon.For(currentSession, database, style, enemy);
            return best?.Take(currentSession, style) ?? WeaponPlaces.Needed(database, style);
        }

        // Bosses have names of their own: "the Cave Troll", but "Karn, King of Cinders" and "The Blind Maw".
        private static string NameWithArticle(CombatEnemyDefinition enemy) => enemy.IsBoss || enemy.DisplayName.StartsWith("The ", System.StringComparison.Ordinal) || enemy.DisplayName.Contains("'s ")
            ? enemy.DisplayName : "the " + enemy.DisplayName;

        private void RefreshAfterElement()
        {
            combatPanel?.Refresh();
            if (currentSession.Tower.IsRunning) towerView?.Refresh();
        }
    }
}
