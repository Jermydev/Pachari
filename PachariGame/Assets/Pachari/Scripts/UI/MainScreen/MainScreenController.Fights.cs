using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The window the new parts of fighting share: special attacks and contracts each draw their own page in it.</summary>
    public partial class MainScreenController
    {
        private VisualElement fightWindow;
        private bool IsFightWindowOpen => fightWindow != null;

        private void CloseFightWindow()
        {
            fightWindow?.RemoveFromHierarchy();
            fightWindow = null;
        }

        /// <summary>Opens an empty window with a title and a Close button; what comes next is added to the panel.</summary>
        private VisualElement OpenFightWindow(string name, string title, string helpPage)
        {
            CloseFightWindow();
            HideEquipmentTooltip();
            var shade = fightWindow = RecordElement(uiRoot, new VisualElement { name = name, focusable = true }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseFightWindow(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("fights-window");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, title, "title");
            header.Add(HelpMark(helpPage, CloseFightWindow));
            RecordButton(header, "Close", CloseFightWindow).name = name + "-close";
            shade.Focus();
            return panel;
        }

        private void SetupFights(VisualElement root)
        {
            if (raidView != null) raidView.SpecialsWanted += () => ShowSpecials(currentSession?.Raids.Style, true);
            if (towerView != null) towerView.SpecialsWanted += () => ShowSpecials(currentSession?.Tower.Style, true);
        }

        private void BindFights(GameSession session)
        {
            BindGolden(session);
            BindContracts(session);
            BindJournal(session);
            if (combatPanel == null) return;
            combatPanel.SpecialsWanted -= ShowSpecials; combatPanel.SpecialsWanted += ShowSpecials;
            combatPanel.TakeBest = TakeBest;
            combatPanel.Settled = part => lively?.Pop(part);
            combatPanel.PotionsWanted -= OpenPotionShop; combatPanel.PotionsWanted += OpenPotionShop;
            combatPanel.DungeonEntered -= TakeStrongPotions; combatPanel.DungeonEntered += TakeStrongPotions;
            combatPanel.DungeonSceneChanged -= OnDungeonSceneChanged; combatPanel.DungeonSceneChanged += OnDungeonSceneChanged;
            combatPanel.TowerWanted -= ShowTower; combatPanel.TowerWanted += ShowTower;
            combatPanel.RaidsWanted -= OpenRaids; combatPanel.RaidsWanted += OpenRaids;
            (combatPanel.TowerNow, combatPanel.RaidsNow) = (TowerNow, RaidsNow);
        }

        // "Take my best" on the card of an enemy or a dungeon.
        private string TakeBest(string style, CombatEnemyDefinition enemy, DungeonDefinition dungeon)
        {
            if (currentSession == null) return "";
            var best = dungeon != null ? BestWeapon.For(currentSession, database, style, dungeon) : BestWeapon.For(currentSession, database, style, enemy);
            return best?.Take(currentSession, style) ?? WeaponPlaces.Needed(database, style);
        }

        private void OpenRaids() => OpenParty(false);

        // Under the picture of the tower and of the raids on the Combat page.
        private (string text, bool isReady) TowerNow() => currentSession?.Tower is not { } tower ? ("", false)
            : tower.IsRunning ? ($"You are on floor {tower.Floor.Number}", true)
            : tower.BestLevel < TowerCatalog.MinimumLevel ? ($"Needs level {TowerCatalog.MinimumLevel}", false)
            : (tower.BestFloor > 0 ? $"Ready  ·  best floor {tower.BestFloor}" : "Ready", true);

        private (string text, bool isReady) RaidsNow() => currentSession?.Raids is not { } raids ? ("", false)
            : raids.IsFighting ? ("You are in a raid", true)
            : !raids.InCamp || raids.PlayersInCamp < 2 ? ("Needs at least one friend", false)
            : raids.IsOpen ? ("Ready", true) : ("Open on Saturday and Sunday", false);

        private void UnbindFights()
        {
            UnbindGolden();
            UnbindContracts();
            UnbindJournal();
            CloseFightWindow();
        }
    }
}
