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

        // The messages of each skill's last level and the level they began at. While they are on the screen the next level goes on with them.
        private readonly Dictionary<string, (List<VisualElement> toasts, int from)> levelNotes = new();

        // A level that opens something says what it is, in one or two messages of one short line (see NewThings). A click goes there. Only while the
        // game is played: what happened in the time away is told by the summary, before this page hears of levels.
        private void TellNewThings(SkillDefinition skill, int oldLevel, int newLevel)
        {
            if (skill == null || currentSession == null) return;
            var found = NewThings.At(currentSession, database, skill, oldLevel, newLevel);
            if (!found.Any) return;
            string title = $"{skill.DisplayName} level {newLevel}";
            notifications.AddEvent($"{title}. {found.Text}", System.DateTime.Now);
            // The first levels take seconds: one message for a skill at a time, and it tells everything since the one before it came.
            if (levelNotes.TryGetValue(skill.Id, out var last) && last.toasts.Any(toast => toast.parent != null || heldNews.Contains(toast)))
            {
                oldLevel = System.Math.Min(oldLevel, last.from);
                found = NewThings.At(currentSession, database, skill, oldLevel, newLevel);
                foreach (var toast in last.toasts)
                {
                    heldNews.Remove(toast);
                    toast.RemoveFromHierarchy();
                }
            }
            var link = found.Link;
            levelNotes[skill.Id] = (found.Lines.Select(line => ShowContentToast(skill.Icon, title, line, () => { if (link != null) OpenFound(link); else Select(skill); }))
                .Where(toast => toast != null).ToList(), oldLevel);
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
