using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Where the small touches are used: items that reach the bank, full bars, new levels and the gold (see LivelyTouches).</summary>
    public partial class MainScreenController
    {
        // Quicker actions than this would make their bar blink all the time.
        private const float ShortestGlowingAction = 2f;

        private LivelyTouches lively;
        private CountUp goldCounter;
        private readonly List<string> bankArrivals = new();

        private void SetupLively()
        {
            if (mainScreen == null) return;
            mainScreen.Q("level-burst")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            lively = new LivelyTouches(mainScreen);
            goldCounter = goldBalance == null ? null : new CountUp(goldBalance, gold => goldBalance.text = WalletAmount(gold));
        }

        // Noted when they arrive and popped once the bank has been drawn again, with their picture in place.
        private void NoteBankArrival(string itemId)
        {
            if (bankArrivals.Count < LivelyTouches.MostPulses && GameSettings.ScreenEffects && !bankArrivals.Contains(itemId)) bankArrivals.Add(itemId);
        }

        private void PopBankArrivals()
        {
            if (bankArrivals.Count == 0) return;
            foreach (string itemId in bankArrivals) if (bank?.IconOf(itemId) is { } icon) lively?.Pop(icon);
            bankArrivals.Clear();
        }

        private void GlowActionBar(SkillAction action)
        {
            if (lively == null || action == null || runner == null || runner.CurrentDuration < ShortestGlowingAction) return;
            if (cards.TryGetValue(action, out var card)) lively.Glow(card.BarFill?.parent);
        }

        // A level that opens something says what it is. A click goes there.
        private void TellNewThings(SkillDefinition skill, int oldLevel, int newLevel)
        {
            if (skill == null || currentSession == null) return;
            bool Opened(int level) => level > oldLevel && level <= newLevel;
            var names = new List<string>();
            SearchEntry link = null;
            if (!IsCombatSkill(skill.Id))
                foreach (var action in skill.Actions.Where(a => a != null && Opened(a.RequiredLevel) && !playerSkills.KeepsRecipe(a.Id)).OrderByDescending(a => a.RequiredLevel))
                {
                    string name = action.CatchesFromTool ? action.WaterName : action.Item != null && skill.Id != "hunting" ? action.Item.DisplayName : action.DisplayName;
                    if (names.Contains(name)) continue;
                    names.Add(name);
                    link ??= skill.Id == "fishing" ? null : NextSteps.RecipeLink(action);
                }
            if (skill.Id == "farming")
                names.AddRange(skill.Crops.Where(c => c != null && Opened(c.RequiredLevel)).OrderByDescending(c => c.RequiredLevel).Select(c => c.DisplayName)); // a new plot has its own message
            if (names.Count == 0) return;
            string text = names.Count <= 2 ? string.Join(" and ", names) : $"{names[0]}, {names[1]} and {names.Count - 2} more";
            ShowContentToast(skill.Icon, $"{skill.DisplayName} level {newLevel}", "New: " + text, () => { if (link != null) OpenFound(link); else Select(skill); });
            notifications.AddEvent($"{skill.DisplayName} level {newLevel}. New: {text}", System.DateTime.Now);
        }

        private void ShowLevelUp(string skillId, int level)
        {
            if (lively == null || !rows.TryGetValue(skillId, out var row)) return;
            if (IsCombatSkill(skillId) && PlaceOfClass(skillId) == combatRow && combatRow != null) { lively.LevelUp(combatRow, level); return; } // another page is open
            lively.LevelUp(row.Level, level);
            lively.Glow(row.BarFill?.parent);
        }
    }
}
