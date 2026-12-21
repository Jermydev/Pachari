using static Pachari.Game.QuestPart;
using static Pachari.Game.StoryBook;

namespace Pachari.Game
{
    /// <summary>
    /// Act 4, "The Last Light": for fighters of combat level 90 and up, once the Astral Hydra has fallen. Its goods rise from level 68
    /// to 90, and it ends in a hard solo dungeon.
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

        /// <summary>Defence XP on top of the two hours the finale pays to the style used.</summary>
        public const int FinaleDefenceXp = 3000000;

        internal static void Add(StoryBook book)
        {
            book.Act(4, ActTitle);
            book.Stop(
                Fight("quest.act4.cold-stars", "Where the Stars Went Quiet",
                    "The five seals are broken, yet the summit is cold and the stars above it have stopped moving. The guild asks you to thin the Dawn Griffins nesting there, so a survey party can reach the ridge. Defeat 60 Dawn Griffins.",
                    "dawn_griffin", 60, 90, 1.5, R(10, "divine_health_potion")),
                Goods("quest.act4.ridge-packs", "Packs for the Ridge", // boots .5, cloth .67, bows .75, emberroot: a day on the plots
                    "The survey party goes where nothing grows and nothing burns. Pack for them: moose boots, spidersilk for the tents, cedar bows, and emberroot, which stays warm in the hand for days.",
                    70, 2.5, "leatherworking", new[] { R(20, "royal_health_potion") },
                    Bring(150, "moose_leather_boots"), Bring(200, "spidersilk_cloth"), Bring(60, "cedar_bow"), Bring(40, "emberroot")),
                Goods("quest.act4.ridge-fires", "Fires on the Summit", // stew .65, necklaces .33, logs 1.25
                    "A fire on every rock, so that nobody up there is ever out of sight of one. Bring cedar to burn, stew to hang over it, and emeralds: the wardens say cold light fears a green stone.",
                    70, 2.3, "woodcutting", new[] { R(20, "royal_health_potion") },
                    Bring(1500, "cedar_logs"), Bring(80, "wayfarers_stew"), Bring(40, "emerald_necklace")));
            book.Stop(
                WasSmaller(100, Goods("quest.act4.deep-ore", "Ore from the Deep Vein",
                    "The survey party found a ward gate under the ridge, sealed with something older than the seals. The wardens say only aetherite can hold it. Bring 1,200 aetherite ore. You need Mining level 90.",
                    90, 1.5, "mining", new[] { R(100, "coal") }, Bring(1200, "aetherite_ore"))),
                Goods("quest.act4.ward-cloth", "Threads for the Ward", // cloth .83, hides .83, rubies .33
                    "A ward is woven before it is forged. The wardens want voidweave that swallows light, griffin hide to bind it, and rubies to mark where the light used to be.",
                    77, 2.2, "weaving", new[] { R(20, "royal_health_potion") },
                    Bring(250, "voidweave_cloth"), Bring(1000, "griffin_leather"), Bring(40, "ruby_necklace")));
            book.Stop(
                WasSmaller(30, Goods("quest.act4.ward-bars", "Bars for the Ward Gate",
                    "Raw ore will not hold a gate. Bring 150 aetherite bars so the wardens can rebuild the ward. You need Smithing level 90.",
                    90, 1, "smithing", new[] { R(20, "worldheart_bar") }, Bring(150, "aetherite_bar"))),
                Fight("quest.act4.sentinel-ledger", "The Sentinels' Ledger",
                    "Astral Sentinels have begun to walk the ridge at night, guarding something that is not theirs. The wardens need them gone before the gate is opened. Defeat 80 Astral Sentinels at Starfall Summit.",
                    "star_sentinel", 80, 95, 1.5, R(6, "starfall_core")),
                new QuestDefinition { Id = "quest.act4.every-weapon", Title = "Every Weapon You Own",
                    Description = "Nobody knows what the thing behind the gate is weak to, so the wardens want to see you win with everything. Enemies below level 50 do not count.",
                    Parts = new[] { Wins(150, "melee", 50), Wins(150, "ranged", 50), Wins(150, "magic", 50), Level("defence", 85) },
                    GoldReward = QuestPay.FightGold(80, 1.5), XpSkillId = "defence", XpReward = QuestPay.FightXp(85, 1), ItemRewards = new[] { R(20, "divine_health_potion") } });
            book.Stop(
                WasSmaller(20, Goods("quest.act4.long-dark", "Oil for the Long Dark",
                    "Whatever waits behind the gate drinks the strength of those who go in. The wardens want every fighter carrying the best healing there is. Bring 200 divine health potions. You need Alchemy level 88 and Herbalism level 90, for the embervine.",
                    89, 1, "alchemy", new[] { R(10, "starfall_core") }, Bring(200, "divine_health_potion"))),
                Goods("quest.act4.last-supper", "The Last Supper on the Ridge", // suppers .5, swordfish .4, melons: two days on the plots
                    "Tomorrow the gate opens, and some at this table may not come back. Tonight they eat well. Bring basilisk and swordfish, and frostmelons for everyone who wants to laugh once more.",
                    80, 2, "cooking", new[] { R(20, "divine_health_potion") },
                    Bring(200, "basilisk_supper"), Bring(150, "raw_swordfish"), Bring(50, "frostmelon")));
            var last = Fight(Finale, "The Hollow Throne",
                "The gate is open. Beyond it is a throne built from the light the seals once held, and something sits on it that wears a crown of your fallen bosses. Enter The Hollow Throne alone and defeat The Hollow Sovereign. Bring level 95 gear and your best potions, because this fight is hard.",
                "hollow_sovereign", 1, 95, 2, R(5, "divine_health_potion"));
            last.IsActFinal = true;
            last.GoldReward = 250000;
            last.ActGoldReward = 150000;
            last.ActXpSkillId = "defence";
            last.ActXpReward = FinaleDefenceXp;
            last.ActItemRewards = new[] { R(1, LanternId) };
            last.ActEnding = ActEnding;
            book.Stop(last);
        }

        private static QuestDefinition Fight(string id, string title, string text, string enemy, int wins, int level, double hours, QuestItemReward reward) => new()
        {
            Id = id, Title = title, Description = text, TargetEnemyId = enemy, Goal = wins, RequiredSkillId = "combat", RequiredSkillLevel = level,
            GoldReward = QuestPay.FightGold(level, hours), XpSkillId = "melee", XpReward = QuestPay.FightXp(level, hours), ItemRewards = new[] { reward },
        };

        // It asked for this many before: what was done then counts as the same share now.
        private static QuestDefinition WasSmaller(int oldGoal, QuestDefinition quest) { quest.OldGoal = oldGoal; return quest; }
    }
}
