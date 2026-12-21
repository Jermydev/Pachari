using System;
using System.Collections.Generic;
using static Pachari.Game.QuestPart;
using static Pachari.Game.StoryBook;

namespace Pachari.Game
{
    /// <summary>
    /// The main story, Acts 1 to 3 (Act 4 has its own file). Every act has something for all 16 skills, and it stops the player on
    /// purpose: the next stop opens only when every quest of this one is done, so nobody gets through with one skill alone. Inside a
    /// stop two or three quests are open side by side. The hours behind each kind of goods stand beside the quest: work without
    /// bonuses, the materials gathered too. Old quests keep their ids and their order, so a save finds its place again.
    /// </summary>
    internal static class StoryQuests
    {
        public static IReadOnlyList<QuestDefinition> Build()
        {
            var book = new StoryBook();
            AddAct1(book);
            AddAct2(book);
            AddAct3(book);
            Act4Quests.Add(book);
            return book.Quests;
        }

        private static void AddAct1(StoryBook book)
        {
            book.Act(1, "The Greenwood Promise");
            book.Stop(new QuestDefinition { Id = "quest.woodcutting.first-chips", Title = "A Trail Through the Timber",
                Description = "Work the old pine stand until you have gathered 20 bundles of logs. The quartermaster needs reliable lumber before the road can reopen.",
                SkillId = "woodcutting", Goal = 20, GoldReward = 220, XpSkillId = "woodcutting", XpReward = 700 });
            book.Stop(new QuestDefinition { Id = "quest.mining.first-vein", Title = "The First Vein",
                Description = "Complete 25 mining actions and bring the settlement enough ore to repair its tools.",
                SkillId = "mining", Goal = 25, GoldReward = 140, XpSkillId = "mining", XpReward = 850, ItemRewards = new[] { R(20, "copper_ore") } });
            book.Stop(new QuestDefinition { Id = "quest.fishing.cast-and-catch", Title = "Food for the Road",
                Description = "Make 25 catches along the river. A full larder keeps the scouts moving.",
                SkillId = "fishing", Goal = 25, GoldReward = 125, XpSkillId = "fishing", XpReward = 800, ItemRewards = new[] { R(16, "raw_minnow") } });
            book.Stop(new QuestDefinition { Id = "quest.herbalism.first-bundle", Title = "The Healer's Satchel",
                Description = "Gather 20 herbalism finds for the camp medic. Keep the plants whole and the roots clean.",
                SkillId = "herbalism", Goal = 20, GoldReward = 150, XpSkillId = "herbalism", XpReward = 900, ItemRewards = new[] { R(12, "nettle") } });
            // The wheat grows for an hour: the kitchen and the scouts give the player something to do beside it.
            book.Stop(
                new QuestDefinition { Id = "quest.farming.first-harvest", Title = "A Plot Worth Keeping",
                    Description = "Bring the camp baker 10 wheat from your plots. Plant the seeds, then let the field work while you pursue other skills.",
                    Parts = new[] { Bring(10, "wheat") }, OldGoal = 10, GoldReward = 125, XpSkillId = "farming", XpReward = 650, ItemRewards = new[] { R(30, "wheat_seed") } },
                new QuestDefinition { Id = "quest.cooking.first-supper", Title = "Supper for the Scouts",
                    Description = "Cook 18 meals to prepare the expedition's provisions. Each completed cooking action counts toward the order.",
                    SkillId = "cooking", Goal = 18, RequiredSkillId = "cooking", RequiredSkillLevel = 5,
                    GoldReward = 170, XpSkillId = "cooking", XpReward = 1000, ItemRewards = new[] { R(8, "cooked_minnow") } },
                new QuestDefinition { Id = "quest.act1.scout-hoods", Title = "Hoods for the Scouts",
                    Description = "The scouts sleep in wet grass and come back coughing. Sew them leather hoods, and bring feathers to fill their pillows. Hunting gives you both the hides and the down.",
                    Parts = new[] { Bring(4, "chicken_leather_hood"), Bring(40, "chicken_feather") },
                    GoldReward = 160, XpSkillId = "leatherworking", XpReward = 900, ItemRewards = new[] { R(10, "pig_leather") } });
            book.Stop(
                new QuestDefinition { Id = "quest.smithing.first-shift", Title = "Iron for the Gate",
                    Description = "Bring 8 iron bars for the gate repairs. You need Smithing level 20 for iron. Mine the ore at Mining level 20 or win it in a fight; the forge takes either.",
                    Parts = new[] { Bring(8, "iron_bar") }, OldGoal = 8, GoldReward = 240, XpSkillId = "smithing", XpReward = 1500, ItemRewards = new[] { R(30, "coal") } },
                new QuestDefinition { Id = "quest.act1.bows-for-the-wall", Title = "Bows for the Wall",
                    Description = "Iron holds a gate, but somebody has to stand on the wall above it. The night watch wants bows, and linen to wrap the grips and the odd finger.",
                    Parts = new[] { Bring(4, "birch_bow"), Bring(12, "linen_cloth") },
                    GoldReward = 240, XpSkillId = "woodworking", XpReward = 1200, ItemRewards = new[] { R(30, "birch_logs") } },
                new QuestDefinition { Id = "quest.act1.medics-shelf", Title = "The Medic's Shelf",
                    Description = "The medic counted her shelf and did not like the number. Fill it before the raiders come back, and put something warm beside it.",
                    Parts = new[] { Bring(15, "minor_health_potion"), Bring(12, "cooked_trout") },
                    GoldReward = 220, XpSkillId = "alchemy", XpReward = 1200, ItemRewards = new[] { R(5, "small_health_potion") } });
            book.Stop(
                new QuestDefinition { Id = "quest.combat.goblins-at-the-gate", Title = "Goblins at the Gate",
                    Description = "Drive off 20 enemies threatening the settlement. Bring a weapon and keep healing potions in your combat loadout.",
                    Goal = 20, RequiredSkillId = QuestDefinition.AnyStyle, RequiredSkillLevel = 8,
                    GoldReward = 300, XpSkillId = "melee", XpReward = 1800, ItemRewards = new[] { R(5, "small_health_potion") } },
                new QuestDefinition { Id = "quest.act1.three-ways", Title = "Three Ways to Fight",
                    Description = "The old sergeant has seen good swords fail against thick hides. Show her that you can win with a blade, a bow and a spell, and that you know how to take a blow.",
                    Parts = new[] { Wins(10, "melee", 1), Wins(10, "ranged", 1), Wins(10, "magic", 1), Level("defence", 6) },
                    GoldReward = 300, XpSkillId = "defence", XpReward = 1500, ItemRewards = new[] { R(5, "small_health_potion") } });
            book.Stop(new QuestDefinition { Id = "quest.act1.last-stand", Title = "The Greenwood Last Stand",
                Description = "The camp is nearly secure. Defeat 45 enemies to rout the raiders and prove you are ready to cross the frontier.",
                Goal = 45, RequiredSkillId = QuestDefinition.AnyStyle, RequiredSkillLevel = 12, IsActFinal = true,
                GoldReward = 750, XpSkillId = "melee", XpReward = 3200, ItemRewards = new[] { R(12, "iron_bar"), R(8, "medium_health_potion") },
                ActGoldReward = 900, ActXpSkillId = "defence", ActXpReward = 2200, ActItemRewards = new[] { R(2, "crystal_shard") } });
        }

