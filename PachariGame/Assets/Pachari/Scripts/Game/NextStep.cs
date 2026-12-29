using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One good thing to do now, and the page that opens for it.</summary>
    public sealed class NextStep
    {
        public string Id = "", Title = "", Detail = "";
        public SearchEntry Link;
    }

    /// <summary>
    /// What to do next. Looks at the whole profile and lists the best ideas, the one that helps most and costs least effort
    /// first. There is always at least one: a player is never left without anything to do.
    /// </summary>
    public static class NextSteps
    {
        public const int Most = 4;

        public static List<NextStep> For(GameSession session, SkillDatabase database)
        {
            var steps = new List<NextStep>();
            if (session == null || database == null) return steps;
            void Add(string id, string title, string detail, SearchEntry link)
            {
                if (link != null && steps.All(s => s.Id != id)) steps.Add(new NextStep { Id = id, Title = title, Detail = detail, Link = link });
            }

            // What waits for one click.
            if (session.Inventory.UsedSlots >= session.Inventory.Capacity)
                Add("bank", "Make room in your bank", "It is full. Sell what you don't need or buy more space.", PageLink("bank"));
            if (session.Quests.GetReadyToClaim().FirstOrDefault() is { } done)
                Add("claim", "Collect your quest reward", $"\"{done.Title}\" is finished.", QuestLink(done));
            if (session.Quests.LastActWaits)
                Add("lastact", "Begin the last act", $"{QuestJournal.LastActName} waits on the Quest Board. It begins when you open it.", PageLink("quests"));
            if (session.Bounties.ReadyCount > 0)
                Add("bounty", "Collect your bounty", "A daily bounty is finished.", PageLink("bounties"));
            if (session.ItemSets.ReadyCount > 0)
                Add("set", "Collect your set reward", "A set in your journal is finished.", PageLink("journal.sets"));
            if (session.Choices.NextOpenSkill(session.ActiveSkillId) is { } toChoose)
                Add("mastery", $"Choose {ItemCatalog.WithArticle(database.Get(toChoose)?.DisplayName)} bonus", "Mastery lets you choose one of two. The first time is free.", new SearchEntry { Group = SearchGroup.Pages, Id = "mastery", Extra = toChoose, Name = "" });
            string style = session.CampStyle;
            var fighting = GearPath.Next(GearPath.For(session, database, style));
            if (fighting is { Step: GearStep.Wear })
                Add("gear", $"Put on {ItemCatalog.WithThe(fighting.Next.DisplayName)}", "It is in your bank and better than what you wear in fights.", SkillLink(database, style));
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat).OrderByDescending(s => s.Id == session.ActiveSkillId))
                if (SkillGear.Better(session, database, skill).FirstOrDefault() is { item: { } better })
                {
                    Add("skillgear", $"Wear {ItemCatalog.WithThe(better.DisplayName)}", $"It is in your bank and helps you in {skill.DisplayName}.", PageLink("equipment." + skill.Id, better.DisplayName));
                    break;
                }
            if (session.Inventory.UsedSlots < session.Inventory.Capacity && BankSpace.IsNearlyFull(session.Inventory) && BankSpace.CheapestFor(session, database) is { } space)
                Add("bankspace", "Make your bank bigger", $"{session.Inventory.UsedSlots:N0} of {session.Inventory.Capacity:N0} slots are in use. {space.FullName} gives {BankSpace.SlotsPerStep} more for {space.GoldCost:N0} gold.",
                    new SearchEntry { Group = SearchGroup.Shop, Extra = ShopTabs.BankSpaceKey, Name = "" });

            if (session.Maps.HasMap)
                Add("treasure", "Dig up a treasure", "Your map is whole. Read the riddle and find the place.", PageLink("journal.map"));

            if (session.Contracts is { IsOpen: true, Current: null })
                Add("contract", "Take a contract", $"On the notice board in the town. {Contracts.HunterName} pays extra for monsters you'd fight anyway.", PageLink("contracts"));

            // What moves the story on, and what gold can do.
            if (FallAdvice.NoPotions(session) && session.Skills.GetLevel(style) >= 5)
            {
                if (session.Combat.KeepsOtherPotions) Add("potions", "Get a health potion ready", CombatManager.NoPotionReadyText, SkillLink(database, style));
                else Add("potions", "Get health potions", "You're all out, and fights are won with them. The Shop sells them.",
                    new SearchEntry { Group = SearchGroup.Shop, Extra = ShopCatalog.PotionsCategory, Name = "" });
            }
            foreach (var quest in session.Quests.GetActiveOrAvailable()) // the one of the story comes first
                if (session.Quests.GetProgress(quest.Id) is { accepted: true, claimed: false } progress && progress.progress < quest.Goal && Goal(session, database, quest) is { } where)
                {
                    Add("quest", $"Quest: {quest.Title}", $"{ProgressText(quest, progress.progress)}. {where.text}", where.link);
                    break;
                }
            if (ToolUpgrades.All(database).Where(u => !u.IsBankSpace && GoldUses.CanBuy(session, u)).OrderByDescending(u => u.GoldCost).FirstOrDefault() is { } upgrade)
                Add("upgrade", $"Buy {upgrade.DisplayName}", $"{upgrade.EffectSummary}. You can pay for it now.",
                    new SearchEntry { Group = SearchGroup.Shop, Id = upgrade.Id, Extra = "upgrade", Name = upgrade.DisplayName });
            if (fighting is { Step: GearStep.Make or GearStep.Materials })
                Add("makegear", $"Make {ItemCatalog.WithThe(fighting.Next.DisplayName)}", fighting.Text, RecipeLink(fighting.Recipe));
            if (session.Quests.WaitingForLevel is { } waiting && session.Quests.WaitingFor(waiting) is { } need && database.Get(need.skillId) is { } trained)
            {
                var way = WayToFight(session, database, trained.Id, need.level);
                Add("level", CombatManager.IsStyle(trained.Id) ? $"Reach {trained.DisplayName} level {need.level}" : $"Train {trained.DisplayName} to level {need.level}", $"Then the quest \"{waiting.Title}\" begins. You are level {session.Skills.GetLevel(trained.Id)}." + (way != null ? $" {way.Value.text}." : ""),
                    way != null ? way.Value.link : SkillLink(database, trained.Id));
            }
            if (NextUnlock(session, database) is { } unlock) Add(unlock.Id, unlock.Title, unlock.Detail, unlock.Link);

            // For a player who has done it all.
            if (session.Skills.GetLevel(style) >= TowerCatalog.MinimumLevel)
                Add("tower", $"Beat floor {session.Tower.BestFloor + 1} of the Endless Tower", "Every new floor is your own record.", TowerLink());
            if (steps.Count == 0) Add("town", "Build up your town", "Every building gives a bonus that stays.", PageLink("town"));
            return steps.Take(Most).ToList();
        }

        /// <summary>The skill that opens something new with the least XP to go.</summary>
        private static NextStep NextUnlock(GameSession session, SkillDatabase database)
        {
            NextStep best = null;
            long least = long.MaxValue;
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                int level = session.Skills.GetLevel(skill.Id);
                var ahead = skill.Actions.Where(a => a != null && a.IsAhead(session.Skills)).ToList();
                if (ahead.Count == 0) continue;
                int next = ahead.Min(a => a.RequiredLevel);
                long left = XpTable.XpForLevel(next) - session.Skills.GetXp(skill.Id);
                // Half as much is asked of the skill the player is busy with, so the idea does not jump about.
                if (skill.Id == session.ActiveSkillId) left /= 2;
                if (left >= least) continue;
                least = left;
                int count = ahead.Count(a => a.RequiredLevel == next);
                best = new NextStep { Id = "unlock", Title = $"Reach {skill.DisplayName} level {next}", Link = SkillLink(database, skill.Id),
                    Detail = $"It opens {(count == 1 ? "something new" : $"{count} new things")} to {(skill.Group == SkillGroup.Gathering ? "gather" : "make")}. You are level {level}." };
            }
            return best;
        }

        /// <summary>"About 10 minutes in Goblin Forest", and the way there, for a fighting level a quest waits for. Null for another skill.</summary>
        public static (string text, SearchEntry link)? WayToFight(GameSession session, SkillDatabase database, string skillId, int level)
        {
            if (Array.IndexOf(RaidFighter.Styles, skillId) < 0 || session.Combat.WayToLevel(skillId, level) is not { } way) return null;
            string text = double.IsInfinity(way.seconds) ? $"Put on a weapon and armor, then fight in {way.area.DisplayName}" : $"About {InWords(way.seconds)} in {way.area.DisplayName}";
            return (text, new SearchEntry { Group = SearchGroup.Areas, Id = way.area.Id, Extra = way.enemy.Id, Name = way.area.DisplayName, Style = skillId });
        }

        internal static string InWords(double seconds)
        {
            int minutes = Math.Max(1, (int)Math.Ceiling(seconds / 60)), hours = (int)Math.Round(seconds / 3600);
            return minutes == 1 ? "1 minute" : minutes < 90 ? $"{minutes} minutes" : $"{hours} hours";
        }

        /// <summary>"12 of 20 done", or "2 of 4 parts done".</summary>
        public static string ProgressText(QuestDefinition quest, int done) => $"{done:N0} of {quest.Goal:N0} {(quest.Parts.Count > 1 ? "parts " : "")}done";

        /// <summary>Where a quest is done, in words and as a page.</summary>
        public static (string text, SearchEntry link)? Goal(GameSession session, SkillDatabase database, QuestDefinition quest)
        {
            switch (quest.Objective)
            {
                case QuestObjectiveKind.EnemyDefeats:
                    if (EnemyOf(database, quest.TargetEnemyId) is { enemy: { } enemy } place)
                        return StepFirst(session, database, place.area.Id) ?? ($"Fight {ItemCatalog.InText(enemy.DisplayName)} in {place.area.DisplayName}.", FightLink(database, enemy.Id));
                    foreach (var dungeon in database.Dungeons.Where(d => d != null))
                        if (dungeon.Waves.FirstOrDefault(w => w?.Enemy != null && w.Enemy.Id == quest.TargetEnemyId) is { } wave)
                            return StepFirst(session, database, dungeon.Id) ?? ($"Beat {ItemCatalog.InText(wave.Enemy.DisplayName)} in {ItemCatalog.DungeonInText(dungeon.DisplayName)}.", FightLink(database, dungeon.Id));
                    return ("Any enemy counts.", SkillLink(database, session.CampStyle));
                case QuestObjectiveKind.Parts:
                    if (session.Quests.HasGoodsFor(quest)) return ("Hand over what you have.", QuestLink(quest));
                    return quest.Parts.Where(p => session.Quests.LeftOf(quest, p) > session.Quests.CanGive(quest, p) + session.Quests.CanGiveInUse(quest, p))
                        .Select(p => PartGoal(session, database, p, quest)).FirstOrDefault(g => g != null)
                        ?? (quest.Parts.Any(p => session.Quests.CanGiveInUse(quest, p) > 0) ? ("The quest wants what is in your slot. You can give it on the Quest Board.", QuestLink(quest)) : null);
                default:
                    return database.Get(quest.SkillId) is { } skill ? ($"Work on {skill.DisplayName}.", SkillLink(database, skill.Id)) : null;
            }
        }

        /// <summary>An enemy that waits in an area, and that area. Nothing for the enemies of dungeons.</summary>
        public static (CombatAreaDefinition area, CombatEnemyDefinition enemy) EnemyOf(SkillDatabase database, string enemyId)
        {
            foreach (var area in database.CombatAreas.Where(a => a != null))
                if (area.Enemies.FirstOrDefault(e => e != null && e.Id == enemyId) is { } enemy) return (area, enemy);
            return default;
        }

        /// <summary>What a part of a quest asks for, in words: "Oak Bow", "Wins as a Ranger, enemies of level 8 or higher".</summary>
        public static string PartName(SkillDatabase database, QuestPart part)
        {
            string skill = database.Get(part.Kind == QuestPartKind.Level ? part.TargetId : part.Style)?.DisplayName;
            return part.Kind switch
            {
                QuestPartKind.Bring => database.FindItem(part.TargetId)?.DisplayName ?? part.TargetId,
                QuestPartKind.Defeat when part.TargetId.Length > 0 => $"Wins against {EnemyOf(database, part.TargetId).enemy?.DisplayName ?? part.TargetId}",
                QuestPartKind.Defeat => $"Wins as a {skill}" + (part.MinimumLevel > 1 ? $", enemies of level {part.MinimumLevel} or higher" : ""),
                QuestPartKind.Level => $"{skill} level",
                QuestPartKind.Cauldron => "Fill a cauldron",
                QuestPartKind.Building => $"{(part.Count == 1 ? "Rebuild" : "Raise")} the {TownCatalog.Find(part.TargetId)?.Name} to level {part.Count}",
                _ => "Floor of the Endless Tower",
            };
        }

        /// <summary>What the level that a quest asks for costs: "Bring 400 gold, 40 Pine Logs and 30 Hazel Sticks".</summary>
        public static string BuildingGoods(SkillDatabase database, QuestPart part)
        {
            var needs = TownNeeds.For(part.TargetId, part.Count).Select(n => $"{n.Count:N0} {(n.IsGold ? "gold" : database.FindItem(n.ItemId)?.DisplayName ?? n.ItemId)}").ToList();
            return needs.Count < 2 ? "Bring " + string.Concat(needs) : $"Bring {string.Join(", ", needs.Take(needs.Count - 1))} and {needs[^1]}";
        }

        /// <summary>Where one part of a quest is done. Null when there is no such place.</summary>
        /// <param name="quest">The quest it belongs to, when it runs: goods that lie locked in the bank are named then, and nobody is sent to get more of them.</param>
        public static (string text, SearchEntry link)? PartGoal(GameSession session, SkillDatabase database, QuestPart part, QuestDefinition quest = null)
        {
            switch (part.Kind)
            {
                case QuestPartKind.Bring when quest != null && session.IsLocked(part.TargetId) && session.Inventory.Count(part.TargetId) >= session.Quests.LeftOf(quest, part):
                    return (TradeRules.LockedMessage(database.FindItem(part.TargetId)?.DisplayName), PageLink("bank"));
                case QuestPartKind.Bring:
                    return database.FindItem(part.TargetId) is { } item && ItemPlaces.FindMany(session, database, item.Id) is { } place ? ($"{item.DisplayName}: {place.Beside(item)}.", place.Link) : null;
                case QuestPartKind.Defeat when part.TargetId.Length > 0:
                    return EnemyOf(database, part.TargetId) is { enemy: { } foe } found ? StepFirst(session, database, found.area.Id) ?? ($"Fight {ItemCatalog.InText(foe.DisplayName)} in {found.area.DisplayName}.", FightLink(database, foe.Id)) : null;
                case QuestPartKind.Defeat:
                    if (session.Skills.GetLevel(part.Style) < part.MinimumLevel && WayToFight(session, database, part.Style, part.MinimumLevel) is { } way) return ($"{way.text}, up to level {part.MinimumLevel}.", way.link);
                    return ($"Fight as a {database.Get(part.Style)?.DisplayName}.", SkillLink(database, part.Style));
                case QuestPartKind.Level:
                    return part.TargetId == "defence" ? ("Every fight trains Defense, most of all in the Guard stance.", SkillLink(database, session.CampStyle)) : ($"{(CombatManager.IsStyle(part.TargetId) ? "Fight as a" : "Train")} {database.Get(part.TargetId)?.DisplayName}.", SkillLink(database, part.TargetId));
                case QuestPartKind.Building:
                    return TownCatalog.Find(part.TargetId) is { } building ? ($"{BuildingGoods(database, part)} to the {building.Name} in the town.", new SearchEntry { Group = SearchGroup.Town, Id = building.Id, Name = building.Name }) : null;
                case QuestPartKind.Cauldron:
                    return ("Fill a cauldron on the Alchemy page.", SkillLink(database, part.TargetId));
                default:
                    return ($"Climb to floor {part.Count} of the Endless Tower.", TowerLink());
            }
        }

        /// <summary>What has to be done before this area or dungeon opens, and the way to it. Null when it is open.</summary>
        private static (string text, SearchEntry link)? StepFirst(GameSession session, SkillDatabase database, string placeId) =>
            session.Combat.StepTo(placeId) is { } step && FightLink(database, step.targetId) is { } link ? (step.text + ".", link) : null;

        /// <summary>The way to a dungeon, or to an enemy in its area.</summary>
        private static SearchEntry FightLink(SkillDatabase database, string id)
        {
            if (database.Dungeons.FirstOrDefault(d => d != null && d.Id == id) is { } dungeon) return new SearchEntry { Group = SearchGroup.Dungeons, Id = dungeon.Id, Name = dungeon.DisplayName };
            return database.CombatAreas.FirstOrDefault(a => a != null && a.Enemies.Any(e => e != null && e.Id == id)) is { } area
                ? new SearchEntry { Group = SearchGroup.Areas, Id = area.Id, Extra = id, Name = area.DisplayName } : null;
        }

        private static SearchEntry PageLink(string id, string name = "") => new() { Group = SearchGroup.Pages, Id = id, Name = name };
        private static SearchEntry TowerLink() => new() { Group = SearchGroup.Dungeons, Id = "tower", Extra = "tower", Name = "" };
        private static SearchEntry QuestLink(QuestDefinition quest) => new() { Group = SearchGroup.Quests, Id = quest.Id, Name = quest.Title };
        private static SearchEntry SkillLink(SkillDatabase database, string skillId) => database.Get(skillId) is { } skill ? new() { Group = SearchGroup.Skills, Id = skill.Id, Name = skill.DisplayName } : null;
        public static SearchEntry RecipeLink(SkillAction recipe) => new() { Group = SearchGroup.Recipes, Id = recipe.Id, Extra = recipe.Skill.Id, Name = recipe.DisplayName };
    }
}
