using System.Collections.Generic;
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

        private void ShowLevelUp(string skillId, int level)
        {
            if (lively == null || !rows.TryGetValue(skillId, out var row)) return;
            lively.LevelUp(row.Level, level);
            lively.Glow(row.BarFill?.parent);
        }
    }
}
