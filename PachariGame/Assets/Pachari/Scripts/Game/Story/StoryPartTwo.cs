using static Pachari.Game.QuestPart;
using static Pachari.Game.StoryBook;

namespace Pachari.Game
{
    /// <summary>Acts 5 to 8: the sky goes dark, up to Veyra and to what she was hiding.</summary>
    internal static class StoryPartTwo
    {
        public static void Add(StoryBook book)
        {
            Act5(book);
            Act6(book);
            Act7(book);
            Act8(book);
        }

        private static void Act5(StoryBook book)
        {
            book.Act(5);
            book.Stop(
                Goods("quest.act3.water-through-fire", 32, 0.6, "smithing", new[] { Brew(20, "large_health_potion") },
                    Bring(10, "steel_chestplate"), Bring(10, "stoneskin_draught"), Bring(20, "goose_supper"), Bring(60, "quartz")),
                new QuestDefinition { Id = "quest.act3.reef-watch", TargetEnemyId = "bell_crab", Goal = 30,
                    GoldReward = QuestPay.FightGold(46, .8), XpSkillId = "melee", XpReward = QuestPay.FightXp(46, .8),
                    RequiredSkillId = "combat", RequiredSkillLevel = 46, OldGoal = 35, ItemRewards = new[] { R(10, "medium_health_potion") } });
            book.Stop(
                Goods("quest.act5.long-weave", 35, 1.2, "weaving", new[] { Brew(20, "large_health_potion") },
                    Bring(20, "silk_cloth_leggings"), Bring(20, "deer_leather_chaps"), Bring(1000, "boar_leather"), Level("mining", 30).AddedIn(7)),
                Goods("quest.act5.cold-ford", 35, 0.5, "alchemy", new[] { Brew(20, "greater_health_potion") },
                    Bring(100, "large_health_potion"), Bring(250, "rosemary"), Level("woodcutting", 32).AddedIn(7), Level("farming", 28).AddedIn(7)),
                new QuestDefinition { Id = "quest.act5.black-riders", TargetEnemyId = "tide_serpent", Goal = 35,
                    GoldReward = QuestPay.FightGold(49, .9), XpSkillId = "melee", XpReward = QuestPay.FightXp(49, .9),
                    RequiredSkillId = "combat", RequiredSkillLevel = 49, ItemRewards = new[] { R(5, "large_health_potion") } });
            book.Stop(
                Goods("quest.act3.springs-and-oil", 36, 0.4, "smithing", new[] { Brew(20, "greater_health_potion") },
                    Bring(80, "silver_bar"), Bring(8, "silver_helmet"), Bring(100, "silver_ore"), Level("mining", 38).AddedIn(7)),
                Goods("quest.act5.short-days", 35, 0.9, "woodcutting", new[] { R(40, "maple_logs") },
                    Bring(1000, "yew_logs"), Bring(25, "boar_supper"), Bring(30, "corn"), Bring(10, "plant_food")));
            book.Stop(
                new QuestDefinition { Id = "quest.act3.clock_king", TargetEnemyId = "clock_king", Goal = 3,
                    GoldReward = QuestPay.FightGold(52, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(52, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 52, OldGoal = 10, IsActFinal = true, ActGoldReward = QuestPay.FightGold(52, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(52, .25) });
        }

        private static void Act6(StoryBook book)
        {
            book.Act(6);
            book.Stop(
                Goods("quest.act3.hollow-lanterns", 39, 0.4, "weaving", new[] { Brew(20, "greater_health_potion") },
                    Bring(60, "frostlace_cloth"), Bring(6, "silver_chestplate"), Bring(20, "fox_supper"), Bring(100, "frostlace")),
                new QuestDefinition { Id = "quest.act6.thorns", TargetEnemyId = "thorn_treant", Goal = 40,
                    GoldReward = QuestPay.FightGold(54, .9), XpSkillId = "melee", XpReward = QuestPay.FightXp(54, .9),
                    RequiredSkillId = "combat", RequiredSkillLevel = 54, ItemRewards = new[] { R(10, "large_health_potion") } });
            book.Stop(
                Goods("quest.act6.goblin-guests", 40, 0.7, "cooking", new[] { Brew(20, "greater_health_potion") },
                    Bring(30, "fletchers_pasty"), Bring(80, "raw_pike"), Bring(40, "fox_leather_boots"), Bring(6, "maple_rod")),
                new QuestDefinition { Id = "quest.act6.black-line", TargetEnemyId = "briar_ranger", Goal = 40,
                    GoldReward = QuestPay.FightGold(57, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(57, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 57, ItemRewards = new[] { R(10, "large_health_potion") } });
            book.Stop(
                Goods("quest.act3.winter-store", 42, 1.4, "woodcutting", new[] { Brew(20, "greater_health_potion") },
                    Bring(1500, "maple_logs"), Bring(60, "obsidian_bar"), Level("smithing", 47).AddedIn(7)),
                Goods("quest.act6.light-in-jars", 42, 0.9, "alchemy", new[] { Brew(20, "greater_health_potion") },
                    Bring(1000, "lavender"), Bring(15, "frostlace_cloth_hood"), Bring(50, "greater_health_potion"), Level("herbalism", 46).AddedIn(7), Level("runecarving", 27).AddedIn(11)),
                new QuestDefinition { Id = "quest.act6.moonlit-herd", TargetEnemyId = "moon_stag", Goal = 30,
                    GoldReward = QuestPay.FightGold(58, .8), XpSkillId = "melee", XpReward = QuestPay.FightXp(58, .8),
                    RequiredSkillId = "combat", RequiredSkillLevel = 58, ItemRewards = new[] { R(10, "greater_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act3.antler_saint", TargetEnemyId = "antler_saint", Goal = 1,
                    GoldReward = QuestPay.FightGold(60, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(60, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 60, IsActFinal = true, ActGoldReward = QuestPay.FightGold(60, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(60, .25) });
        }

        private static void Act7(StoryBook book)
        {
            book.Act(7);
            book.Stop(
                Goods("quest.act3.lowland-winter", 44, 0.4, "leatherworking", new[] { Brew(25, "greater_health_potion") },
                    Bring(15, "fox_leather_body"), Bring(15, "frostlace_cloth_leggings"), Bring(25, "hawk_supper"), Bring(150, "hawk_leather")),
                new QuestDefinition { Id = "quest.act7.black-glass", TargetEnemyId = "obsidian_golem", Goal = 40,
                    GoldReward = QuestPay.FightGold(62, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(62, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 62, ItemRewards = new[] { R(10, "large_health_potion") } });
            book.Stop(
                Goods("quest.act7.ash-road", 45, 1.4, "woodcutting", new[] { Brew(25, "greater_health_potion") },
                    Bring(1500, "ash_logs"), Bring(10, "obsidian_shield"), Bring(150, "owl_leather"), Bring(100, "obsidian"), Level("runecarving", 34).AddedIn(11)),
                Goods("quest.act7.fever", 47, 0.5, "alchemy", new[] { Brew(25, "superior_health_potion") },
                    Bring(10, "hunters_draught"), Bring(60, "moonweave_cloth"), Bring(25, "smoked_fillet_platter"), Bring(80, "raw_taimen")));
            book.Stop(
                Goods("quest.act7.last-camp", 50, 1.5, "cooking", new[] { Brew(25, "superior_health_potion") },
                    Bring(25, "bear_supper"), Bring(200, "bear_leather"), Bring(6, "briar_rod"), Bring(1500, "moonreed"), Level("runecarving", 40).AddedIn(11)), // the Maple Staff, before the Winter King
                new QuestDefinition { Id = "quest.act7.gargoyles", TargetEnemyId = "basalt_gargoyle", Goal = 40,
                    GoldReward = QuestPay.FightGold(65, 1.1), XpSkillId = "melee", XpReward = QuestPay.FightXp(65, 1.1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 65, ItemRewards = new[] { R(10, "greater_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act3.winter_king", TargetEnemyId = "winter_king", Goal = 3,
                    GoldReward = QuestPay.FightGold(67, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(67, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 67, OldGoal = 15, IsActFinal = true, ActGoldReward = QuestPay.FightGold(67, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(67, .25) });
        }

        private static void Act8(StoryBook book)
        {
            book.Act(8);
            book.Stop(
                Goods("quest.act8.marching-supper", 53, 0.3, "cooking", new[] { Brew(25, "superior_health_potion") },
                    Bring(30, "elk_supper"), Bring(30, "pumpkin"), Bring(100, "superior_health_potion"), Bring(40, "uncut_topaz")),
                new QuestDefinition { Id = "quest.act8.blackguards", TargetEnemyId = "blackguard", Goal = 45,
                    GoldReward = QuestPay.FightGold(69, 1.1), XpSkillId = "melee", XpReward = QuestPay.FightXp(69, 1.1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 69, ItemRewards = new[] { R(10, "greater_health_potion") } });
            book.Stop(
                Goods("quest.act3.eclipse-glass", 53, 1.5, "mining", new[] { Brew(25, "superior_health_potion") },
                    Bring(1500, "obsidian"), Bring(60, "stormweave_cloth"), Bring(25, "bear_leather_hood"), Bring(20, "ash_bow")),
                new QuestDefinition { Id = "quest.act3.three-weapons", Parts = new[] { Wins(50, "melee", 25), Wins(50, "ranged", 25), Wins(50, "magic", 25), Level("defence", 50) },
                    GoldReward = QuestPay.FightGold(50, 1), XpSkillId = "defence", XpReward = QuestPay.FightXp(50, 1),
                    ItemRewards = new[] { R(10, "greater_health_potion") } });
            book.Stop(
                Goods("quest.act8.light-for-the-lost", 54, 1.9, "herbalism", new[] { Brew(25, "superior_health_potion") },
                    Bring(2000, "moonpetal"), Bring(12, "moonweave_cloth_leggings"), Bring(12, "sapphire_ring"), Bring(12, "bear_leather_chaps")),
                new QuestDefinition { Id = "quest.act8.wraiths", TargetEnemyId = "dusk_wraith", Goal = 45,
                    GoldReward = QuestPay.FightGold(73, 1.2), XpSkillId = "melee", XpReward = QuestPay.FightXp(73, 1.2),
                    RequiredSkillId = "combat", RequiredSkillLevel = 73, ItemRewards = new[] { R(10, "superior_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act3.eclipse_queen", TargetEnemyId = "eclipse_queen", Goal = 1,
                    GoldReward = QuestPay.FightGold(75, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(75, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 75, IsActFinal = true, ActGoldReward = QuestPay.FightGold(75, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(75, .25) });
        }
    }
}
