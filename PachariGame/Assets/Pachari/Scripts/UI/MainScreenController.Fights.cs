using Pachari.Game;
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
            var help = RecordButton(header, "?", () => { CloseFightWindow(); ShowHelp(helpPage); });
            help.AddToClassList("help-mark");
            help.tooltip = "What can I do here?";
            RecordButton(header, "Close", CloseFightWindow).name = name + "-close";
            shade.Focus();
            return panel;
        }

        private void SetupFights(VisualElement root)
        {
            SetupContracts(root);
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
            combatPanel.PotionsWanted -= OpenPotionShop; combatPanel.PotionsWanted += OpenPotionShop;
            combatPanel.DungeonSceneChanged -= OnDungeonSceneChanged; combatPanel.DungeonSceneChanged += OnDungeonSceneChanged;
        }

        private void UnbindFights()
        {
            UnbindGolden();
            UnbindContracts();
            UnbindJournal();
            CloseFightWindow();
        }
    }
}
