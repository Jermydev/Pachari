using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The bar at the bottom always says what the character is doing: the running work, the fight, or that nothing runs and
    /// how to start something. It keeps one height, so nothing on the page moves when work starts or stops.
    /// </summary>
    public partial class MainScreenController
    {
        private const float NowLookSeconds = .25f;
        private const int OneThingNotices = 3; // how often "Mining stopped" is told before the player knows it

        private Label nowText;
        private Button nowGo;
        private float nowNextLook;
        private bool nowWorkWaits;
        private string nowWork = "", nowWhy = "", nowGoTo = "";

        private void SetupNowBar()
        {
            if (resourceChangeBar == null) return;
            nowText?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            nowGo?.RemoveFromHierarchy();
            nowText = Words("", "now-bar__text");
            resourceChangeBar.Insert(0, nowText);
            SetupNowPet();
            nowGo = new Button(() => { if (database?.Get(nowGoTo) is { } skill) Select(skill); }) { name = "now-go" };
            nowGo.AddToClassList("button");
            nowGo.AddToClassList("now-bar__go");
            resourceChangeBar.Add(nowGo);
        }

        // Called from Update.
        private void TickNowBar()
        {
            if (nowText == null || currentSession == null || Time.unscaledTime < nowNextLook) return;
            nowNextLook = Time.unscaledTime + NowLookSeconds;
            TellSwitch();
            RefreshNowBar();
            RefreshStopAfter();
        }

        private void RefreshNowBar()
        {
            if (nowText == null || currentSession == null) return;
            var action = runner?.Current;
            string text = "", go = "";
            bool losing = false;
            if (currentSession.Raids.IsFighting) text = "Fighting with your party";
            else if (currentSession.Tower.IsRunning) text = "Climbing the Endless Tower";
            else if (combat != null && (combat.IsActive || combat.IsDead))
            {
                string place = string.IsNullOrEmpty(combat.ActiveLocationName) ? "" : " in " + combat.ActiveLocationName;
                var (outlook, isLosing) = NowOutlook();
                text = combat.IsDead ? "You fell in the fight" : $"Fighting {ItemCatalog.InText(combatPanel?.EnemyShownName ?? combat.EnemyName)}{place}" + (outlook.Length > 0 ? $"  ·  {outlook}" : "");
                go = combat.ActiveSkillId;
                losing = isLosing;
            }
            else if (action?.Skill != null)
            {
                if (!IsShown(resourceChangeRow)) text = $"{action.Skill.DisplayName}  ·  {action.DisplayName}";
                go = action.Skill.Id;
            }
            else
            {
                text = (nowWhy.Length > 0 ? nowWhy + ". " : "Nothing is running. ") + HowToStart();
            }
            if (IsForecastShown) { text = ""; go = ""; } // the page of the running skill shows its numbers here
            if (selected != null && selected.Id == go) go = "";
            if (nowText.text != text) nowText.text = text;
            SetDisplay(nowText, text.Length > 0);
            nowText.EnableInClassList("now-bar__text--idle", action == null && go.Length == 0 && combat?.IsActive != true);
            nowText.EnableInClassList("now-bar__text--losing", losing);
            bool waits = currentSession.Raids.IsFighting || currentSession.Tower.IsRunning;
            if (waits != nowWorkWaits) { nowWorkWaits = waits; RefreshBottomBarVisibility(); }
            RefreshNowPet();
            nowGoTo = go;
            SetDisplay(nowGo, go.Length > 0);
            if (go.Length > 0) nowGo.text = IsCombatSkill(go) ? "Go to the fight" : $"Go to {database.Get(go)?.DisplayName}";
            ShareBar();
        }

        private (string line, bool isLosing) nowOutlook = ("", false);
        private (CombatManager, CombatEnemyDefinition, DungeonDefinition, string) nowOutlookOf;

        // What the fight brings. After new gear or a new level in the middle of it that takes a moment: what stood here stays until then.
        private (string line, bool isLosing) NowOutlook()
        {
            if (combat.IsDead) return ("", FightOutlook.IsLosing(combat, database));
            var fight = (combat, combat.CurrentEnemy, combat.ActiveDungeon, combat.ActiveSkillId);
            if (!Application.isPlaying || !fight.Equals(nowOutlookOf)) nowOutlook = (FightOutlook.Line(combat, database, FormatForecastRate), FightOutlook.IsLosing(combat, database));
            else if (FightOutlook.LineSoon(combat, database, FormatForecastRate, out var told)) nowOutlook = told;
            else nowNextLook = 0; // asks again with the next picture
            nowOutlookOf = fight;
            return nowOutlook;
        }

        // The next click, for the page that is open.
        private string HowToStart()
        {
            if (selected == null) return phoneLayout ? "Pick a skill on the left to start." : "Pick a skill on the left, or Combat above, to start.";
            if (IsCombatSkill(selected.Id)) return IsClassPageShown ? "Choose your class." : combatPanel?.NextClick ?? "";
            if (IsAlchemyShown) return "Pick a recipe, then fill a cauldron or brew by hand.";
            if (IsCraftingSkill(selected)) return "Pick a recipe, then press Make.";
            if (selected.Id == "fishing") return RodToMake() != null ? "Make a fishing rod first." : "Pick a water, then press Start fishing.";
            return selected.Id == "farming" ? "Crops grow by themselves once you plant them." : "Click what you want to gather to start.";
        }

        // A new player may not know that starting one thing stops the other: the first few times it is said.
        private void TellSwitch()
        {
            string work = runner?.Current?.Skill?.Id ?? (combat != null && combat.IsActive ? combat.ActiveSkillId : "");
            if (work == nowWork) return;
            string before = nowWork;
            nowWork = work;
            if (work.Length > 0) CloseGoalDone();
            if (work.Length == 0 || before.Length == 0) { if (work.Length > 0) nowWhy = ""; return; }
            nowWhy = "";
            if (Enumerable.Range(1, OneThingNotices).FirstOrDefault(n => !HelpSeen.Has("one-thing-" + n)) is not (> 0 and var time)) return;
            HelpSeen.Add("one-thing-" + time);
            ShowNotice($"{(IsCombatSkill(before) ? "Your fight" : database.Get(before)?.DisplayName)} stopped. You can do one thing at a time.", listed: false);
        }

        /// <summary>Why the work stopped, for the bar: it stays there after the short notice is gone.</summary>
        private void StoppedBecause(string why)
        {
            nowWhy = why;
            ShowNotice(why);
            DeskSay(Desk.DeskNews.WorkStopped, why);
        }
    }
}
