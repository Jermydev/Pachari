using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>What raids give: gold, XP, shards, gear and trophies, and how that measures up to the rest of the game.</summary>
    public class RaidRewardTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static GameSession Reload(GameSession session) => GameSession.FromSave(0,
            JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), Database());

        /// <summary>Two games with other numbers would each see another fight. So whoever changes one of these also raises the number, and then writes both here.</summary>
        [Test]
        public void OtherNumbersOfARaidNeedAnotherVersion()
        {
            var database = Database();
            string all = string.Join(";", RaidCatalog.Bosses.Select(b => $"{b.Id},{b.Level},{b.HealthPerPlayer},{b.Phases},{b.Minutes}," + string.Join(",",
                b.GearIds.Select(id => database.FindItem(id)).Select(i => $"{i.Id}:{i.CombatPower}:{i.CombatGuard}"))));
            uint sum = 2166136261;
            foreach (char letter in all) sum = unchecked((sum ^ letter) * 16777619);
            // Whoever switches the mauls on after a version went out without them raises the number as well.
            Assert.AreEqual((17, NewMauls.IsOn ? 742241215u : 1777080073u), (Pachari.Online.VersionSync.Current, sum), all);
        }

        private static double Magic(string style) => style == "magic" ? 1 : 0;

        private static RaidResult Roll(RaidBoss boss, bool won, double share, int level, int seed = 1)
        {
            var result = new RaidResult { Boss = boss, Won = won };
            RaidRewards.Roll(result, share, level, Magic, Database(), new System.Random(seed));
            return result;
        }

        [Test] public void AWinPaysAboutTwiceTheBestAreaForTheSameTime() => Cases.Run(this);
        private void AWinPaysAboutTwiceTheBestAreaForTheSameTime([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var boss = RaidCatalog.Bosses[index];
            var (xp, gold) = BestAreas(Database(), boss.Level);
            const double hours = 13 / 60.0;
            Assert.That(boss.Xp / (xp * hours), Is.InRange(1.6, 2.4), $"{xp:0} XP an hour in the best area");
            Assert.That(boss.Gold / (gold * hours), Is.InRange(1.6, 2.4), $"{gold:0} gold an hour in the best area");
            Assert.That(RaidCatalog.GiantGold(boss.Level) / (gold * RaidCatalog.GiantHours), Is.InRange(.75, 2), "the giant's gold against the same hours in the best area");
        }

        /// <summary>An hour in the best areas for a player of this level in crafted gear, without bonuses, on average over the three classes.</summary>
        private static (double xp, double gold) BestAreas(SkillDatabase db, int level)
        {
            var session = RaidSimulation.Crafted(db, level);
            // Every area open, as if its bosses were beaten.
            var records = (Dictionary<string, long>)typeof(CombatManager).GetField("Records", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(session.Combat);
            foreach (var enemy in db.CombatAreas.SelectMany(a => a.Enemies)) records[enemy.Id] = 99;
            foreach (var dungeon in db.Dungeons) records[dungeon.Id] = 99;
            double xp = 0, gold = 0;
            foreach (string style in RaidFighter.Styles)
            {
                double bestXp = 0, bestGold = 0;
                foreach (var area in db.CombatAreas)
                    foreach (var enemy in area.Enemies.Where(e => e.Level <= level))
                    {
                        if (!session.Combat.StartAreaCombat(area, enemy, style)) continue;
                        bestXp = Math.Max(bestXp, session.Combat.EstimatedXpPerHour(style) / (1 + session.ExtraXpBonusPercent(style) / 100.0));
                        bestGold = Math.Max(bestGold, session.Combat.EstimatedKillsPerHour * CombatManager.GoldFor(enemy));
                    }
                xp += bestXp / 3;
                gold += bestGold / 3;
            }
            return (xp, gold);
        }

        [Test] public void TheLobbyPromisesExactlyWhatAWinPays() => Cases.Run(this);
        private void TheLobbyPromisesExactlyWhatAWinPays([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var boss = RaidCatalog.Bosses[index];
            for (int level = boss.MinimumLevel; level <= XpTable.MaxLevel; level++)
            {
                var paid = Roll(boss, true, 1, level);
                long style = paid.Xp.Single(x => x.skillId == "magic").xp, defence = paid.Xp.Single(x => x.skillId == "defence").xp;
                string text = Pachari.UI.RaidView.WinText(boss, level);
                StringAssert.Contains($"{paid.Gold:N0} gold", text);
                if (style < 1_000_000) StringAssert.Contains($"{style:N0} combat XP", text);
                if (defence < 1_000_000) StringAssert.Contains($"{defence:N0} Defense XP", text);
                bool other = paid.Gold != boss.Gold || style != boss.Xp;
                Assert.AreEqual(other, text.Contains("so you get"), $"level {level}: it says why it is less, or more, and only then");
            }
        }

        /// <summary>Cinderhorn's XP grows by 13 percent for each level from 70 to 90, Nightmaw's by 4 from 90 on. Nothing else does: no gold, no other boss, and nobody below the level of the boss gets more.</summary>
        [Test]
        public void TheXpOfCinderhornAndNightmawGrowsAboveTheirLevelAndNothingElse()
        {
            foreach (var boss in RaidCatalog.Bosses)
                for (int level = boss.MinimumLevel; level <= XpTable.MaxLevel; level++)
                {
                    string where = $"{boss.Id} at {level}";
                    var (gold, xp) = RaidRewards.WinPay(boss, level);
                    double share = RaidRewards.LevelShare(level, boss.Level), before = boss.Xp * share * Math.Pow(.93, Math.Max(0, boss.Level - level));
                    double grown = boss.Id == "cinderhorn" && level > 70 ? Math.Pow(1.13, Math.Min(level, 90) - 70) : boss.Id == "nightmaw" && level > 90 ? Math.Pow(1.04, level - 90) : 1;
                    Assert.AreEqual(boss.Gold * share, gold, .001, where);
                    Assert.AreEqual(before * grown, xp, xp * 1e-9, where);
                    if (level <= boss.Level) Assert.AreEqual(before, xp, where);
                    if (level > boss.MinimumLevel && level <= boss.Level) Assert.Greater(xp, RaidRewards.WinPay(boss, level - 1).xp, where);
                }
        }

        /// <summary>The XP grows with the class that gets it. Who goes as a class that is still below the boss gets what they always got, however strong they are as another.</summary>
        [Test]
        public void AStrongKnightDoesNotRaiseALowMageWithIt()
        {
            foreach (var (id, best) in new[] { ("cinderhorn", 90), ("nightmaw", 99) })
            {
                var boss = RaidCatalog.Find(id);
                (long mage, long defence, long gold) Pay(int mage)
                {
                    var result = new RaidResult { Boss = boss, Won = true };
                    RaidRewards.Roll(result, 1, best, Magic, Database(), new System.Random(1), classLevel: style => style == "magic" ? mage : best);
                    var promised = RaidRewards.WinPay(boss, best, mage);
                    Assert.AreEqual(promised.xp, result.Xp.Single(x => x.skillId == "magic").xp, .51, "the lobby promises the same");
                    return (result.Xp.Single(x => x.skillId == "magic").xp, result.Xp.Single(x => x.skillId == "defence").xp, result.Gold);
                }
                var low = Pay(boss.Level - 30);
                Assert.AreEqual(boss.Xp * RaidRewards.LevelShare(best, boss.Level), low.mage, 1);
                Assert.AreEqual(low, Pay(boss.Level), "no more than at the level of the boss");
                var high = Pay(best);
                Assert.Greater(high.mage, low.mage * 1.4);
                Assert.AreEqual(high.mage / (double)low.mage, high.defence / (double)low.defence, .001, "Defense learns its part of it, as in every fight");
                Assert.AreEqual(low.gold, high.gold);
            }
        }

        [Test]
        public void WhoStandsAboveCinderhornIsToldWhatItPaysThem()
        {
            var boss = RaidCatalog.Find("cinderhorn");
            StringAssert.DoesNotContain("so you get", Pachari.UI.RaidView.WinText(boss, 70));
            StringAssert.Contains("You are 1 level above it, so you get more XP.", Pachari.UI.RaidView.WinText(boss, 71));
            string text = Pachari.UI.RaidView.WinText(boss, 80);
            StringAssert.Contains("33,000 gold", text);
            StringAssert.Contains("814,696 combat XP", text);
            StringAssert.Contains("You are 10 levels above it, so you get more XP.", text);
            StringAssert.Contains("You are 14 levels above it, so you get more XP and less gold. The shards and the gear stay the same.", Pachari.UI.RaidView.WinText(boss, 84));
            StringAssert.Contains("You are 3 levels below it, so you get 80% of the XP.", Pachari.UI.RaidView.WinText(boss, 67));

            string Mage(int best, int mage) => Pachari.UI.RaidView.WinText(boss, best, classLevel: mage);
            StringAssert.Contains("You are 2 levels above it, so you get more XP.", Mage(80, 72));
            StringAssert.Contains("240,000 combat XP", Mage(80, 50));
            StringAssert.DoesNotContain("so you get", Mage(80, 50));
            StringAssert.Contains("You are 14 levels above it, so you get 96% of the gold and XP. The shards and the gear stay the same.", Mage(84, 50));
            StringAssert.Contains("You are 14 levels above it, so you get more XP and less gold.", Mage(84, 72));
            // So far above it that the growth of a class that is hardly over its level does not make up for it.
            Assert.Less(RaidRewards.WinPay(boss, 99, 71).xp, boss.Xp);
            StringAssert.DoesNotContain("more XP", Mage(99, 71));
        }

        /// <summary>Between two bosses no weekend at a raid is a waste of time any more: Cinderhorn stays near the best area, and never pays more than about twice as much.</summary>
        [Test] public void CinderhornKeepsUpWithTheAreasUntilNightmaw() => Cases.Run(this);
        private void CinderhornKeepsUpWithTheAreasUntilNightmaw([Values(72, 74, 76, 78, 80, 82, 84, 86, 88)] int level)
        {
            double ratio = RaidRewards.WinPay(RaidCatalog.Find("cinderhorn"), level).xp / (BestAreas(Database(), level).xp * 13 / 60);
            Assert.That(ratio, Is.InRange(.9, 2.2), $"{ratio:0.00} times the best area at {level}");
        }

        [Test]
        public void ALevelSixtyPlayerIsToldWhatMirejawReallyPaid()
        {
            // In the playtest the page promised the whole reward to a player far above the boss.
            string text = Pachari.UI.RaidView.WinText(RaidCatalog.Bosses[0], 60);
            StringAssert.Contains("3,289 gold", text);
            StringAssert.Contains("16,000 combat XP, 5,600 Defense XP", text);
            StringAssert.Contains("30 levels above it, so you get 44%", text);
        }

        private static string BestMade(SkillDatabase db, int level, Func<ItemDefinition, bool> kind) => db.Skills.Where(s => s.Group == SkillGroup.Crafting).SelectMany(s => s.Actions)
            .Where(a => a?.Item != null && a.Category != "Relics" && a.Item.RequiredSkillLevel <= level && kind(a.Item)).Select(a => a.Item)
            .OrderByDescending(i => i.RequiredSkillLevel).ThenByDescending(i => i.CombatPower + i.AmmoDamagePercent).First().Id;

        [Test] public void RaidGearIsBetterThanCraftedGearOfItsLevel() => Cases.Run(this);
        private void RaidGearIsBetterThanCraftedGearOfItsLevel([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[index];
            var session = RaidSimulation.Crafted(db, boss.Level);
            double Most() => RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(db, boss);
            double Dps(string style)
            {
                var me = new RaidFighter(session, db, boss, 1, style, new System.Random(1));
                for (int i = 0; i < 5000; i++) me.Tick(2, new RaidMoment(boss.Foe(0, boss.Level), 1, 0));
                return me.Damage;
            }
            var strong = boss.With(boss.HealthPerPlayer, 300).Foe(0, boss.Level); // big blows, so that rounding does not count
            double Taken(string style) => session.Combat.IncomingDamageFrom(strong, style);
            double most = Most();
            foreach (string id in boss.GearIds)
            {
                var item = db.FindItem(id);
                Assert.AreEqual(boss.Level, item.RequiredSkillLevel, id);
                string skill = item.EquipmentSkillId, old = session.Equipment.GetItemId(skill, item.EquipmentSlot);
                void Wear(string itemId)
                {
                    session.Equipment.Unequip(skill, item.EquipmentSlot, session.Inventory);
                    if (itemId != null) Assert.IsTrue(session.Equipment.Restore(skill, item.EquipmentSlot, itemId, db, boss.Level), itemId);
                }
                void Beside(string owner, EquipmentSlot slot, string itemId)
                {
                    session.Equipment.Unequip(owner, slot, session.Inventory);
                    if (itemId == null) return;
                    Assert.IsTrue(session.Equipment.Restore(owner, slot, itemId, db, boss.Level), itemId);
                    if (slot == EquipmentSlot.Ammo) session.Inventory.Set(itemId, 1000000);
                }
                if (RaidFighter.Styles.Contains(skill))
                {
                    // Each is compared with what is made of its own kind: a greatsword, a crossbow with bolts, a wand with a book.
                    string shield = session.Equipment.GetItemId("defence", EquipmentSlot.Tool), arrows = session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo);
                    if (item.IsHeavy()) Assert.IsTrue(GreatswordTests.TakeUp(session, db, boss.Level));
                    if (item.IsSpear()) { Beside("defence", EquipmentSlot.Tool, null); Wear(BestMade(db, boss.Level, i => i.IsSpear())); }
                    if (item.IsCrossbow) { Wear(BestMade(db, boss.Level, i => i.IsCrossbow)); Beside("ranged", EquipmentSlot.Ammo, BestMade(db, boss.Level, i => i.IsBoltAmmo)); }
                    if (item.IsWand()) { Wear(BestMade(db, boss.Level, i => i.IsWand())); Beside("magic", EquipmentSlot.Book, BestMade(db, boss.Level, i => i.IsSpellBook())); }
                    double before = Dps(skill);
                    Wear(id);
                    // Since December 2026 a raid weapon has the speed of the found weapons, and none is weaker than one that a player finds alone up to its level (WeaponPeersTests): it used to be 1.08 to 1.13.
                    Assert.That(Dps(skill) / before, Is.InRange(1.08, 1.25), id);
                    if (item.IsTwoHanded() && skill == "melee") session.Equipment.Restore("defence", EquipmentSlot.Tool, shield, db, boss.Level);
                    if (item.IsCrossbow) Beside("ranged", EquipmentSlot.Ammo, arrows);
                    if (item.IsWand()) Beside("magic", EquipmentSlot.Book, null);
                }
                else
                {
                    // A shield is for knights only.
                    var styles = item.IsShield ? new[] { "melee" } : RaidFighter.Styles;
                    var before = styles.Select(s => Dps(s) / Taken(s)).ToList();
                    Wear(id);
                    double better = styles.Select((s, i) => Dps(s) / Taken(s) / before[i]).Average();
                    // No necklace is made below level 55, so the charm of level 50 is worth more against nothing.
                    Assert.That(better, Is.InRange(1.05, id == "tidemother_charm" ? 1.35 : 1.13), id);
                }
                Wear(old);
            }
            Assert.AreEqual(most, Most(), .001);
        }

        [Test]
        public void EveryWinGivesShardsAndSometimesGearAndALossAPittanceAtMost()
        {
            var boss = RaidCatalog.Find("cinderhorn");
            int gear = 0;
            for (int seed = 0; seed < 2000; seed++)
            {
                var win = Roll(boss, true, 1, 70, seed);
                Assert.That(win.Loot[0].count, Is.InRange(1, 3));
                Assert.AreEqual(boss.ShardId, win.Loot[0].item.Id);
                if (win.Loot.Count > 1) { gear++; CollectionAssert.Contains(boss.GearIds, win.Loot[1].item.Id); }
            }
            Assert.That(gear / 20.0, Is.InRange(boss.GearDropPercent - 1.5, boss.GearDropPercent + 1.5), "percent");

            Assert.AreEqual(RaidCatalog.LostShare, RaidRewards.Share(false, 5000, 5000));
            Assert.AreEqual(RaidCatalog.LostShare / 2, RaidRewards.Share(false, 2500, 5000));
            Assert.AreEqual(1, RaidRewards.Share(true, 1250, 5000), "a quarter of an even part is enough");
            Assert.AreEqual(.4, RaidRewards.Share(true, 500, 5000), .001);
            var lost = Roll(boss, false, RaidCatalog.LostShare, 70);
            Assert.AreEqual(boss.Gold * RaidCatalog.LostShare, lost.Gold, 1);
            Assert.AreEqual(boss.Xp * RaidCatalog.LostShare, lost.Xp.Single(x => x.skillId == "magic").xp);
            Assert.AreEqual(boss.Xp * RaidCatalog.LostShare * GuardRules.DefenceXpPercent(Stance.Attack) / 100, lost.Xp.Single(x => x.skillId == "defence").xp);
            Assert.IsEmpty(lost.Loot);
            Assert.Less(Roll(boss, true, 1, 55).Xp[0].xp, boss.Xp * .4, "a low player isn't carried up");
        }

        [Test]
        public void TwentyShardsMakeAPieceAlsoWithAFullBank()
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "Maker", DateTime.UtcNow, db);
            var boss = RaidCatalog.Bosses[0];
            session.Inventory.Set(boss.ShardId, 19);
            Assert.IsFalse(session.Raids.CanMake(boss.GearIds[0]));
            Assert.IsFalse(session.Raids.Make(boss.GearIds[0]));
            session.Inventory.Set(boss.ShardId, 20);
            Assert.IsTrue(session.Raids.Make(boss.GearIds[0]));
            Assert.AreEqual(0, session.Inventory.Count(boss.ShardId));
            Assert.AreEqual(1, session.Inventory.Count(boss.GearIds[0]));

            session.Inventory.Set(boss.ShardId, 45);
            foreach (var item in db.AllItems.Where(i => !boss.GearIds.Contains(i.Id)))
                if (session.Inventory.CanAdd(item.Id)) session.Inventory.Add(item.Id, 1);
            Assert.IsFalse(session.Inventory.CanAdd(boss.GearIds[1]));
            Assert.IsFalse(session.Raids.Make(boss.GearIds[1]));
            Assert.GreaterOrEqual(session.Inventory.Count(boss.ShardId), 45, "nothing is lost");
            session.Inventory.Set(boss.ShardId, 20);
            Assert.IsTrue(session.Raids.Make(boss.GearIds[1]), "the shards make room");
        }

        [Test]
        public void ShardsCanBeUsedAloneButNotWhileLocked()
        {
            var session = GameSession.CreateNew(0, "Alone", DateTime.UtcNow, Database());
            var boss = RaidCatalog.Find("cinderhorn");
            StringAssert.Contains("You have 0", session.Raids.WhyNotMake(boss.GearIds[0]));
            session.Inventory.Set(boss.ShardId, 25);
            session.Inventory.Marks.SetLocked(boss.ShardId, true);
            StringAssert.Contains("locked", session.Raids.WhyNotMake(boss.GearIds[0]));
            Assert.IsFalse(session.Raids.Make(boss.GearIds[0]));
            session.Inventory.Marks.SetLocked(boss.ShardId, false);
            Assert.IsNull(session.Raids.WhyNotMake(boss.GearIds[0]));
            Assert.IsTrue(session.Raids.Make(boss.GearIds[0]), "no camp and no open raid is needed");
            Assert.AreEqual(5, session.Inventory.Count(boss.ShardId));
        }

        [Test]
        public void TrophiesHelpGatheringAndCraftingOnlyAndAreSaved()
        {
            var session = GameSession.CreateNew(0, "Trophies", DateTime.UtcNow, Database());
            int mining = session.ExtraXpBonusPercent("mining");
            var data = session.ToSaveData(DateTime.UtcNow);
            data.raidTrophies.AddRange(new[] { "mirejaw", "nightmaw", "mirejaw", "someone_else" });
            data.raidGifts.Add(new RaidGiftLine { boss = "someone_else", item = "stone", name = "X", count = 5 });
            data.raidGifts.Add(new RaidGiftLine { boss = "mirejaw", item = "stone", name = "X", count = 5 });
            session = GameSession.FromSave(0, data, Database());
            Assert.IsEmpty(session.Raids.Board.gifts, "lines this version doesn't know are dropped");
            Assert.AreEqual(2, session.Raids.TrophyCount);
            Assert.AreEqual(mining + 2, session.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(2, session.Raids.XpBonusFor("smithing"));
            foreach (string skill in CombatSkills.Ids.Append("farming")) Assert.AreEqual(0, session.Raids.XpBonusFor(skill), skill);
            Assert.AreEqual(2, Reload(session).Raids.TrophyCount);
        }

        [Test]
        public void SuppliesStayWithTheHostsProfileAndOldSavesStillOpen()
        {
            var session = GameSession.CreateNew(0, "Host", DateTime.UtcNow, Database());
            var boss = RaidCatalog.Bosses[1];
            string item = boss.Supplies[0].ItemId;
            session.Inventory.Add(item, 30);
            Assert.IsTrue(session.Raids.Give(boss, item, 30), "a player alone can stock up early");
            Assert.AreEqual(0, session.Inventory.Count(item));
            session.Raids.Choose(boss.Id);
            var again = Reload(session);
            Assert.AreEqual(30, again.Raids.Stocked(boss, item));
            Assert.AreEqual(boss, again.Raids.Chosen);
            Assert.AreEqual("Host", again.Raids.Board.gifts.Single().name);

            // A save from before raids has none of the fields.
            var old = JsonUtility.FromJson<SaveData>(System.Text.RegularExpressions.Regex.Replace(
                JsonUtility.ToJson(GameSession.CreateNew(0, "Old", DateTime.UtcNow, Database()).ToSaveData(DateTime.UtcNow)),
                "\"raid[A-Za-z]+\":(\\{[^}]*\\}|\\[[^\\]]*\\]|\"[^\"]*\"|[^,}]*),?", ""));
            var loaded = GameSession.FromSave(0, old, Database());
            Assert.AreEqual("Old", loaded.ProfileName);
            Assert.AreEqual(RaidCatalog.Bosses[0], loaded.Raids.Chosen);
            Assert.AreEqual(0, loaded.Raids.TrophyCount);
            old.raidStock = null; old.raidTrophies = null; old.raidFoughtGiants = null; old.raidGifts = null; old.raidGiantParts = null; old.raidOwed = null; old.raidInUse = null;
            Assert.AreEqual("Old", GameSession.FromSave(0, old, Database()).ProfileName);
        }

        [Test]
        public void TheItemLibrarySaysWhereRaidItemsComeFrom()
        {
            var db = Database();
            Assert.AreEqual(NewMauls.IsOn ? 44 : 43, RaidCatalog.RewardItems(db).Count());
            foreach (var item in RaidCatalog.RewardItems(db))
            {
                Assert.IsNotNull(item.Icon, item.Id);
                string said = string.Join("\n", ItemCatalog.GetProvenance(item, db).SelectMany(s => s.Lines));
                StringAssert.Contains("weekend raid", said, item.Id);
                Assert.IsNull(ShopCatalog.FindOffer(item.Id, db), item.Id);
            }
            Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Raids/" + RaidCatalog.Giant.Id));
        }

        [Test]
        public void ALostRaidPaysALittleAndNeverMoreThanItsSuppliesCost()
        {
            var db = Database();
            foreach (var boss in RaidCatalog.Bosses.Where(b => !b.IsGiant && !b.IsDungeon))
            {
                var lost = new RaidResult { Boss = boss, Won = false };
                RaidRewards.Roll(lost, RaidRewards.Share(false, boss.HealthPerPlayer, boss.HealthPerPlayer), boss.Level, s => s == "melee" ? 1 : 0, db, new System.Random(1));
                var won = new RaidResult { Boss = boss, Won = true };
                RaidRewards.Roll(won, 1, boss.Level, s => s == "melee" ? 1 : 0, db, new System.Random(1));
                Assert.Greater(lost.Gold, 0, boss.Id);
                Assert.LessOrEqual(lost.Gold, RaidRewards.SuppliesCost(boss, db), boss.Id);
                // A win pays twice the best area for its time, so a tenth of it is a fifth of normal fighting.
                Assert.LessOrEqual(lost.Gold, won.Gold * .11, boss.Id);
                Assert.LessOrEqual(lost.Xp.Sum(x => x.xp), won.Xp.Sum(x => x.xp) * .11, boss.Id);
            }
        }

        /// <summary>The disk is full while the giant falls: if the game ends now, the player has nothing, so the host must still have the reward for them.</summary>
        [Test]
        public void TheHostOnlyHearsThatAGiantIsPaidOnceTheRewardIsOnTheDisk()
        {
            var data = RaidSimulation.Crafted(Database(), 30).ToSaveData(DateTime.UtcNow);
            data.raidFoughtGiants.Add(new RaidFoughtGiant { giant = 111, damage = RaidCatalog.GiantPool(30) });
            var session = GameSession.FromSave(0, data, Database());
            var raids = session.Raids;
            bool diskFull = true;
            int told = 0;
            raids.SaveNow = () => !diskFull;
            raids.Send = (_, kind, _) => { if (kind == "paid") told++; };
            raids.SetCamp(false, 2, 1, new[] { (1UL, "Host"), (2UL, "Guest") });
            long gold = session.Gold;
            void HostSays() // every few seconds, for as long as the reward stands in its book
            {
                raids.HearBoard(new RaidBoard { boss = RaidCatalog.Bosses[0].Id, owed = { new RaidOwedLine { player = "2", giant = 111, level = 30 } } });
                raids.Tick(1);
                raids.CloseResult();
                raids.Tick(1);
            }

            for (int i = 0; i < 3; i++) HostSays();
            Assert.AreEqual(gold + RaidCatalog.GiantGold(30), session.Gold, "paid at once, and once");
            Assert.AreEqual(0, told);
            diskFull = false;
            HostSays();
            Assert.AreEqual(1, told);
            Assert.AreEqual(gold + RaidCatalog.GiantGold(30), session.Gold);
        }

        [Test]
        public void AMealPaysMoreXpForTheHitsItWasThereFor()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[2];
            var session = RaidSimulation.Crafted(db, boss.Level);
            var me = new RaidFighter(session, db, boss, 1, "melee", new System.Random(5));
            void Fight(double seconds) { for (double t = 0; t < seconds; t += .25) me.Tick(.25f, new RaidMoment(boss.Foe(0, boss.Level), 1, 0)); }
            Fight(300);
            Assert.AreEqual(0, me.MealXpWith("melee"));
            session.Inventory.Add("cooked_swordfish", 1);
            Assert.IsTrue(session.ConsumeFood("cooked_swordfish", db));
            Fight(300);
            double meal = me.MealXpWith("melee");
            Assert.That(meal, Is.EqualTo(3.5).Within(.3), "7% for about half of the damage");
            RaidResult Paid(Func<string, double> mealXp)
            {
                var result = new RaidResult { Boss = boss, Won = true };
                RaidRewards.Roll(result, 1, boss.Level, me.DamageWith, db, new System.Random(3), me.PartStanding, mealXp);
                return result;
            }
            long Of(RaidResult result, string skill) => result.Xp.Single(x => x.skillId == skill).xp;
            var (plain, fed) = (Paid(null), Paid(me.MealXpWith));
            Assert.That(Of(fed, "melee") / (double)Of(plain, "melee"), Is.EqualTo(1 + meal / 100).Within(.0005));
            Assert.AreEqual(Of(plain, "defence"), Of(fed, "defence"), "it is a meal for knights");
            Assert.AreEqual(plain.Gold, fed.Gold);
        }
    }
}
