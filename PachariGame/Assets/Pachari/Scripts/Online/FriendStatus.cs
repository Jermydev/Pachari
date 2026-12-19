using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Localization;

namespace Pachari.Online
{
    /// <summary>
    /// The line friends see under the player's name on Steam: the skill, the fight or the raid, and how many friends are
    /// along. The wording lives on the Steamworks page (docs/steam_rich_presence.txt, written from Texts below), so
    /// every friend reads it in their own language. No names of players are sent.
    /// </summary>
    public sealed class FriendStatus
    {
        public const float LookEverySeconds = 5f;

        /// <summary>
        /// Every text, in English. %name% is filled in by the game; "{#Skill_%skill%}" is the skill's name from the same list.
        /// _Friend and _Friends: with one and with more friends.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> Texts = BuildTexts();

        private static Dictionary<string, string> BuildTexts()
        {
            var texts = new Dictionary<string, string> { ["#Title"] = "At the title screen" };
            void Add(string name, string alone, string together)
            {
                texts["#" + name] = alone;
                texts[$"#{name}_Friend"] = together + " with 1 friend";
                texts[$"#{name}_Friends"] = together + " with %friends% friends";
            }
            Add("Idle", "Taking a break", "Sitting in camp");
            Add("Skill", "{#Skill_%skill%}, level %level%", "{#Skill_%skill%}, level %level%, in camp");
            Add("Fight", "Fighting: %enemy%", "Fighting: %enemy%, in camp");
            Add("Dungeon", "Dungeon: %place%, wave %wave% of %waves%", "Dungeon: %place%, wave %wave% of %waves%, in camp");
            Add("Raid", "Raid: %boss%", "Raid: %boss%,");
            Add("GroupDungeon", "Dungeon: %place%", "Dungeon: %place%,");
            Add("Tower", "Endless Tower, floor %floor%", "Endless Tower, floor %floor%, in camp");
            foreach (var row in PachariLocalizationContent.Rows)
                if (row.Key.StartsWith("skill.", StringComparison.Ordinal)) texts["#Skill_" + row.Key.Substring(6)] = row.Values[0];
            return texts;
        }

        private IPlatformService platform = new NoPlatform();
        private string shown;
        private float untilLook;

        public void Bind(IPlatformService service)
        {
            platform = service ?? new NoPlatform();
            shown = null;
            untilLook = 0;
        }

        /// <param name="friendsInCamp">Other players in the camp lobby right now.</param>
        public void Tick(GameSession session, int friendsInCamp, float deltaSeconds)
        {
            if ((untilLook -= deltaSeconds) > 0) return;
            untilLook = LookEverySeconds;
            if (!platform.IsReady) { shown = null; return; }
            if (!GameSettings.FriendStatus)
            {
                if (shown != "") platform.ClearStatus();
                shown = "";
                return;
            }
            var (text, values) = Describe(session, friendsInCamp);
            string now = text + "|" + string.Join("|", values.Select(v => v.Key + "=" + v.Value));
            if (now == shown) return;
            shown = now;
            platform.ShowStatus(text, values);
        }

        /// <summary>Looks again on the next frame (the switch in Settings was used).</summary>
        public void LookNow() => untilLook = 0;

        /// <summary>What the player is doing: the name of one of the Texts and the values it needs.</summary>
        public static (string text, IReadOnlyDictionary<string, string> values) Describe(GameSession session, int friendsInCamp)
        {
            var values = new Dictionary<string, string>();
            if (session == null) return ("#Title", values);
            int friends = Math.Max(0, friendsInCamp);
            string text;
            if (session.Raids.Fighter is { } raid)
            {
                text = raid.Boss.IsDungeon ? "#GroupDungeon" : "#Raid";
                values[raid.Boss.IsDungeon ? "place" : "boss"] = raid.Boss.Name;
                friends = Math.Max(0, session.Raids.Board.fight.fighters.Count - 1); // those who came along, not all in camp
            }
            else if (session.Tower.IsRunning)
            {
                text = "#Tower";
                values["floor"] = Math.Max(1, session.Tower.Floor?.Number ?? 1).ToString();
            }
            else if (session.Combat.IsActive && session.Combat.DungeonWaveCount > 0)
            {
                text = "#Dungeon";
                values["place"] = session.Combat.ActiveLocationName;
                values["wave"] = session.Combat.DungeonWave.ToString();
                values["waves"] = session.Combat.DungeonWaveCount.ToString();
            }
            else if (session.Combat.IsActive && session.Combat.CurrentEnemy != null)
            {
                text = "#Fight";
                values["enemy"] = session.Combat.CurrentEnemy.DisplayName;
            }
            else if (session.ActiveSkillId is { Length: > 0 } skill && Texts.ContainsKey("#Skill_" + skill))
            {
                text = "#Skill";
                values["skill"] = skill;
                values["level"] = session.Skills.GetLevel(skill).ToString();
            }
            else text = "#Idle";
            if (friends == 1) text += "_Friend";
            else if (friends > 1) { text += "_Friends"; values["friends"] = friends.ToString(); }
            return (text, values);
        }

        /// <summary>The line as a friend reads it (for tests and for showing the player what is sent).</summary>
        public static string InWords(string text, IReadOnlyDictionary<string, string> values)
        {
            string line = Texts[text];
            foreach (var pair in values) line = line.Replace($"%{pair.Key}%", pair.Value);
            for (int at; (at = line.IndexOf("{#", StringComparison.Ordinal)) >= 0;)
            {
                int end = line.IndexOf('}', at);
                line = line.Substring(0, at) + Texts[line.Substring(at + 1, end - at - 1)] + line.Substring(end + 1);
            }
            return line;
        }
    }
}
