using static Pachari.Game.QuestPart;
using static Pachari.Game.StoryBook;

namespace Pachari.Game
{
    /// <summary>Acts 1 to 4: the water rises, up to the Drowned Crown.</summary>
    internal static class StoryPartOne
    {
        public static void Add(StoryBook book)
        {
            Act1(book);
            Act2(book);
            Act3(book);
            Act4(book);
        }

        private static void Act1(StoryBook book)
        {
            book.Act(1);
            book.Stop(
                new QuestDefinition { Id = "quest.woodcutting.first-chips", Parts = new[] { Bring(20, "pine_logs") }, OldGoal = 20,
                    GoldReward = 220, XpSkillId = "woodcutting", XpReward = 700 });
            book.Stop(
                new QuestDefinition { Id = "quest.mining.first-vein", Parts = new[] { Bring(25, "stone") }, OldGoal = 25,
                    GoldReward = 140, XpSkillId = "mining", XpReward = 850,
                    ItemRewards = new[] { R(20, "copper_ore") } },
                new QuestDefinition { Id = "quest.act1.first-fight", TargetEnemyId = "goblin_scout", Goal = 5,
                    GoldReward = 130, XpSkillId = "melee", XpReward = 500,
                    RequiredSkillId = "combat", RequiredSkillLevel = 1, ItemRewards = new[] { R(10, "tiny_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.fishing.cast-and-catch", SkillId = "fishing", Goal = 25,
                    GoldReward = 125, XpSkillId = "fishing", XpReward = 800,
                    ItemRewards = new[] { R(16, "raw_minnow") } });
            book.Stop(
                new QuestDefinition { Id = "quest.herbalism.first-bundle", Parts = new[] { Bring(20, "mint") }, OldGoal = 20,
                    GoldReward = 150, XpSkillId = "herbalism", XpReward = 900,
                    ItemRewards = new[] { R(12, "nettle") } });
            book.Stop(
                // The field needs half an hour: the story goes on meanwhile, so nobody has to stand beside it.
                new QuestDefinition { Id = "quest.farming.first-harvest", Parts = new[] { Bring(3, "wheat"), Level("mining", 7).AddedIn(7) },
                    GoldReward = 125, XpSkillId = "farming", XpReward = 650,
                    OldGoal = 10, ItemRewards = new[] { R(30, "wheat_seed") } },
                new QuestDefinition { Id = "quest.cooking.first-supper", SkillId = "cooking", Goal = 18,
                    GoldReward = 170, XpSkillId = "cooking", XpReward = 1000,
                    RequiredSkillId = "cooking", RequiredSkillLevel = 5, ItemRewards = new[] { R(8, "cooked_minnow") } },
                new QuestDefinition { Id = "quest.act1.scout-hoods", Parts = new[] { Bring(4, "chicken_leather_hood"), Bring(40, "chicken_feather"), Bring(15, "cotton_cloth"), Beat(6, "duskcap").AddedIn(7) },
                    GoldReward = 160, XpSkillId = "leatherworking", XpReward = 900,
                    ItemRewards = new[] { R(10, "pig_leather") } });
            book.Stop(
                new QuestDefinition { Id = "quest.smithing.first-shift", Parts = new[] { Bring(12, "copper_bar"), Bring(2, "copper_helmet"), Beat(8, "mind_goblin").AddedIn(7) },
                    GoldReward = 240, XpSkillId = "smithing", XpReward = 1500,
                    OldGoal = 8, ItemRewards = new[] { R(30, "coal") } },
                new QuestDefinition { Id = "quest.act1.bows-for-the-wall", Parts = new[] { Bring(4, "pine_spear"), Bring(4, "rough_bow"), Bring(12, "linen_cloth") },
                    GoldReward = 240, XpSkillId = "woodworking", XpReward = 1200,
                    ItemRewards = new[] { R(30, "birch_logs") } },
                new QuestDefinition { Id = "quest.act1.medics-shelf", Parts = new[] { Bring(15, "minor_health_potion"), Bring(12, "common_fillet"), Bring(20, "water_bucket"), Bring(20, "glass") },
                    GoldReward = 220, XpSkillId = "alchemy", XpReward = 1200,
                    ItemRewards = new[] { Brew(15, "minor_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.combat.goblins-at-the-gate", Goal = 20,
                    GoldReward = 300, XpSkillId = "melee", XpReward = 1800,
                    RequiredSkillId = QuestDefinition.AnyStyle, RequiredSkillLevel = 5, ItemRewards = new[] { R(10, "tiny_health_potion") } },
                new QuestDefinition { Id = "quest.act1.three-ways", Parts = new[] { Wins(10, "melee", 1), Wins(10, "ranged", 1), Wins(10, "magic", 1), Level("defence", 6) },
                    GoldReward = 300, XpSkillId = "defence", XpReward = 1500,
                    ItemRewards = new[] { Brew(15, "minor_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act1.last-stand", TargetEnemyId = "hobgoblin_chief", Goal = 1,
                    GoldReward = 750, XpSkillId = "melee", XpReward = 3200,
                    RequiredSkillId = "combat", RequiredSkillLevel = 8, OldGoal = 45, IsActFinal = !TownHallEndsActOne.IsOn, ActGoldReward = 900, ActXpSkillId = "defence", ActXpReward = 2200, ActItemRewards = new[] { R(2, "crystal_shard") }, ItemRewards = new[] { R(12, "copper_bar"), R(10, "minor_health_potion") } });
            // The reward for the act moves with its end.
            if (TownHallEndsActOne.IsOn)
                book.Stop(new QuestDefinition { Id = TownHallEndsActOne.QuestId, Parts = new[] { QuestPart.Rebuild(TownConditions.Hall, 1) },
                    GoldReward = 300, XpSkillId = QuestDefinition.AnyStyle, XpReward = 1000,
                    IsActFinal = true, ActGoldReward = 900, ActXpSkillId = "defence", ActXpReward = 2200, ActItemRewards = new[] { R(2, "crystal_shard") } });
        }

        private static void Act2(StoryBook book)
        {
            book.Act(2);
            book.Stop(
                new QuestDefinition { Id = "quest.act2.deep-veins", SkillId = "mining", Goal = 40,
                    GoldReward = 300, XpSkillId = "mining", XpReward = 2200,
                    RequiredSkillId = "mining", RequiredSkillLevel = 10, ItemRewards = new[] { R(30, "coal") } },
                new QuestDefinition { Id = "quest.act2.fertile-ground", Parts = new[] { Bring(10, "carrot"), Bring(20, "small_empty_bottle"), Level("woodworking", 8).AddedIn(7), Level("hunting", 7).AddedIn(7) },
                    GoldReward = 275, XpSkillId = "farming", XpReward = 2000,
                    OldGoal = 15, ItemRewards = new[] { R(30, "carrot_seed") } },
                new QuestDefinition { Id = "quest.act2.clear-the-highway", TargetEnemyId = "bandit_scout", Goal = 20,
                    GoldReward = 380, XpSkillId = "melee", XpReward = 2500,
                    RequiredSkillId = "combat", RequiredSkillLevel = 10, OldGoal = 35, ItemRewards = new[] { R(10, "minor_health_potion") } });
            book.Stop(
                Goods("quest.act2.palisade", 10, 0.3, "woodcutting", new[] { R(20, "turkey_feather") },
                    Bring(150, "birch_logs"), Bring(100, "flax"), Level("woodworking", 12).AddedIn(7), Level("herbalism", 12).AddedIn(7)),
                Goods("quest.act2.winter-coats", 12, 0.3, "leatherworking", new[] { R(20, "turkey_leather") },
                    Bring(8, "pig_leather_hood"), Bring(10, "linen_cloth_hood"), Bring(2, "leatherworking_tool_kit")),
                new QuestDefinition { Id = "quest.act2.marsh-wings", TargetEnemyId = "bloodwing", Goal = 20,
                    GoldReward = 400, XpSkillId = "melee", XpReward = 2600,
                    RequiredSkillId = "combat", RequiredSkillLevel = 14, ItemRewards = new[] { Brew(15, "small_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act2.potions-for-the-watch", Parts = new[] { Bring(20, "small_health_potion"), Bring(60, "chamomile"), FillCauldron(), Level("runecarving", 8).AddedIn(11) },
                    GoldReward = 350, XpSkillId = "alchemy", XpReward = 2500,
                    OldGoal = 12, ItemRewards = new[] { Brew(15, "small_health_potion") } },
                Goods("quest.act2.hot-meal", 15, 0.3, "cooking", new[] { R(20, "cabbage_seed") },
                    Bring(12, "harvest_medley"), Bring(20, "raw_bass"), Bring(2, "hazel_rod"), Level("woodcutting", 17).AddedIn(7)),
                new QuestDefinition { Id = "quest.act2.dam-wolves", TargetEnemyId = "marsh_wolf", Goal = 15,
                    GoldReward = 500, XpSkillId = "melee", XpReward = 3000,
                    RequiredSkillId = "combat", RequiredSkillLevel = 14, ItemRewards = new[] { R(5, "small_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act2.stormglass-finale", TargetEnemyId = "geode_warden", Goal = 1,
                    GoldReward = 1200, XpSkillId = "melee", XpReward = 6000,
                    RequiredSkillId = "combat", RequiredSkillLevel = 15, OldGoal = 80, IsActFinal = true, ActGoldReward = 1800, ActXpSkillId = "defence", ActXpReward = 5000, ActItemRewards = new[] { R(3, "crystal_shard"), ForStyle(20, "iron_bar", "cow_leather", "hemp_cloth") }, ItemRewards = new[] { R(20, "iron_bar"), R(10, "small_health_potion") } });
        }

        private static void Act3(StoryBook book)
        {
            book.Act(3);
            book.Stop(
                Goods("quest.act2.watch-bows", 15, 0.5, "woodworking", new[] { R(40, "oak_logs") },
                    Bring(6, "hazel_rod"), Bring(8, "birch_bow"), Bring(3000, "birch_arrows"), Bring(150, "turkey_leather")),
                Goods("quest.act2.road-kits", 17, 0.3, "smithing", new[] { R(30, "iron_ore") },
                    Bring(3, "mining_tool_kit"), Bring(6, "pig_leather_body"), Bring(6, "linen_cloth_robe"), Bring(40, "small_health_potion")),
                new QuestDefinition { Id = "quest.act2.ridge-watch", Parts = new[] { Wins(25, "ranged", 8), Wins(25, "magic", 8), Level("defence", 15), Level("mining", 17).AddedIn(7), Level("runecarving", 14).AddedIn(11) },
                    GoldReward = 500, XpSkillId = "defence", XpReward = 3000,
                    ItemRewards = new[] { R(10, "small_health_potion") } });
            book.Stop(
                WasSmaller(1, Goods("quest.act2.forge-armor", 20, 0.3, "smithing", new[] { R(30, "coal") },
                    Bring(30, "iron_bar"), Bring(4, "iron_boots"), Bring(60, "iron_ore"), Bring(10, "clear_mind"))),
                Goods("quest.act2.before-the-mine", 20, 0.3, "cooking", new[] { Brew(15, "medium_health_potion") },
                    Bring(12, "miners_handpie"), Bring(10, "cabbage"), Bring(200, "hemp"), Bring(250, "cow_leather")),
                new QuestDefinition { Id = "quest.act2.reed-lurkers", TargetEnemyId = "boglurker", Goal = 25,
                    GoldReward = 700, XpSkillId = "melee", XpReward = 5000,
                    RequiredSkillId = "combat", RequiredSkillLevel = 20, ItemRewards = new[] { R(10, "small_health_potion") } });
            book.Stop(
                Goods("quest.act3.ash-cloaks", 22, 0.5, "leatherworking", new[] { Brew(15, "medium_health_potion") },
                    Bring(10, "cow_leather_hood"), Bring(10, "hemp_cloth_hood"), Bring(20, "oak_staff"), Bring(30, "medium_health_potion"), Level("woodworking", 20).AddedIn(11)),
                new QuestDefinition { Id = "quest.act2.cave-stingers", TargetEnemyId = "crystal_golem", Goal = 20,
                    GoldReward = 1000, XpSkillId = "melee", XpReward = 9000,
                    RequiredSkillId = "combat", RequiredSkillLevel = 27, OldGoal = 30, ItemRewards = new[] { R(10, "medium_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act3.kiln_king", TargetEnemyId = "kiln_king", Goal = 1,
                    GoldReward = QuestPay.FightGold(30, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(30, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 30, IsActFinal = true, ActGoldReward = QuestPay.FightGold(30, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(30, .25) });
        }

        private static void Act4(StoryBook book)
        {
            book.Act(4);
            book.Stop(
                Goods("quest.act2.steel-and-silk", 24, 0.7, "woodworking", new[] { R(60, "yew_logs") },
                    Bring(300, "oak_logs"), Bring(8, "iron_chestplate"), Bring(50, "hemp_cloth"), Bring(6, "oak_rod")),
                Goods("quest.act3.crater-camp", 25, 0.4, "alchemy", new[] { Brew(15, "medium_health_potion") },
                    Bring(30, "medium_health_potion"), Bring(200, "thyme"), Bring(20, "goat_supper"), Level("woodcutting", 24).AddedIn(7)),
                new QuestDefinition { Id = "quest.act3.crater-wings", TargetEnemyId = "ash_drake", Goal = 30,
                    GoldReward = QuestPay.FightGold(32, .5), XpSkillId = "melee", XpReward = QuestPay.FightXp(32, .5),
                    RequiredSkillId = "combat", RequiredSkillLevel = 32, ItemRewards = new[] { R(10, "small_health_potion") } });
            book.Stop(
                Goods("quest.act3.silk-road", 27, 0.6, "weaving", new[] { R(40, "coal") },
                    Bring(50, "silk_cloth"), Bring(60, "steel_bar"), Bring(25, "deer_supper"), Bring(12, "cow_leather_body")),
                new QuestDefinition { Id = "quest.act3.living-ash", TargetEnemyId = "ash_elemental", Goal = 35,
                    GoldReward = QuestPay.FightGold(36, .6), XpSkillId = "melee", XpReward = QuestPay.FightXp(36, .6),
                    RequiredSkillId = "combat", RequiredSkillLevel = 36, ItemRewards = new[] { R(10, "small_health_potion") } });
            book.Stop(
                Goods("quest.act3.tidal-boat", 30, 0.5, "woodcutting", new[] { Brew(20, "large_health_potion") },
                    Bring(400, "yew_logs"), Bring(15, "yew_spear"), Bring(15, "deer_leather_boots"), Bring(100, "silk_cocoon")),
                Goods("quest.act3.deep-provisions", 30, 0.7, "cooking", new[] { Brew(20, "large_health_potion") },
                    Bring(25, "forgefire_pie"), Bring(60, "raw_eel"), Bring(400, "deer_leather"), Bring(10, "silk_cloth_hood")),
                new QuestDefinition { Id = "quest.act3.harpy-cliff", TargetEnemyId = "ash_harpy", Goal = 35,
                    GoldReward = QuestPay.FightGold(40, .7), XpSkillId = "melee", XpReward = QuestPay.FightXp(40, .7),
                    RequiredSkillId = "combat", RequiredSkillLevel = 40, ItemRewards = new[] { R(10, "large_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.act3.drowned_crown", TargetEnemyId = "drowned_crown", Goal = 1,
                    GoldReward = QuestPay.FightGold(45, 1), XpSkillId = "melee", XpReward = QuestPay.FightXp(45, 1),
                    RequiredSkillId = "combat", RequiredSkillLevel = 45, IsActFinal = true, ActGoldReward = QuestPay.FightGold(45, .5), ActXpSkillId = "defence", ActXpReward = QuestPay.FightXp(45, .25) });
        }
    }
}
