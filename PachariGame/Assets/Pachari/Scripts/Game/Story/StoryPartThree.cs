using static Pachari.Game.QuestPart;
using static Pachari.Game.StoryBook;

namespace Pachari.Game
{
    /// <summary>Acts 9 to 12: the king, up to the Hollow Throne.</summary>
    internal static class StoryPartThree
    {
        /// <summary>
        /// The Divine Health Potions Ysolde hands out before the last boss: enough for one run with the worst luck there is, in the armour the
        /// story led to (level 70) and with its weapons, for every style. Nobody else has to brew them at Alchemy 88 (LastBossTests).
        /// </summary>
        public const int LastBossPotions = 310;
        /// <summary>With less Defence the last boss hits through that armour, whatever potions there are.</summary>
        public const int LastBossDefence = 90;

        public static void Add(StoryBook book)
        {
            Act9(book);
            Act10(book);
            Act11(book);
            Act12(book);
        }

        private static void Act9(StoryBook book)
        {
            book.Act(9);
            book.Stop(
                Goods("quest.act9.cold-stove", 55, 0.5, "cooking", new[] { R(20, "superior_health_potion"), R(1, "sapphire_necklace") },
                    Bring(25, "moonpetal_roast"), Bring(30, "uncut_sapphire"), Bring(8, "sapphire_necklace"), Bring(80, "raw_snapper")),
                new QuestDefinition { Id = "quest.act9.rift-watchers", TargetEnemyId = "rift_eye", Goal = 45,
                    GoldReward = QuestPay.FightGold(76, 1.2), XpSkillId = "melee", XpReward = QuestPay.FightXp(76, 1.2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 76, ItemRewards = new[] { R(18, "superior_health_potion") } });
            book.Stop(
                Goods("quest.act9.pell", 58, 0.4, "weaving", new[] { R(20, "superior_health_potion") },
                    Bring(12, "moonweave_cloth_robe"), Bring(12, "bear_leather_body"), Level("alchemy", 60), Bring(8, "bloodstone_sword")),
                new QuestDefinition { Id = "quest.act9.stalkers", TargetEnemyId = "void_stalker", Goal = 45,
                    GoldReward = QuestPay.FightGold(79, 1.2), XpSkillId = "melee", XpReward = QuestPay.FightXp(79, 1.2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 79, ItemRewards = new[] { R(18, "superior_health_potion") } });
            book.Stop(
                Goods("quest.act3.summit-ropes", 60, 1.8, "woodcutting", new[] { R(20, "grand_health_potion") },
                    Bring(2000, "redwood_logs"), Bring(12, "ash_rod"), Bring(25, "eagle_leather_boots"), Bring(150, "eagle_leather")),
                Goods("quest.act4.ridge-packs", 60, 0.8, "herbalism", new[] { R(40, "grand_health_potion") },
                    Bring(1000, "nightshade"), Bring(30, "silverbeet"), Bring(150, "bloodstone"), Bring(80, "raw_sea_bream")));
            book.Stop(
                new QuestDefinition { Id = "quest.act3.above-the-clouds", Parts = new[] { Floor(20) },
                    GoldReward = QuestPay.FightGold(82, 1), XpSkillId = QuestDefinition.AnyStyle, XpReward = QuestPay.FightXp(82, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 82, IsActFinal = true, ActGoldReward = QuestPay.FightGold(82, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(82, .25) });
        }

        private static void Act10(StoryBook book)
        {
            book.Act(10);
            book.Stop(
                Goods("quest.act10.sand-boots", 61, 1, "leatherworking", new[] { R(20, "grand_health_potion") },
                    Bring(15, "stormweave_cloth_hood"), Bring(6, "redwood_rod"), Bring(1000, "lynx_leather"), Level("alchemy", 63)),
                new QuestDefinition { Id = "quest.act10.magus", TargetEnemyId = "veil_magus", Goal = 45,
                    GoldReward = QuestPay.FightGold(83, 1.2), XpSkillId = "melee", XpReward = QuestPay.FightXp(83, 1.2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 83, ItemRewards = new[] { R(18, "grand_health_potion") } });
            book.Stop(
                Goods("quest.act10.wells", 64, 0.3, "cooking", new[] { R(20, "grand_health_potion") },
                    Bring(30, "lynx_supper"), Bring(15, "stormweave_cloth_leggings"), Bring(15, "eagle_leather_chaps"), Bring(100, "grand_health_potion")),
                new QuestDefinition { Id = "quest.act10.night-drakes", TargetEnemyId = "night_drake", Goal = 50,
                    GoldReward = QuestPay.FightGold(85, 1.2), XpSkillId = "melee", XpReward = QuestPay.FightXp(85, 1.2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 85, ItemRewards = new[] { R(18, "grand_health_potion") } });
            book.Stop(
                WasSmaller(100, Goods("quest.act4.deep-ore", 66, 1.8, "mining", new[] { R(100, "coal") },
                    Bring(2000, "cobalt_ore"), Bring(10, "cobalt_boots"), Bring(12, "eagle_leather_body"))),
                Goods("quest.act10.map", 65, 0.3, "weaving", new[] { R(20, "grand_health_potion") },
                    Bring(15, "stormweave_cloth_robe"), Bring(25, "direwolf_supper"), Bring(150, "direwolf_leather"), Bring(100, "foxglove")));
            book.Stop(
                new QuestDefinition { Id = "quest.act10.neferis", TargetEnemyId = "sun_queen", Goal = 1,
                    GoldReward = QuestPay.FightGold(88, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(88, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 88, IsActFinal = true, ActGoldReward = QuestPay.FightGold(88, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(88, .25) });
        }

        private static void Act11(StoryBook book)
        {
            book.Act(11);
            book.Stop(
                Goods("quest.act4.ridge-fires", 70, 0.7, "cooking", new[] { R(20, "grand_health_potion"), ForStyle("cobalt_helmet", "moose_leather_boots", "spidersilk_cloth_shoes") },
                    Bring(25, "wayfarers_stew"), Bring(60, "raw_tuna"), Bring(8, "cobalt_sword"), Level("woodworking", 66)),
                new QuestDefinition { Id = "quest.act11.weavers", TargetEnemyId = "void_weaver", Goal = 45,
                    GoldReward = QuestPay.FightGold(88, 1.2), XpSkillId = "melee", XpReward = QuestPay.FightXp(88, 1.2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 88, ItemRewards = new[] { R(20, "grand_health_potion") } });
            book.Stop(
                Goods("quest.act4.ward-cloth", 72, 1.2, "weaving", new[] { R(20, "royal_health_potion") },
                    Bring(6, "cedar_rod"), Bring(200, "griffin_feather"), Bring(1000, "spidervine"), Level("woodcutting", 74)),
                new QuestDefinition { Id = "quest.act4.cold-stars", TargetEnemyId = "dawn_griffin", Goal = 60,
                    GoldReward = QuestPay.FightGold(90, 1.5), XpSkillId = "melee", XpReward = QuestPay.FightXp(90, 1.5),
                    RequiredSkillId = "combat", RequiredSkillLevel = 90, ItemRewards = new[] { R(10, "divine_health_potion") } });
            book.Stop(
                WasSmaller(30, Goods("quest.act4.ward-bars", 70, 0.6, "smithing", new[] { R(20, "royal_health_potion"), R(1, "emerald_necklace"), ForStyle("cobalt_shield", "moose_leather_body", "spidersilk_cloth_robe") },
                    Bring(10, "emerald_necklace"), Bring(30, "uncut_emerald"), Bring(15, "cedar_bow"), Bring(500, "cedar_logs"))),
                Goods("quest.act11.many-heads", 76, 0.9, "farming", new[] { R(20, "royal_health_potion") },
                    Bring(30, "basilisk_supper"), Bring(30, "emberroot"), Bring(1000, "griffin_leather"), Bring(20, "moose_leather_boots")));
            book.Stop(
                new QuestDefinition { Id = "quest.act3.astral_hydra", TargetEnemyId = "astral_hydra", Goal = 1,
                    GoldReward = QuestPay.FightGold(90, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(90, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 90, IsActFinal = true, ActGoldReward = QuestPay.FightGold(90, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(90, .25) });
        }

        private static void Act12(StoryBook book)
        {
            book.Act(12);
            book.Stop(
                WasSmaller(20, Goods("quest.act4.long-dark", 76, 1.4, "alchemy", new[] { R(10, "divine_health_potion") },
                    Bring(150, "grand_health_potion"), Bring(1000, "voidlotus"), Bring(15, "moose_leather_hood"), Bring(15, "spidersilk_cloth_leggings"))),
                new QuestDefinition { Id = "quest.act12.tyrants", TargetEnemyId = "star_tyrant", Goal = 45,
                    GoldReward = QuestPay.FightGold(92, 1.4), XpSkillId = "melee", XpReward = QuestPay.FightXp(92, 1.4),
                    RequiredSkillId = "combat", RequiredSkillLevel = 92, ItemRewards = new[] { R(10, "divine_health_potion") } });
            book.Stop(
                Goods("quest.act12.ruby-road", 80, 0.3, "leatherworking", new[] { R(10, "divine_health_potion") },
                    Bring(60, "uncut_ruby"), Bring(12, "moose_leather_body"), Bring(30, "wyvern_supper"), Bring(200, "wyvern_leather")),
                new QuestDefinition { Id = "quest.act4.every-weapon", Parts = new[] { Wins(100, "melee", 50), Wins(100, "ranged", 50), Wins(100, "magic", 50), Level("defence", LastBossDefence) },
                    GoldReward = QuestPay.FightGold(80, 1.5), XpSkillId = "defence", XpReward = QuestPay.FightXp(80, 1.5),
                    ItemRewards = new[] { R(10, "divine_health_potion") } });
            book.Stop(
                Goods("quest.act4.last-supper", 85, 1.9, "cooking", new[] { R(LastBossPotions, "divine_health_potion") },
                    Bring(30, "manticore_supper"), Bring(150, "raw_swordfish"), Bring(60, "voidweave_cloth"), Bring(1500, "ironwood_logs")),
                new QuestDefinition { Id = "quest.act4.sentinel-ledger", TargetEnemyId = "star_sentinel", Goal = 80,
                    GoldReward = QuestPay.FightGold(95, 1.5), XpSkillId = "melee", XpReward = QuestPay.FightXp(95, 1.5),
                    RequiredSkillId = "combat", RequiredSkillLevel = 95, ItemRewards = new[] { R(6, "starfall_core") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act4.hollow-throne", TargetEnemyId = "hollow_sovereign", Goal = 1,
                    GoldReward = 250000, XpSkillId = "melee", XpReward = QuestPay.FightXp(95, 2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 95, IsActFinal = true, IsBigEnding = true, ActGoldReward = 150000, ActXpSkillId = "defence", ActXpReward = 3000000, ActItemRewards = new[] { R(1, "sealkeepers_lantern") }, ItemRewards = new[] { R(5, "divine_health_potion") } });
        }
    }
}