        private static void AddAct2(StoryBook book)
        {
            book.Act(2, "The Ironbound Frontier");
            book.Stop(
                new QuestDefinition { Id = "quest.act2.deep-veins", Title = "Below the Old Road",
                    Description = "The next frontier needs iron. Complete 40 mining actions to uncover a safer route through the deep seams.",
                    SkillId = "mining", Goal = 40, RequiredSkillId = "mining", RequiredSkillLevel = 20,
                    GoldReward = 300, XpSkillId = "mining", XpReward = 2200, ItemRewards = new[] { R(30, "iron_ore") } },
                new QuestDefinition { Id = "quest.act2.fertile-ground", Title = "The Frontier's First Field",
                    Description = "Bring 15 carrots for the outpost kitchen. Your plot keeps producing while your attention is elsewhere.",
                    Parts = new[] { Bring(15, "carrot") }, OldGoal = 15,
                    GoldReward = 275, XpSkillId = "farming", XpReward = 2000, ItemRewards = new[] { R(30, "carrot_seed") } },
                Goods("quest.act2.palisade", "Stakes and Rope", // logs .25, hemp .15
                    "Something walks around the outpost at night and tests the fence. Bring oak for a palisade, and hemp for the ropes that hold it.",
                    20, .6, "woodcutting", new[] { R(20, "turkey_feather") }, Bring(300, "oak_logs"), Bring(180, "hemp")));
            book.Stop(
                new QuestDefinition { Id = "quest.act2.forge-armor", Title = "A Suit of Iron",
                    Description = "Bring an iron helmet for the outpost guard. You need Smithing level 21 to forge it. The one on your own head stays there.",
                    Parts = new[] { Bring(1, "iron_helmet") }, OldGoal = 1, GoldReward = 400, XpSkillId = "smithing", XpReward = 2600, ItemRewards = new[] { R(16, "iron_bar") } },
                Goods("quest.act2.winter-coats", "Coats Before the Frost", // coats .05, boots .04, cloth .1
                    "The first frost came early and the outpost has summer clothes. Bring coats and boots of leather, and hemp cloth for the blankets.",
                    20, .6, "leatherworking", new[] { R(20, "goat_leather") }, Bring(8, "pig_leather_body"), Bring(12, "cow_leather_boots"), Bring(30, "hemp_cloth")));
            book.Stop(
                new QuestDefinition { Id = "quest.act2.potions-for-the-watch", Title = "Bottles Before Battle",
                    Description = "Bring 12 small health potions for the frontier watch. You need Alchemy level 15 to brew them.",
                    Parts = new[] { Bring(12, "small_health_potion") }, OldGoal = 12, GoldReward = 350, XpSkillId = "alchemy", XpReward = 2500, ItemRewards = new[] { R(6, "medium_health_potion") } },
                Goods("quest.act2.hot-meal", "A Hot Meal at the Outpost", // pies .15, bass .05, cabbage: a morning on the plots
                    "Nobody holds a wall on dry bread. The outpost cook asks for the handpies miners like, fresh bass for the smokehouse, and cabbage for the pot.",
                    20, .6, "cooking", new[] { R(20, "cabbage_seed") }, Bring(15, "miners_handpie"), Bring(30, "raw_bass"), Bring(10, "cabbage")));
            book.Stop(
                new QuestDefinition { Id = "quest.act2.clear-the-highway", Title = "Clear the High Road",
                    Description = "Defeat 35 enemies along the highway so the supply wagons can reach the outpost.",
                    Goal = 35, RequiredSkillId = QuestDefinition.AnyStyle, RequiredSkillLevel = 20,
                    GoldReward = 500, XpSkillId = "melee", XpReward = 3000, ItemRewards = new[] { R(10, "large_health_potion"), R(12, "iron_ore") } },
                Goods("quest.act2.watch-bows", "Eyes on the Road", // bows .1, arrows .18
                    "The wagons roll again, and so do the bandits. The watch wants oak bows, and enough arrows to make the bandits think twice.",
                    20, .6, "woodworking", new[] { R(60, "yew_logs") }, Bring(10, "oak_bow"), Bring(300, "oak_arrows")),
                new QuestDefinition { Id = "quest.act2.ridge-watch", Title = "Bow and Spell on the Ridge",
                    Description = "What lives on the ridge has learned to stay out of reach of a sword. Go up with a bow, then with a spell. Enemies below level 8 do not count.",
                    Parts = new[] { Wins(25, "ranged", 8), Wins(25, "magic", 8), Level("defence", 20) },
                    GoldReward = 500, XpSkillId = "defence", XpReward = 3000, ItemRewards = new[] { R(10, "large_health_potion") } });
            book.Stop(
                Goods("quest.act2.steel-and-silk", "Steel and Silk", // shields .15, silk .13, boots .07, bars .35
                    "The old mine is dark, wet and full of sharp corners. The outpost sends people down with you: give them shields and boots, steel to prop the roof, and a silk line to find the way back.",
                    29, 1, "smithing", new[] { R(40, "coal") }, Bring(6, "steel_shield"), Bring(60, "steel_bar"), Bring(40, "silk_cloth"), Bring(20, "deer_leather_boots")),
                Goods("quest.act2.before-the-mine", "Before the Mine", // potions .15, staves .11, suppers .07, thyme .15
                    "The guild's healers go in behind you. They ask for potions, staves to light the tunnels, venison for the long shift, and thyme against the smell below.",
                    28, 1, "alchemy", new[] { R(10, "large_health_potion") }, Bring(60, "medium_health_potion"), Bring(15, "yew_staff"), Bring(20, "deer_supper"), Bring(180, "thyme")));
            book.Stop(new QuestDefinition { Id = "quest.act2.stormglass-finale", Title = "The Stormglass Warden",
                Description = "Defeat 79 foes, then defeat The Lantern Warden in the Sunken Mine dungeon for your final kill.",
                Goal = 80, RequiredSkillId = "combat", RequiredSkillLevel = 30, IsActFinal = true,
                GoldReward = 1200, XpSkillId = "melee", XpReward = 6000, ItemRewards = new[] { R(20, "iron_bar"), R(12, "large_health_potion") },
                ActGoldReward = 1800, ActXpSkillId = "defence", ActXpReward = 5000, ActItemRewards = new[] { R(3, "crystal_shard"), R(1, "moonfang_blade") } });
        }

