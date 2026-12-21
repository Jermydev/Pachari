using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// Act 4, "The Last Light": for fighters of combat level 90 and up, once the Astral Hydra has fallen.
    /// Six contracts that mix fighting with one gathering, one smithing and one potion job, and end in a hard
    /// solo dungeon. Each pays about an hour of fighting in gold (Act 3's last boss pays 165,000).
    /// </summary>
    public static class Act4Quests
    {
        public const string ActTitle = "The Last Light";
        public const string Finale = "quest.act4.hollow-throne";
        /// <summary>The note in the combat records that opens the dungeon; set while the finale is taken or filed.</summary>
        public const string DungeonOpenRecord = "hollow_throne_open";
        public const string LanternId = "sealkeepers_lantern";

        public const string ActEnding = "The Last Light complete! The Hollow Sovereign is gone, the throne is dust, and the stars have started to turn again. " +
            "The Sealkeeper's Lantern is yours to carry. The frontier owes you more than it can pay.";

        // Experience: about 37 minutes of the contract's own work at its hourly rate, measured with the playtest tool at level 90 to 95
        // (fighting 13.8 to 16.6 million combat XP an hour, mining 7.1, smithing 20.2, alchemy 11.4). The finale pays about 47 minutes
        // of fighting to the style used, plus about 24 minutes of Defence XP (7.4 million an hour).
        public const int FinaleDefenceXp = 3000000;

        private static QuestItemReward R(long count, params string[] ids) => new(count, ids);

        public static void Add(List<QuestDefinition> quests, string previousQuestId)
        {
            const string act = ActTitle;
            void Q(string id, string title, string text, QuestObjectiveKind kind, string skill, int goal, int gold, int step,
                string prerequisite, int combatLevel, string needSkill = null, int needLevel = 1, string item = null, string enemy = null,
                bool final = false, QuestItemReward[] rewards = null, int actGold = 0, QuestItemReward[] actItems = null, int xp = 0)
            {
                // A contract needs the named skill at its level; with none named, it needs combat level 90.
                quests.Add(new QuestDefinition(id, title, text, kind, skill, goal, gold, needSkill ?? "melee", xp, 4, act, act, step, prerequisite,
                    needSkill ?? "combat", needSkill == null ? combatLevel : needLevel, item, enemy, final, rewards,
                    actGold, final ? "defence" : null, final ? FinaleDefenceXp : 0, actItems, final ? ActEnding : null));
            }
            Q("quest.act4.cold-stars", "Where the Stars Went Quiet",
                "The five seals are broken, yet the summit is cold and the stars above it have stopped moving. The guild asks you to thin the Dawn Griffins nesting there, so a survey party can reach the ridge. Defeat 60 Dawn Griffins.",
                QuestObjectiveKind.EnemyDefeats, null, 60, 150000, 1, previousQuestId, 90, enemy: "dawn_griffin",
                rewards: new[] { R(10, "divine_health_potion") }, xp: 8600000);
            Q("quest.act4.deep-ore", "Ore from the Deep Vein",
                "The survey party found a ward gate under the ridge, sealed with something older than the seals. The wardens say only aetherite can hold it. Mine 100 aetherite ore. You need Mining level 90.",
                QuestObjectiveKind.ItemProduced, null, 100, 155000, 2, "quest.act4.cold-stars", 90, "mining", 90, item: "aetherite_ore",
                rewards: new[] { R(20, "coal") }, xp: 4400000);
            Q("quest.act4.ward-bars", "Bars for the Ward Gate",
                "Raw ore will not hold a gate. Smelt 30 aetherite bars at the forge so the wardens can rebuild the ward. You need Smithing level 90.",
                QuestObjectiveKind.ItemProduced, null, 30, 160000, 3, "quest.act4.deep-ore", 90, "smithing", 90, item: "aetherite_bar",
                rewards: new[] { R(5, "worldheart_bar") }, xp: 12600000);
            quests[^1].WithOwned();
            Q("quest.act4.sentinel-ledger", "The Sentinels' Ledger",
                "Astral Sentinels have begun to walk the ridge at night, guarding something that is not theirs. The wardens need them gone before the gate is opened. Defeat 80 Astral Sentinels at Starfall Summit.",
                QuestObjectiveKind.EnemyDefeats, null, 80, 165000, 4, "quest.act4.ward-bars", 92, enemy: "star_sentinel",
                rewards: new[] { R(6, "starfall_core") }, xp: 10400000);
            Q("quest.act4.long-dark", "Oil for the Long Dark",
                "Whatever waits behind the gate drinks the strength of those who go in. The wardens want every fighter carrying the best healing there is. Brew 20 divine health potions. You need Alchemy level 88 and Herbalism level 90, for the embervine.",
                QuestObjectiveKind.ItemProduced, null, 20, 170000, 5, "quest.act4.sentinel-ledger", 92, "alchemy", 88, item: "divine_health_potion",
                rewards: new[] { R(10, "divine_health_potion") }, xp: 7100000);
            quests[^1].WithAlsoSkill("herbalism", 90).WithOwned();
            Q(Finale, "The Hollow Throne",
                "The gate is open. Beyond it is a throne built from the light the seals once held, and something sits on it that wears a crown of your fallen bosses. Enter The Hollow Throne alone and defeat The Hollow Sovereign. Bring level 95 gear and your best potions, because this fight is hard.",
                QuestObjectiveKind.EnemyDefeats, null, 1, 250000, 6, "quest.act4.long-dark", 95, enemy: "hollow_sovereign", final: true,
                rewards: new[] { R(5, "divine_health_potion") }, actGold: 150000, actItems: new[] { R(1, "sealkeepers_lantern") }, xp: 13000000);
        }
    }
}
