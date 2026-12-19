namespace Pachari.UI
{
    public partial class MainScreenController
    {
        private void BindCompanionsAndAchievements(Pachari.Game.GameSession session) { }
        private void UnbindCompanionsAndAchievements() { }
        private void DrawCompanions() { questList.Add(new UnityEngine.UIElements.Label("Companions are coming.")); }
        private void DrawAchievements() { questList.Add(new UnityEngine.UIElements.Label("Achievements are coming.")); }
    }
}