        private static void AddAct3(StoryBook book)
        {
            book.Act(3, "The Five Seals");
            book.Stop(
                Boss("kiln_king", "Karn, King of Cinders", 30, "Clear the dungeon by defeating Karn, King of Cinders."),
                Goods("quest.act3.ash-cloaks", "Cloaks Against the Ash", // coats .2, hides .67, robes .42, staves .3
                    "Behind Karn's gate the air burns. The wardens who follow you to the first seal need thick leather, silk under it, and long staves to test the ground.",
                    34, 1.6, "leatherworking", new[] { R(20, "large_health_potion") },
                    Bring(40, "deer_leather_body"), Bring(800, "boar_leather"), Bring(30, "silk_cloth_robe"), Bring(40, "yew_staff")),
                Goods("quest.act3.water-through-fire", "Water Through the Fire", // potions .38, suppers .11, bars .4, corn: a day on the plots
                    "A broken seal leaves people hurt and hungry on both sides of it. Bring potions and food for them, and silver, the one metal that stays cool in the ash.",
                    35, 1.4, "alchemy", new[] { R(20, "large_health_potion") },
                    Bring(150, "large_health_potion"), Bring(40, "boar_supper"), Bring(120, "silver_bar"), Bring(60, "corn")));
            book.Stop(
                Boss("drowned_crown", "The Drowned Crown", 45, "Clear the dungeon by defeating The Drowned Crown."),
                Goods("quest.act3.tidal-boat", "A Boat for the Tidal Court", // logs .67, sails .5, harpoons .33, shields .35
                    "The second seal lies under the water, and the way there is over it. Bring maple for a hull, frostlace for the sails, and spears and shields for whatever climbs aboard.",
                    40, 1.9, "woodworking", new[] { R(20, "greater_health_potion") },
                    Bring(800, "maple_logs"), Bring(150, "frostlace_cloth"), Bring(40, "maple_spear"), Bring(25, "silver_shield")),
                Goods("quest.act3.deep-provisions", "Provisions for Deep Water", // pasties .5, salmon .4, potions .38, boots .27
                    "The boat crew has one rule: nobody dives hungry. They ask for pasties and salmon, dry boots, and the strongest potions you can brew.",
                    45, 1.6, "cooking", new[] { R(20, "greater_health_potion") },
                    Bring(60, "fletchers_pasty"), Bring(100, "cooked_salmon"), Bring(150, "greater_health_potion"), Bring(80, "fox_leather_boots")));
            book.Stop(
                Boss("antler_saint", "The Hollow Hart", 60, "Clear the dungeon by defeating The Hollow Hart."),
                Goods("quest.act3.hollow-lanterns", "Lanterns in the Hollow", // bows .47, cloth .5, bars .67, petals .83
                    "No flame burns for long in Spiritwood. Moonpetal glows there, wrapped in moonweave and set in an obsidian frame. The rangers will hang the lanterns if you bring them bows for the way.",
                    50, 2.5, "weaving", new[] { R(20, "greater_health_potion") },
                    Bring(1000, "moonpetal"), Bring(150, "moonweave_cloth"), Bring(200, "obsidian_bar"), Bring(40, "ash_bow")),
                Goods("quest.act3.winter-store", "The Rangers' Winter Store", // suppers .22, pike .4, hoods .25, pumpkins: a day on the plots
                    "The rangers have not left the wood since the Hart woke up, and their store is empty. Fill it with bear, pike and pumpkins, and bring hoods for the ones who stand outside.",
                    50, 1.4, "fishing", new[] { R(20, "superior_health_potion") },
                    Bring(80, "bear_supper"), Bring(150, "raw_pike"), Bring(100, "bear_leather_hood"), Bring(60, "pumpkin")));
            book.Stop(
                Boss("eclipse_queen", "Veyra, Eclipse Queen", 75, "Clear the dungeon by defeating Veyra, Eclipse Queen."),
                Goods("quest.act3.eclipse-glass", "Glass Against the Dark", // bars .67, necklaces .33, logs .83, potions .38
                    "Whoever looks at Veyra's eclipse forgets the way home. Sapphire breaks her light. Bring necklaces for the wardens, bloodstone and redwood for a shelter at her gate, and potions for those who looked.",
                    57, 2.3, "smithing", new[] { R(20, "superior_health_potion") },
                    Bring(200, "bloodstone_bar"), Bring(40, "sapphire_necklace"), Bring(1000, "redwood_logs"), Bring(150, "superior_health_potion")),
                new QuestDefinition { Id = "quest.act3.three-weapons", Title = "Three Weapons for the Citadel",
                    Description = "The Citadel's guards know your favourite weapon by now. Give them two more to worry about. Enemies below level 30 do not count.",
                    Parts = new[] { Wins(80, "melee", 30), Wins(80, "ranged", 30), Wins(80, "magic", 30), Level("defence", 60) },
                    GoldReward = QuestPay.Gold(45, 1.5), XpSkillId = "defence", XpReward = QuestPay.Xp(60, 1), ItemRewards = new[] { R(20, "superior_health_potion") } });
            // From here to the last seal: places the player may know, asked for in a harder way.
            book.Stop(
                Boss("clock_king", "The Clock That Would Not Stop", 78, "Four seals are broken, and in The Clockmaker's Cellar the hands began to run backwards. " +
                    "Old Tock winds himself up again each time he falls. Defeat Old Tock, the Clock King 10 times, until the spring breaks.", 10),
                Goods("quest.act3.springs-and-oil", "Springs, Cogs and Oil", // plates .28, staves .37, nightshade .83, cloth .5
                    "The clockmaker's daughter wants her father's cellar back. She can stop the great clock for good, with bloodstone plates, redwood levers, stormweave belts and a very black oil of nightshade.",
                    60, 2, "woodworking", new[] { R(20, "superior_health_potion") },
                    Bring(10, "bloodstone_chestplate"), Bring(40, "redwood_staff"), Bring(1000, "nightshade"), Bring(150, "stormweave_cloth")));
            book.Stop(
                Boss("winter_king", "A Winter Without End", 82, "Snow falls in the lowlands in the middle of summer. It comes from The Frostbound Crypt, where a dead king dreams of the last seal. " +
                    "Defeat Hroth, the Winter King 15 times, until he sleeps without dreams.", 15),
                Goods("quest.act3.lowland-winter", "Warmth for the Lowlands", // boots .25, hides .67, hoods .45, silverbeet: a day on the plots
                    "The lowland farms have no wood stacked and no winter coats. Until Hroth sleeps they need yours: boots and furs, hoods of stormweave, and silverbeet, which even snow cannot kill.",
                    61, 1.7, "hunting", new[] { R(20, "grand_health_potion") },
                    Bring(100, "eagle_leather_boots"), Bring(800, "direwolf_leather"), Bring(60, "stormweave_cloth_hood"), Bring(50, "silverbeet")));
            book.Stop(
                new QuestDefinition { Id = "quest.act3.above-the-clouds", Title = "Above the Clouds",
                    Description = "From the plains nobody can see what waits at the summit. From the Endless Tower you can. Climb it, beat what stands on floor 20, and tell the guild what you saw. Bring good armor: up there an old suit is paper.",
                    Parts = new[] { Floor(20) }, RequiredSkillId = "combat", RequiredSkillLevel = 86,
                    GoldReward = QuestPay.Gold(86, 1), XpSkillId = QuestDefinition.AnyStyle, XpReward = QuestPay.Xp(86, 1), ItemRewards = new[] { R(20, "royal_health_potion") } },
                Goods("quest.act3.summit-ropes", "Ladders, Hooks and Broth", // bars .67, logs .83, potions .38, skewers .3
                    "The way up is found. Now it needs ladders of cedar, cobalt hooks to hold them, and something to eat and drink for the people who climb behind you to the last seal.",
                    65, 2.2, "mining", new[] { R(20, "royal_health_potion") },
                    Bring(200, "cobalt_bar"), Bring(1000, "cedar_logs"), Bring(150, "grand_health_potion"), Bring(80, "hunters_fillet_skewers")));
            var hydra = Boss("astral_hydra", "The Astral Hydra", 90, "Clear the dungeon by defeating The Astral Hydra. When it falls the last seal breaks, and the summit will not be quiet for long.");
            hydra.IsActFinal = true;
            hydra.ActXpSkillId = "defence";
            hydra.ActXpReward = 1500000; // about 15 minutes of Defence XP at level 90
            hydra.ActEnding = "The Five Seals complete! Every seal is broken, but the summit has gone cold and its stars have stopped. A sixth light still burns up there. Act 4 is now open.";
            book.Stop(hydra);
        }

        /// <summary>A boss of a seal: it pays about an hour of fighting at its level.</summary>
        private static QuestDefinition Boss(string enemy, string title, int level, string text, int times = 1) => new()
        {
            Id = "quest.act3." + enemy, Title = title, Description = text, Goal = times, TargetEnemyId = enemy,
            RequiredSkillId = "combat", RequiredSkillLevel = level,
            GoldReward = QuestPay.Gold(level, 1), XpSkillId = "melee", XpReward = BossXp(level),
        };

        /// <summary>An hour at this level, but never less than the level squared times 20, which is what the first seals paid before.</summary>
        internal static int BossXp(int level) => Math.Max(level * level * 20, QuestPay.Xp(level, 1));
    }
}
