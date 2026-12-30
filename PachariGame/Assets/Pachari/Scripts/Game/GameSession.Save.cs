using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The way of a profile into a save and out of it again, and the first things a new profile gets.</summary>
    public partial class GameSession
    {
        public const string StarterPotionId = "tiny_health_potion";
        public const int StarterPotionCount = 25;

        public static GameSession CreateNew(int slot, string profileName, DateTime nowUtc, SkillDatabase database = null)
        {
            var session = new GameSession(slot, profileName, nowUtc, database);
            if (slot >= 0) StoryNames.For(session); // not the made-up friends of a test party
            session.Guide.Start(); // only new profiles get the beginner tips
            var farming = database?.Get("farming");
            var starterCrop = farming?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
            if (starterCrop?.SeedItem != null) session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            var potatoCrop = farming?.Crops.FirstOrDefault(c => c != null && c.Id == "potato");
            if (potatoCrop?.SeedItem != null) session.Inventory.Add(potatoCrop.SeedItem.Id, 5);
            // Some healing to start with, already in the potion slot, so the first fights are not a one-way trip.
            var starterPotion = database?.FindItem(StarterPotionId);
            if (starterPotion != null && session.Inventory.Add(starterPotion.Id, StarterPotionCount))
                session.Equipment.TryEquip("combat", EquipmentSlot.Potion, starterPotion, session.Inventory);
            return session;
        }

        public static GameSession FromSave(int slot, SaveData data, SkillDatabase database)
        {
            ArrowCount.TenOfEach(data, database);
            var session = new GameSession(slot, data.profileName, data.CreatedUtc, database, data.farmingPlots);
            StoryNames.For(session);
            session.TimeMark.Restore(data.lastSavedUtcTicks);
            session.Farming.OldRule = !data.cropsWait;
            if (!data.cropsWait && session.Farming.HasGrowingPlots) session.LoadNotes.Add(FarmingNotices.CropsWaitNow);
            session.Farming.KeepForLater = session.Trade.GiveBack;
            session.Farming.RestoreTimes(data.lastSavedUtcTicks, data.clockMarkUtcTicks);
            if (!string.IsNullOrEmpty(data.profileId)) session.ProfileId = data.profileId;
            if (data.writtenBy != null) session.writtenBy = new List<SaveWriterEntry>(data.writtenBy);
            session.Gold = Math.Max(0, data.gold);
            session.Statistics.Restore(data.statistics);
            session.RestoreFoodBuff(data);
            session.Wardrobe.Restore(data.ownedLooks, data.wornOutfit, data.wornDye);
            session.Tools.Restore(session.UpgradesNow(data), database, data.potionLimitLess); // before the items: it says how big the bank is
            session.FitBank();
            if (BankSpace.OldGoldSpent(data.extraBankSlots, data.toolUpgradeIds) is > 0 and var paidBack)
            {
                session.GiveGold(paidBack);
                session.LoadNotes.Add($"Bank space is new: your bank has {session.Inventory.Capacity} slots now, and gathering and crafting skills give you more in the Shop. Your old slots were paid back: {paidBack:N0} gold.");
            }
            if (data.skills != null) foreach (var entry in data.skills) session.Skills.SetXp(entry.id, entry.xp);
            // Before anything asks what is open: the job that ran must go on, and the time away with it.
            if (!data.craftLevelsKnown) session.Skills.KeepOpenRecipes();
            foreach (string id in data.keptRecipes ?? new List<string>()) session.Skills.KeepRecipe(id);
            session.Skills.KeepOpenWaters();
            if (session.Skills.KeepOpenStaffs(database?.Get("runecarving")) && (session.Skills.GetXp("woodworking") > 0 || session.Skills.GetXp("magic") > 0)) session.LoadNotes.Add(RunecarvingNote);
            if (data.items != null)
            {
                foreach (var entry in data.items)
                {
                    if (ReplacedItems.Contains(entry.id)) continue; // below, so nothing overwrites them
                    // Retired materials and gear are sold on load for what they were worth.
                    if (RetiredItems.Contains(entry.id) && database?.FindItem(entry.id) == null)
                        session.SellRetired(entry.id, entry.count);
                    else session.Inventory.Set(entry.id, entry.count);
                }
                foreach (var entry in data.items)
                    if (ReplacedItems.TryGet(entry.id, out var now))
                        session.Inventory.Set(now.id, session.Inventory.Count(now.id) + Math.Max(0, entry.count) * now.count);
            }
            if (data.combatRecords != null)
                foreach (var record in data.combatRecords)
                    if (!string.IsNullOrEmpty(record.id)) session.Combat.Records[record.id] = record.count;
            if (data.pendingCombatLoot != null)
                foreach (var entry in data.pendingCombatLoot)
                {
                    var (id, each) = ReplacedItems.TryGet(entry.id, out var now) ? now : (entry.id, 1);
                    if (database?.FindItem(id) is { } item) session.Combat.RestoreLoot(item, (int)Math.Min(int.MaxValue, entry.count * each));
                    else session.Trade.GiveBack(entry.id, entry.count); // not a loot item any more: paid out or banked like the rest
                }
            session.RestoreEarnedSkillMastery(data.permanentSkillUpgradeIds);
            var nowUtc = session.TimeMark.Observe(DateTime.UtcNow);
            double awaySeconds = data.lastSavedUtcTicks > 0 ? Math.Max(0, (nowUtc - data.AwaySince(nowUtc)).TotalSeconds) : 0;
            session.Goals.Restore(data, awaySeconds);
            // Surges are session-only. Ignore legacy saved effects during offline catch-up.
            var secondRings = new List<string>();
            if (data.equipment != null)
                foreach (var entry in data.equipment)
                {
                    string itemId = ReplacedItems.TryGet(entry.itemId, out var now) ? now.id : entry.itemId;
                    var item = database?.FindItem(itemId);
                    // Old profiles stored both plate and leather under Defence. Map the item to its
                    // class loadout and apply the current equip gate before restoring it.
                    string owner = entry.skillId == "defence" && item?.ArmourStyle != null
                        ? item.ArmourStyle : entry.skillId;
                    int level = session.Combat.WornLevel(owner, item);
                    if (session.Equipment.Restore(owner, entry.slot, itemId, database, level)) continue;
                    if (RetiredItems.Contains(itemId) && item == null)
                    {
                        session.SellRetired(itemId, 1);
                        continue;
                    }
                    if (entry.slot == EquipmentSlot.Potion || entry.slot == EquipmentSlot.Bait || entry.slot == EquipmentSlot.Ammo) // a pick of which stack to use, not an item
                    {
                        if (session.IsFromLater(itemId)) session.laterPicks.Add(entry);
                        continue;
                    }
                    if (string.IsNullOrEmpty(itemId)) continue;
                    // What is worn is not in the bank. So whatever cannot be worn goes there, also a piece this game does not know: it waits there under its id.
                    session.Inventory.Set(itemId, session.Inventory.Count(itemId) + 1);
                    // Old saves may contain level-gated gear that was equipped before the requirement existed.
                    if (item != null && item.Fits(owner, entry.slot))
                    {
                        if (session.Equipment.WearsOnOtherFinger(owner, entry.slot, item.Id))
                        {
                            if (!secondRings.Contains(item.DisplayName)) secondRings.Add(item.DisplayName);
                            continue;
                        }
                        string needs = CombatManager.EquipmentLevelSkill(owner, item);
                        session.LoadNotes.Add($"Your {item.DisplayName} needs {database.Get(needs)?.DisplayName ?? needs} level {item.RequiredSkillLevel}, so it is in your bank now.");
                    }
                }
            if (!data.craftLevelsKnown) session.Combat.KeepWornShield();
            if (secondRings.Count > 0) session.LoadNotes.Add($"Each ring is worn once now. Your second rings are in your bank: {string.Join(", ", secondRings)}.");
            if (!data.armourByStyleTold && session.Combat.WearsAboveLevel) session.LoadNotes.Add(ArmourByStyleNote);
            if (!data.stancesTold && session.Skills.GetLevel("defence") >= GuardRules.ToldFrom) session.LoadNotes.Add(GuardRules.Note);
            if (!data.damageTypesTold && CombatSkills.Ids.Any(id => session.Skills.GetXp(id) > 0)) session.LoadNotes.Add(CombatManager.TypesNote);
            if (EnemiesDodge.IsOn && !data.dodgeTold && CombatSkills.Ids.Any(id => session.Skills.GetXp(id) > 0)) session.LoadNotes.Add(CombatManager.DodgeNote);
            session.LoadNotes.AddRange(session.Combat.TidyHands());
            // A mark goes with the item when its name was replaced. Only the names of what was sold for good are dropped.
            List<string> MarkedNow(List<string> ids) => ids?.Select(ReplacedItems.NameNow)
                .Where(id => database == null || database.FindItem(id) != null || session.IsFromLater(id)).ToList();
            session.Inventory.Marks.Restore(MarkedNow(data.lockedItemIds), MarkedNow(data.autoSellItemIds));
            session.Guide.Restore(data.guideOn, data.guideStep, data.guideTip);
            session.Quests.Restore(data.quests, data.storyFrom, data.storyPlan);
            bool isOldStory = data.storyPlan < QuestJournal.TwelveActs;
            session.Quests.RestoreActNews(isOldStory ? QuestJournal.ActNow(data.actNews) : data.actNews);
            session.Quests.RestoreLastAct(data.lastActWaits);
            if (isOldStory && session.Quests.IsActFinished(1))
                session.LoadNotes.Add("The main story is longer now: twelve acts. You go on after the last boss you beat, and all you finished stays finished. Your journal tells it from the beginning.");
            session.Town.Restore(data.town);
            if (session.Town.RestoreDonations(data.townDonations) is > 0 and var sigils)
            {
                session.Trade.GiveBack(TownNeeds.Sigil, sigils);
                session.LoadNotes.Add($"The town needs fewer Hobgoblin Sigils now, so you got {sigils:N0} back.");
            }
            if (session.Town.GiftsConverted) session.LoadNotes.Add("The town asks for other goods now. What you gave counts in full.");
            session.RestoreContent(data);
            session.Raids.Restore(data);
            session.Tower.Restore(data);
            session.TellWhatWasCutShort(data);
            session.CatchUpLate();
            session.Trade.Restore(data);
            session.Farming.RestoreYieldLeftover(data.farmingYieldLeftover);
            session.Farming.PlotsTold = data.farmPlotsTold;
            session.RestoreAlchemy(data);
            if (data.version < 10) session.Farming.DropOldSurgeSpeed();
            if (data.version < 9)
            {
                var starterCrop = database?.Get("farming")?.Crops.FirstOrDefault(c => c != null && c.Id == "wheat");
                if (starterCrop?.SeedItem != null && session.Inventory.Count(starterCrop.SeedItem.Id) == 0 && session.Inventory.CanAdd(starterCrop.SeedItem.Id))
                    session.Inventory.Add(starterCrop.SeedItem.Id, 10);
            }
            if (data.statistics == null || data.version < SaveData.StatisticsVersion) session.SeedLegacyStatistics();
            var action = database != null ? database.FindAction(data.currentActionId) ?? ReplacementFor(data.currentActionId, database) : null;
            session.SupplyOldBrew(data, action, awaySeconds);
            session.SupplyOldJob(data, action, awaySeconds);
            if (action != null) session.Runner.TryResume(action, data.actionElapsed);
            // An area or dungeon fight carries on from where it stopped.
            session.RestoreAmmo(data);
            session.Combat.RestoreHealth(data);
            session.Combat.RestoreFight(data);
            session.RestoreComfort(data);
            session.Merchant.Restore(data, awaySeconds);
            session.TellNewFightNumbers(data);
            session.NoteWhatIsOwned(data);
            if (session.goldForBooks > 0) session.LoadNotes.Add(RetiredItems.BooksNote(session.goldForBooks));
            return session;
        }

        /// <summary>Told once, to a save from before Runecarving. The words are a first proposal.</summary>
        internal const string RunecarvingNote = "New skill: Runecarving! Runes, staffs and wands are made there now. You start at level 1, and every recipe you already knew stays open. Until you reach its level, it gives only a little XP.";

        /// <summary>
        /// An id this game does not know and never had: the save was written by a game that has more, or by one where a switch was on. What has such an id
        /// is never dropped. It stays in the save as it is, so that it is there again once the game knows it.
        /// </summary>
        internal bool IsFromLater(string itemId) => !string.IsNullOrEmpty(itemId) && skillDatabase?.FindItem(itemId) == null && !RetiredItems.Contains(itemId);

        // Which potion, bait or arrows to use, where this game does not know them. Written back for as long as nothing else is picked there.
        private readonly List<EquipmentEntry> laterPicks = new();

        /// <summary>
        /// Older versions did not write down everything the player found. What the save itself still tells of is noted now, so
        /// that selling it does not make it unknown again.
        /// </summary>
        private void NoteWhatIsOwned(SaveData data)
        {
            void Had(string id)
            {
                id = ReplacedItems.NameNow(id ?? "");
                if (skillDatabase?.FindItem(id) != null) Statistics.RecordFound(id);
            }
            foreach (var (id, _) in Inventory.All) Had(id);
            foreach (var worn in Equipment.All) Had(worn.itemId);
            if (data.soldLately != null) foreach (var sale in data.soldLately) Had(sale?.itemId);
            if (data.gearSets != null) foreach (var set in data.gearSets) if (set?.pieces != null) foreach (var piece in set.pieces) Had(piece.itemId);
        }

        private string leftDungeonAtClose = "";
        private string GroupDungeonName => Raids.Fighter?.Boss is { IsDungeon: true } dungeon ? dungeon.Name : null;

        /// <summary>Called right before the game lets go of the camp, which ends a dungeon with friends: the last save still names it.</summary>
        internal void NoteGroupDungeon() => leftDungeonAtClose = GroupDungeonName ?? leftDungeonAtClose;

        // A dungeon with friends and a climb in the tower end when the game is closed: the next start says so, and what was kept.
        private void TellWhatWasCutShort(SaveData data)
        {
            if (!string.IsNullOrEmpty(data.closedInDungeon))
                LoadNotes.Add($"The game was closed or the PC slept while you were in {ItemCatalog.DungeonInText(data.closedInDungeon)} with your friends, so you left that fight. It paid you nothing, and you lost nothing but the potions you drank.");
            if (data.closedInTower)
                LoadNotes.Add("The game was closed or the PC slept during your climb in the Endless Tower, so that climb is over. " + (data.closedAfterFloors == 0 ? "You had not beaten a floor yet, and you lost nothing."
                    : $"You keep the gold, the XP and the rewards of the {(data.closedAfterFloors == 1 ? "floor" : $"{data.closedAfterFloors} floors")} you beat."));
        }

        private void SeedLegacyStatistics()
        {
            foreach (var (id, _) in Inventory.All) Statistics.RecordFound(id);
            foreach (var entry in Equipment.All) Statistics.RecordFound(entry.itemId, entry.skillId);
            foreach (var pending in Combat.PendingLoot) Statistics.RecordFound(pending.item.Id, "combat");
            if (skillDatabase == null) return;

            foreach (var plot in Farming.AllPlots)
            {
                var seed = Farming.GetCrop(plot.cropId)?.SeedItem;
                if (seed != null) Statistics.RecordFound(seed.Id, "farming");
            }

            var knownItems = new HashSet<string>(Statistics.FoundItemIds, StringComparer.Ordinal);
            foreach (var skill in skillDatabase.Skills)
            {
                if (skill == null) continue;
                void AttributeOwned(ItemDefinition item)
                {
                    if (item != null && knownItems.Contains(item.Id)) Statistics.RecordFound(item.Id, skill.Id);
                }
                foreach (var action in skill.Actions)
                {
                    if (action == null) continue;
                    AttributeOwned(action.Item);
                    foreach (var drop in action.Byproducts) AttributeOwned(drop.item);
                    foreach (var drop in action.ChanceDrops) AttributeOwned(drop.item);
                    foreach (var table in action.RodTables)
                        foreach (var entry in table.catches) AttributeOwned(entry.item);
                }
                foreach (var crop in skill.Crops)
                {
                    AttributeOwned(crop?.SeedItem);
                    AttributeOwned(crop?.ProduceItem);
                }
            }

            var enemies = skillDatabase.CombatAreas.SelectMany(area => area.Enemies)
                .Concat(skillDatabase.Dungeons.SelectMany(dungeon => dungeon.Waves.Select(wave => wave.Enemy)));
            foreach (var enemyId in enemies.Where(enemy => enemy != null).Select(enemy => enemy.Id).Distinct())
                if (!string.IsNullOrEmpty(enemyId) && Combat.Records.TryGetValue(enemyId, out long kills))
                    Statistics.RecordMonster(enemyId, count: kills);
        }

        /// <summary>
        /// An action a save was running that no longer exists: fishing used to be one action per fish
        /// ("fishing.trout"), and those saves carry on casting with whatever rod is equipped.
        /// </summary>
        internal static SkillAction ReplacementFor(string actionId, SkillDatabase database)
        {
            if (database == null || string.IsNullOrEmpty(actionId)) return null;
            int dot = actionId.IndexOf('.');
            if (dot <= 0) return null;
            // "herbalism.silkgrass" carries on as "herbalism.frostlace".
            if (ReplacedItems.TryGet(actionId.Substring(dot + 1), out var now) &&
                database.FindAction(actionId.Substring(0, dot + 1) + now.id) is { } successor) return successor;
            var skill = database.Get(actionId.Substring(0, dot));
            return skill?.Actions.FirstOrDefault(a => a != null && a.CatchesFromTool);
        }

        /// <summary>
        /// What goods from an older save are now: a renamed item becomes the new one, and a retired one is sold for what it
        /// was worth. False when nothing is left to bank.
        /// </summary>
        internal bool BringUpToDate(ref string itemId, ref long count)
        {
            if (ReplacedItems.TryGet(itemId, out var now)) { itemId = now.id; count *= now.count; }
            if (!RetiredItems.Contains(itemId) || skillDatabase?.FindItem(itemId) != null) return true;
            SellRetired(itemId, count);
            return false;
        }

        // What loading paid for spell books: they are told in one sentence, however many there were and wherever they lay.
        private long goldForBooks;

        private void SellRetired(string itemId, long count)
        {
            long gold = Math.Max(0, count) * RetiredItems.ValueOf(itemId);
            AddGold(gold);
            if (RetiredItems.IsSpellBook(itemId)) goldForBooks += gold;
        }

        /// <summary>The gold of their set, for whoever had not taken it yet.</summary>
        internal void PayForTheBookSet()
        {
            AddGold(RetiredItems.BookSetGold);
            goldForBooks += RetiredItems.BookSetGold;
        }

        private void RestoreEarnedSkillMastery(IEnumerable<string> legacyEarnedIds)
        {
            if (legacyEarnedIds == null || skillDatabase == null) return;
            foreach (string id in legacyEarnedIds)
            {
                var milestone = SkillMasteryCatalog.Find(skillDatabase, id);
                if (milestone == null || !earnedSkillMasteryIds.Add(milestone.Id)) continue;
                AddMasteryBonus(milestone);
            }
        }

        private void RestoreFoodBuff(SaveData data)
        {
            if (data == null || string.IsNullOrEmpty(data.foodBuffSkillId) || data.foodBuffRemainingSeconds <= 0) return;
            var nowUtc = TimeMark.Observe(DateTime.UtcNow);
            double elapsed = data.lastSavedUtcTicks > 0 ? Math.Max(0, (nowUtc - data.AwaySince(nowUtc)).TotalSeconds) : 0;
            var meal = new MealLeft(data.foodBuffSkillId, Math.Max(0, data.foodBuffXpPercent), Math.Max(0, data.foodBuffActionSpeedPercent), data.foodBuffRemainingSeconds);
            mealAtSave = meal;
            SetMeal(meal, meal.Seconds - elapsed);
        }

        /// <summary>A copy of everything, as if it had been saved at this time: opening it pays the time since then.</summary>
        public SaveData SaveDataAsOf(long utcTicks)
        {
            var data = ToSaveData(DateTime.UtcNow);
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = utcTicks;
            return UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(data));
        }

        public SaveData ToSaveData(DateTime nowUtc)
        {
            var data = new SaveData { profileName = ProfileName, profileId = ProfileId, createdUtcTicks = CreatedUtc.Ticks, gold = Gold,
                lastSavedUtcTicks = TimeMark.Observe(nowUtc).Ticks, clockMarkUtcTicks = Math.Max(TimeMark.Ticks, Farming.LatestUtcTicks), currentActionId = Runner.Current != null ? Runner.Current.Id : "",
                writtenBy = writtenBy,
                actionElapsed = Runner.Elapsed, foodBuffSkillId = FoodBuffSkillId, foodBuffXpPercent = FoodBuffXpPercent,
                foodBuffActionSpeedPercent = FoodBuffActionSpeedPercent, foodBuffRemainingSeconds = FoodBuffRemainingSeconds };
            foreach (var (id, xp) in Skills.All) data.skills.Add(new SkillXpEntry { id = id, xp = xp });
            foreach (var (id, count) in Inventory.All) data.items.Add(new ItemCountEntry { id = id, count = count });
            foreach (var pending in Combat.PendingLoot)
                data.pendingCombatLoot.Add(new ItemCountEntry { id = pending.item.Id, count = pending.quantity });
            foreach (var entry in Equipment.All) data.equipment.Add(entry);
            foreach (var pick in laterPicks) if (string.IsNullOrEmpty(Equipment.GetItemId(pick.skillId, pick.slot))) data.equipment.Add(pick);
            foreach (var pair in Combat.Records) data.combatRecords.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            foreach (var plot in Farming.AllPlots) data.farmingPlots.Add(plot);
            data.farmPlotsTold = Farming.PlotsTold;
            data.cropsWait = !Farming.OldRule;
            Cauldrons.Save(data);
            Brews.Save(data);
            data.craftLevelsKnown = true;
            data.keptRecipes = Skills.KeptForTheSave.ToList();
            data.fightNumbersTold = data.armourByStyleTold = data.stancesTold = data.damageTypesTold = true;
            data.dodgeTold = EnemiesDodge.IsOn;
            data.arrowRuleTold = !Combat.OldArrowRule; // as the crops: the time away of an older save is still owed until it has been counted
            data.firstArrowsGiven = firstArrowsGiven;
            data.runeRuleTold = !Combat.OldRuneRule;
            data.runeHintTold = runeHintTold;
            data.arrowsAreShots = true;
            foreach (var pair in Farming.YieldLeftover) if (pair.Value > 0) data.farmingYieldLeftover.Add(new ItemCountEntry { id = pair.Key, count = pair.Value });
            foreach (var quest in Quests.AllProgress) data.quests.Add(quest);
            data.actNews = Quests.ActNews;
            data.lastActWaits = Quests.LastActWaits;
            data.storyFrom = Quests.StoryFrom;
            data.storyPlan = QuestJournal.StoryPlan;
            foreach (var building in Town.All) data.town.Add(building);
            foreach (var gift in Town.Donations) data.townDonations.Add(gift);
            // Keep the original JSON key so existing profiles retain previously earned milestones.
            data.permanentSkillUpgradeIds.AddRange(earnedSkillMasteryIds);
            data.toolUpgradeIds.AddRange(Tools.OwnedIds);
            data.potionLimitLess = Tools.PotionLimitLess;
            data.ownedLooks.AddRange(Wardrobe.IdsForSave);
            data.wornOutfit = Wardrobe.OutfitId;
            data.wornDye = Wardrobe.DyeId;
            data.lockedItemIds.AddRange(Inventory.Marks.LockedIds);
            data.autoSellItemIds.AddRange(Inventory.Marks.AutoSellIds);
            data.guideOn = Guide.Active;
            data.guideStep = Guide.Step;
            data.guideTip = Guide.Finished ? "" : BeginnerGuide.Tips[Guide.Step].Id;
            Trade.Save(data);
            Goals.Save(data);
            SaveContent(data);
            Raids.Save(data);
            Tower.Save(data);
            data.closedInDungeon = GroupDungeonName ?? leftDungeonAtClose;
            data.closedInTower = Tower.IsRunning;
            data.closedAfterFloors = Tower.IsRunning ? Tower.Floor.Number - 1 : 0;
            Combat.SaveFight(data);
            data.statistics = Statistics.Save();
            SaveComfort(data);
            Merchant.Save(data);
            return data;
        }
    }
}
