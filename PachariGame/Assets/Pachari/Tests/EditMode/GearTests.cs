using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Uncommon, rare and legendary gear: the pieces, their bonuses, the sets, and what they do to the way to 99.</summary>
    public class GearTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static readonly string[] WorkSkills =
            { "woodcutting", "mining", "fishing", "herbalism", "farming", "hunting", "smithing", "woodworking", "cooking", "alchemy", "leatherworking", "weaving", "runecarving" };

        private static GameSession Player(int level = 99)
        {
            var session = GameSession.CreateNew(0, "Gear", DateTime.UtcNow, Database()).WithoutPetLuck();
            foreach (var skill in Database().Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            session.GearDice = new Random(7);
            session.Runner.Random = new Random(7);
            return session;
        }

        // The pieces every skill has had from the start. Those of December 2026 (NewWorkGear) have tests of their own.
        private static IEnumerable<ItemDefinition> Special => Database().AllItems.Where(i => i.GearRarity != GearRarity.None).Except(Database().LaterItems);
        private static List<ItemDefinition> Pieces(string owner) => Special.Where(i => i.EquipmentSkillId == owner).ToList();

        private static void Wear(GameSession session, string owner, IEnumerable<ItemDefinition> pieces, EquipmentSlot? slot = null)
        {
            foreach (var piece in pieces)
            {
                session.Inventory.AddSilently(piece.Id, 1);
                Assert.IsTrue(session.Equipment.TryEquip(owner, slot ?? piece.EquipmentSlot, piece, session.Inventory, 99), $"{piece.DisplayName} fits {owner}");
            }
        }

        private static List<ItemDefinition> LegendarySet(string skill) => Pieces(skill).Where(i => i.GearRarity == GearRarity.Legendary).ToList();

        // ---- The pieces ----

        [Test] public void EverySkillHasTwentyFourPiecesFourForEachOfSixSlots() => Cases.Run(this);
        private void EverySkillHasTwentyFourPiecesFourForEachOfSixSlots([ValueSource(nameof(WorkSkills))] string skill)
        {
            var pieces = Pieces(skill);
            Assert.AreEqual(24, pieces.Count);
            Assert.AreEqual(12, pieces.Count(i => i.GearRarity == GearRarity.Uncommon));
            Assert.AreEqual(6, pieces.Count(i => i.GearRarity == GearRarity.Rare));
            Assert.AreEqual(6, pieces.Count(i => i.GearRarity == GearRarity.Legendary));
            var slots = new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, skill == "fishing" ? EquipmentSlot.Tackle : EquipmentSlot.Tool, EquipmentSlot.Accessory };
            foreach (var slot in slots) Assert.AreEqual(4, pieces.Count(i => i.EquipmentSlot == slot), $"{skill} {slot}");
            foreach (var piece in pieces)
            {
                Assert.LessOrEqual(piece.RequiredSkillLevel, 1, $"{piece.DisplayName} has no level requirement");
                Assert.IsTrue(piece.Fits(skill, piece.EquipmentSlot), piece.DisplayName);
                Assert.IsFalse(piece.IsFighterGear, piece.DisplayName);
            }
        }

        [Test]
        public void EveryPieceHasItsWorthARarityAPictureAndAWordOfItsOwn()
        {
            var all = Special.ToList();
            Assert.AreEqual(336, all.Count);
            Assert.AreEqual(24, Pieces("combat").Count);
            foreach (var piece in all)
            {
                Assert.AreEqual(piece.GearRarity switch { GearRarity.Uncommon => 500, GearRarity.Rare => 7_500, _ => 100_000 }, piece.BaseValue, piece.DisplayName);
                Assert.AreEqual(piece.GearRarity.ToString(), piece.Rarity, piece.DisplayName);
                Assert.IsNotNull(piece.Icon, piece.DisplayName);
                Assert.That(piece.Description.Length, Is.InRange(15, 140), piece.DisplayName);
                foreach (string dash in new[] { "—", "–", " - " }) StringAssert.DoesNotContain(dash, piece.Description, piece.DisplayName);
                Assert.IsNotEmpty(GearPerks.Of(piece).ToList(), $"{piece.DisplayName} does something");
                foreach (var part in GearPerks.Of(piece)) Assert.IsNotEmpty(GearPerks.Describe(part.perk, part.amount, piece.EquipmentSkillId), $"{piece.DisplayName} {part.perk}");
            }
            CollectionAssert.AllItemsAreUnique(all.Select(i => i.DisplayName));
            CollectionAssert.AllItemsAreUnique(all.Select(i => i.Description));
        }

        [Test]
        public void BetterRaritiesDoMoreAndCraftedPiecesStayPlain()
        {
            foreach (string skill in WorkSkills)
                foreach (var piece in Pieces(skill))
                {
                    bool crafted = SkillSets.Of(piece) is { IsCrafted: true };
                    if (crafted) Assert.IsEmpty(piece.GearPerks, $"{piece.DisplayName} is crafted and plain");
                    else Assert.That(piece.GearPerks.Count, Is.GreaterThanOrEqualTo(1), $"{piece.DisplayName} has an effect of its own");
                    if (piece.GearRarity == GearRarity.Legendary) Assert.IsTrue(SkillSets.Of(piece)?.IsLegendary, piece.DisplayName);
                }
        }

        [Test] public void AWornPieceIsNamedInTwoShortLinesOnTheFightPage() => Cases.Run(this);
        [Case("Ring of the Dragon Hoard", "Dragon\nHoard", "Dragon")]
        [Case("Eye of the Storm", "Eye of\nthe Storm", "Storm")]
        [Case("Cloak of Falling Stars", "Falling\nStars", "Falling")]
        [Case("Cobalt Helmet", "Cobalt\nHelmet", "Cobalt")]
        private void AWornPieceIsNamedInTwoShortLinesOnTheFightPage(string name, string two, string one)
        {
            Assert.AreEqual(two, Pachari.UI.CombatPanel.SlotItemName(name, false));
            Assert.AreEqual(one, Pachari.UI.CombatPanel.SlotItemName(name, true));
        }

        // ---- Sets ----

        [Test]
        public void ACraftedSetWorksFromThreePiecesAndALegendaryOneAgainAtFive()
        {
            var session = Player();
            var db = Database();
            var crafted = SkillSets.Find(SkillSet.IdOf("mining", false));
            var parts = Pieces("mining").Where(i => i.GearSetId == crafted.Id).ToList();
            Assert.AreEqual(6, parts.Count);
            Wear(session, "mining", parts.Take(2));
            Assert.AreEqual("2 of 3 worn", crafted.Progress(crafted.CountWorn(session.Equipment, db)));
            int before = session.Equipment.SkillXpBonusPercent("mining", db) + session.Equipment.YieldBonusPercent("mining", db) + session.Equipment.ActionSpeedBonusPercent("mining", db);
            int third = GearPerks.Of(parts[2]).Sum(p => p.amount);
            Wear(session, "mining", parts.Skip(2).Take(1));
            int after = session.Equipment.SkillXpBonusPercent("mining", db) + session.Equipment.YieldBonusPercent("mining", db) + session.Equipment.ActionSpeedBonusPercent("mining", db);
            Assert.Greater(after, before + third, "the set adds something at three pieces");

            var legend = SkillSets.Find(SkillSet.IdOf("mining", true));
            CollectionAssert.AreEqual(new[] { 3, 5 }, legend.Steps.Select(s => s.pieces));
            int Again(int worn) { var s = Player(); Wear(s, "mining", LegendarySet("mining").Take(worn)); return s.Equipment.Perk("mining", GearPerk.Again, db); }
            Assert.AreEqual(4, Again(5) - LegendarySet("mining").Take(5).Sum(i => i.GearPerks.Where(p => p.perk == GearPerk.Again).Sum(p => p.amount)), "the strong bonus needs five");
            Assert.AreEqual(0, Again(4) - LegendarySet("mining").Take(4).Sum(i => i.GearPerks.Where(p => p.perk == GearPerk.Again).Sum(p => p.amount)));
        }

        [Test]
        public void EverySkillHasACraftedAndALegendarySetOfSixPieces()
        {
            var sets = SkillSets.All.Where(s => !s.IsOfFinds).ToList();
            Assert.AreEqual(26, sets.Count);
            foreach (var set in sets)
            {
                Assert.AreEqual(6, Database().AllItems.Count(i => i.GearSetId == set.Id), set.Name);
                foreach (var (_, bonus) in set.Steps) Assert.IsNotEmpty(SkillSet.BonusText(bonus, set.SkillId), set.Name);
            }
        }

        /// <summary>A set comes from several crafts. Leatherworking makes the gloves, the shoes and the apron of its own set, the others two pieces at most, and Runecarving none.</summary>
        [Test]
        public void NobodyMakesAWholeSetForTheirOwnWork()
        {
            var recipes = Database().Skills.SelectMany(s => s.Actions.Where(a => a?.Item != null).Select(a => (maker: s.Id, a.Item))).ToList();
            foreach (var set in SkillSets.All.Where(s => s.IsCrafted))
            {
                var makers = recipes.Where(r => r.Item.GearSetId == set.Id).Select(r => r.maker).ToList();
                Assert.AreEqual(6, makers.Count, set.Name);
                Assert.GreaterOrEqual(makers.Distinct().Count(), 3, $"{set.Name}: {string.Join(", ", makers)}");
                Assert.LessOrEqual(makers.Count(m => m == set.SkillId), set.SkillId switch { "leatherworking" => 3, "runecarving" => 0, _ => 2 }, $"{set.SkillId} makes its own {set.Name}");
            }
        }

        // ---- Bonuses ----

        /// <summary>Companions come from work and from the Friendly Whistle. No gear hurries them, not the pieces that wait for a later update either.</summary>
        [Test]
        public void NoGearAndNoSetBringsCompanions()
        {
            Assert.IsFalse(Enum.IsDefined(typeof(GearPerk), 19), "the number stays empty: it meant more luck with companions");
            Assert.AreEqual(20, (int)GearPerk.EnemyGold, "the items store the numbers");
            var gear = Database().AllItems.Concat(Database().LaterItems).Where(i => i != null && i.IsEquipment).Distinct().ToList();
            Assert.IsTrue(gear.Any(i => i.Id == "beetle_box") && gear.Any(i => i.Id == "falconry_glove"), "the new pieces and the old ones");
            foreach (var piece in gear)
                foreach (var part in piece.GearPerks)
                {
                    Assert.IsTrue(Enum.IsDefined(typeof(GearPerk), part.perk), $"{piece.DisplayName} has an effect nobody knows: {(int)part.perk}");
                    string text = GearPerks.Describe(part.perk, part.amount, piece.EquipmentSkillId);
                    Assert.IsNotEmpty(text, piece.DisplayName);
                    StringAssert.DoesNotContain("ompanion", text, piece.DisplayName);
                }

            bool before = NewWorkGear.IsOn;
            try
            {
                foreach (bool on in new[] { false, true })
                {
                    NewWorkGear.IsOn = on;
                    foreach (var set in SkillSets.All)
                        foreach (var (_, bonus) in set.Steps)
                            foreach (var part in bonus) StringAssert.DoesNotContain("ompanion", GearPerks.Describe(part.perk, part.amount, set.SkillId), set.Name);
                }
            }
            finally { NewWorkGear.IsOn = before; }
        }

        [Test]
        public void SavingAndDoublingNeverPassHalfWhateverIsWorn()
        {
            foreach (string skill in WorkSkills)
            {
                var session = Player();
                // The best piece of each slot for saving and for doubling, with every upgrade on top.
                foreach (var slot in Pieces(skill).GroupBy(i => i.EquipmentSlot))
                    Wear(session, skill, slot.OrderByDescending(i => i.GearPerks.Where(p => p.perk is GearPerk.Save or GearPerk.Double).Sum(p => p.amount)).Take(1));
                var luck = session.LuckFor(skill);
                Assert.That(luck.SavePercent, Is.InRange(0, 50), skill);
                Assert.That(luck.DoublePercent, Is.InRange(0, 50), skill);
                Assert.That(luck.AgainPercent, Is.InRange(0, 50), skill);
            }
        }

        [Test]
        public void CraftedGearNeverEarnsGoldByItself()
        {
            var db = Database();
            var recipes = db.Skills.SelectMany(s => s.Actions).Where(a => a.MakesSpecialGear).ToList();
            Assert.AreEqual(78, recipes.Count);
            foreach (var recipe in recipes)
            {
                long worth = recipe.Ingredients.Sum(i => (long)i.item.BaseValue * i.quantity);
                Assert.Greater(worth, recipe.Item.BaseValue * 1.1, $"{recipe.DisplayName}: its materials sell for more");
                Assert.That(recipe.RequiredLevel, Is.InRange(15, 60), recipe.DisplayName);
                foreach (var input in recipe.Ingredients)
                    Assert.That(LevelToGet(db, input.item), Is.LessThanOrEqualTo(recipe.RequiredLevel), $"{recipe.DisplayName}: {input.item.DisplayName}");
            }
        }

        private static int LevelToGet(SkillDatabase db, ItemDefinition item) =>
            db.Get("farming").Crops.FirstOrDefault(c => c.ProduceItem == item)?.RequiredLevel ?? db.FindSourceAction(item.Id)?.RequiredLevel ?? 99;

        [Test]
        public void MoreFindsComeWithLuckyGearInRealWork()
        {
            long Made(bool dressed)
            {
                var session = Player();
                var action = Database().Get("mining").Actions.Where(a => a.Item != null).OrderBy(a => a.RequiredLevel).First();
                if (dressed) Wear(session, "mining", LegendarySet("mining"));
                session.Equipment.TryEquip("mining", EquipmentSlot.Tool, Database().Get("mining").EquipmentItems.First(i => i.Id.EndsWith("_kit") && i.EquipmentSlot == EquipmentSlot.Tool), session.Inventory, 99);
                Assert.IsTrue(session.Runner.TryStart(action), action.DisplayName);
                int rounds = 0;
                session.Runner.Completed += (_, n) => rounds += n;
                while (rounds < 4000) session.Runner.Tick(60);
                return session.Inventory.Count(action.Item.Id) * 4000 / rounds;
            }
            Assert.Greater(Made(true), Made(false) * 1.05);
        }

        /// <summary>Reads what is worn into the numbers of the pacing test.</summary>
        private static Action<UpgradeBuyer> Dress(GameSession session, string skill) => buyer =>
        {
            var db = Database();
            int Perk(GearPerk perk) => session.Equipment.Perk(skill, perk, db);
            buyer.GearXp = session.Equipment.SkillXpBonusPercent(skill, db);
            buyer.GearSpeed = session.Equipment.ActionSpeedBonusPercent(skill, db);
            buyer.GearYield = session.Equipment.YieldBonusPercent(skill, db);
            buyer.GearDouble = Perk(GearPerk.Double); buyer.GearSave = Perk(GearPerk.Save);
            buyer.GearAgain = Perk(GearPerk.Again); buyer.GearInsight = Perk(GearPerk.Insight);
        };

        [Test] public void EachKindOfSetIsClearlyFasterThanTheLast() => Cases.Run(this);
        private void EachKindOfSetIsClearlyFasterThanTheLast([ValueSource(nameof(WorkSkills))] string skill)
        {
            var db = Database();
            double Days(Func<ItemDefinition, bool> pick)
            {
                var session = Player();
                var pieces = db.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == skill && pick(i)).GroupBy(i => i.EquipmentSlot).Select(g => g.First()).ToList();
                foreach (var piece in pieces) { session.Inventory.AddSilently(piece.Id, 1); session.Equipment.TryEquip(skill, piece.EquipmentSlot, piece, session.Inventory, 99); }
                return skill == "farming" ? FarmingBalanceTests.DaysTo99(Dress(session, skill)) : BalanceTests.DaysTo99(db, skill, Dress(session, skill));
            }
            double none = Days(_ => false), starter = Days(i => i.Id.EndsWith("_kit")), crafted = Days(i => SkillSets.Of(i) is { IsCrafted: true }),
                rare = Days(i => i.GearRarity == GearRarity.Rare), legendary = Days(i => i.GearRarity == GearRarity.Legendary);
            string numbers = $"{skill}: {none:0.0} days without gear, starter {starter:0.0}, crafted {crafted:0.0}, rare {rare:0.0}, legendary {legendary:0.0} ({100 - legendary / none * 100:0}% shorter)";
            TestContext.WriteLine(numbers);
            UnityEngine.Debug.Log("[way99] " + numbers);
            Assert.That(legendary / none, Is.InRange(.5, .75), "a legendary set is felt for real: " + numbers);
            // Hours of work and three or four crafts: a whole crafted set has to beat the one for 252 gold for real, and keep up with rare finds.
            Assert.That(crafted / starter, Is.InRange(.8, .9), "a crafted set is clearly worth its work: " + numbers);
            Assert.That(rare / crafted, Is.InRange(.92, 1.06), "about as good as a full set of rare finds: " + numbers);
            Assert.Less(legendary, Math.Min(rare, crafted) * .92, numbers);
        }

        [Test] public void EvenTheBestMixOfPiecesLeavesMostOfTheWay() => Cases.Run(this);
        private void EvenTheBestMixOfPiecesLeavesMostOfTheWay([ValueSource(nameof(WorkSkills))] string skill)
        {
            var db = Database();
            var choices = Pieces(skill).GroupBy(i => i.EquipmentSlot).Select(g => g.ToList()).ToList();
            var reckoned = new Dictionary<string, double>(); // the same mix comes up again and again
            double Days(IEnumerable<ItemDefinition> worn)
            {
                string mix = string.Join(" ", worn.Select(i => i.Id));
                return reckoned.TryGetValue(mix, out double days) ? days : reckoned[mix] = Reckon(worn);
            }
            double Reckon(IEnumerable<ItemDefinition> worn)
            {
                var session = Player();
                Wear(session, skill, worn);
                return skill == "farming" ? FarmingBalanceTests.DaysTo99(Dress(session, skill)) : BalanceTests.DaysTo99(db, skill, Dress(session, skill));
            }
            double none = Days(Enumerable.Empty<ItemDefinition>()), best = none;
            // Starts from each kind of set and swaps one piece at a time as long as that is faster.
            foreach (var start in new Func<ItemDefinition, bool>[] { i => i.GearRarity == GearRarity.Legendary, i => i.GearRarity == GearRarity.Rare, i => SkillSets.Of(i) is { IsCrafted: true } })
            {
                var worn = choices.Select(c => c.First(start)).ToList();
                double now = Days(worn);
                for (bool better = true; better;)
                {
                    better = false;
                    for (int slot = 0; slot < worn.Count; slot++)
                        foreach (var other in choices[slot])
                        {
                            var old = worn[slot];
                            worn[slot] = other;
                            double days = Days(worn);
                            if (days < now - .001) { now = days; better = true; } else worn[slot] = old;
                        }
                }
                best = Math.Min(best, now);
            }
            string text = $"{skill}: the fastest mix takes {best:0.0} of {none:0.0} days ({100 - best / none * 100:0}% shorter)";
            UnityEngine.Debug.Log("[mix99] " + text);
            Assert.GreaterOrEqual(best, none * .48, text);
        }

        [Test] public void NoPieceIsWorseThanTheStarterPieceOfItsSlot() => Cases.Run(this);
        private void NoPieceIsWorseThanTheStarterPieceOfItsSlot([ValueSource(nameof(WorkSkills))] string skill)
        {
            foreach (var piece in Pieces(skill))
            {
                // Fishing rods fill the tool slot, so the Tackle slot is held to the starter rod.
                var slot = piece.EquipmentSlot == EquipmentSlot.Tackle ? EquipmentSlot.Tool : piece.EquipmentSlot;
                var starter = Database().AllItems.Single(i => i.EquipmentSkillId == skill && i.EquipmentSlot == slot && i.Id.EndsWith("_kit"));
                Assert.GreaterOrEqual(piece.SkillXpBonusPercent, starter.SkillXpBonusPercent, $"{piece.DisplayName} XP");
                Assert.GreaterOrEqual(piece.ActionSpeedBonusPercent, starter.ActionSpeedBonusPercent, $"{piece.DisplayName} speed");
                Assert.GreaterOrEqual(piece.YieldBonusPercent, starter.YieldBonusPercent, $"{piece.DisplayName} yield");
                Assert.Greater(GearPerks.Of(piece).Sum(p => p.amount), GearPerks.Of(starter).Sum(p => p.amount), $"{piece.DisplayName} has something on top");
            }
        }

        // ---- Saving ----

        [Test]
        public void WornGearUnseenFindsAndTheTackleSlotSurviveASave()
        {
            var session = Player();
            Wear(session, "fishing", LegendarySet("fishing"));
            var legendary = LegendarySet("mining")[0];
            var rare = Pieces("mining").First(i => i.GearRarity == GearRarity.Rare);
            session.GiveFoundGear(rare);
            session.GiveFoundGear(legendary);
            var loaded = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), Database());
            Assert.AreEqual(LegendarySet("fishing").First(i => i.EquipmentSlot == EquipmentSlot.Tackle).Id, loaded.Equipment.GetItemId("fishing", EquipmentSlot.Tackle));
            Assert.AreEqual(2, loaded.UnseenFinds.Count);
            Assert.AreEqual(legendary, loaded.TakeUnseenFind(), "the legendary one first");
            Assert.AreEqual(rare, loaded.TakeUnseenFind());
            Assert.IsNull(loaded.TakeUnseenFind());
            Assert.AreEqual(1, loaded.Inventory.Count(legendary.Id));
        }

        // ---- The overview ----

        [Test]
        public void TheBonusOverviewAddsUpToWhatTheGameUses()
        {
            var db = Database();
            foreach (string skill in WorkSkills)
            {
                var session = Player();
                Wear(session, skill, LegendarySet(skill));
                var lines = BonusOverview.For(session, db, skill);
                int Total(GearPerk kind) => lines.Find(l => l.Kind == kind)?.Parts.Sum(p => p.amount) ?? 0;
                Assert.AreEqual(session.XpBonusSources(skill).Sum(s => s.percent), Total(GearPerk.Xp), $"{skill} XP");
                Assert.AreEqual(session.LuckFor(skill).DoublePercent, Math.Min(50, Total(GearPerk.Double)), $"{skill} double");
                Assert.AreEqual(session.LuckFor(skill).SavePercent, Math.Min(50, Total(GearPerk.Save)), $"{skill} save");
                foreach (var line in lines)
                {
                    Assert.IsNotEmpty(line.Text, $"{skill} {line.Kind}");
                    Assert.IsTrue(line.Parts.All(p => p.source.Length > 0 && p.amount > 0));
                }
                Assert.IsTrue(lines.SelectMany(l => l.Parts).Any(p => p.source.StartsWith(SkillSets.Find(SkillSet.IdOf(skill, true)).Name)), $"{skill}: the set is named");
                var action = db.Get(skill).Actions.FirstOrDefault(a => a != null && !a.CatchesFromTool && a.Duration > 0);
                if (action == null) continue;
                Assert.AreEqual(1 - Math.Min(80, Total(GearPerk.Speed)) / 100.0, session.Runner.DurationFor(action) / action.Duration, .011, $"{skill} speed");
            }
        }

        [Test]
        public void TheFriendlyWhistleShowsInTheBonusesAndTheShopIsItsOnlySource()
        {
            var db = Database();
            var session = Player();
            List<BonusLine> Luck(string skill) => BonusOverview.For(session, db, skill).Where(l => l.Text.Contains("ompanion")).ToList();
            foreach (string skill in WorkSkills)
            {
                Wear(session, skill, LegendarySet(skill));
                Assert.IsEmpty(Luck(skill), $"{skill}: nobody has paid for a whistle");
            }
            int sum = 0;
            foreach (var step in ToolUpgrades.All(db).Where(u => u.Effects.Any(e => e.kind == UpgradeKind.PetLuck)))
            {
                session.Tools.Grant(step, db);
                sum += step.Effects.Sum(e => e.amount);
                Assert.AreEqual(sum, session.Tools.SharedSum(UpgradeKind.PetLuck), "what the companions use");
                foreach (string skill in WorkSkills)
                {
                    var line = Luck(skill).Single();
                    Assert.AreEqual($"Companions turn up {sum}% more often", line.Text, skill);
                    Assert.AreEqual(sum, line.Total, skill);
                    CollectionAssert.AreEqual(new[] { ("Shop upgrades", sum) }, line.Parts, skill);
                }
            }
            Assert.AreEqual(30, sum, "both steps of the whistle");
        }
    }
}
