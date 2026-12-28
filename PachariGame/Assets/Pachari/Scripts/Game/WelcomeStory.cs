using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// A time away as a short story: one headline with the best thing that happened, and two to four plain sentences. Every
    /// word comes from the report; a night without news is told as one.
    /// </summary>
    public sealed class WelcomeStory
    {
        /// <summary>What the story cannot know by itself: names from the screens, and what the player has now.</summary>
        public sealed class Facts
        {
            public Func<string, string> SkillName = id => id;
            /// <summary>"Goblin Scout x 50 beaten", for a "stop after" goal that was reached.</summary>
            public Func<WorkGoal, string> GoalText = _ => "your goal is reached";
            public string ToolNeeded = "a tool";
            /// <summary>There is no health potion left in the potion slot.</summary>
            public bool NoPotions;
            /// <summary>The kind that is left, when it is too weak for the fight; null when it is strong enough or none is left.</summary>
            public ItemDefinition WeakPotion;
            /// <summary>Some lie in the bank, but none was drunk: the player keeps them out of fights, or the slot was empty.</summary>
            public bool KeepsOtherPotions;
            /// <summary>All pieces of a treasure map are there.</summary>
            public bool MapWhole;
        }

        private readonly struct News
        {
            public readonly string Above, Headline, Sentence;
            public readonly ItemDefinition Item;
            public readonly string SkillId, PetId, Journal;
            public News(string above, string headline, string sentence, ItemDefinition item = null, string skillId = null, string petId = null, string journal = null)
            { Above = above; Headline = headline; Sentence = sentence; Item = item; SkillId = skillId; PetId = petId; Journal = journal; }
        }

        /// <summary>At or below this part of the health an enemy that fell counts as a close fight.</summary>
        public const double CloseFight = .15;
        private const int MostNews = 2;

        /// <summary>The small line over the headline ("Rare find"), or empty.</summary>
        public string Above { get; private set; } = "";
        public string Headline { get; private set; }
        /// <summary>The picture of the headline: at most one of these is set.</summary>
        public ItemDefinition Item { get; private set; }
        public string SkillId { get; private set; }
        public string PetId { get; private set; }
        /// <summary>A picture of the journal: "map_piece" or "story_page".</summary>
        public string Journal { get; private set; }
        public IReadOnlyList<string> Sentences { get; private set; }

        public static WelcomeStory For(OfflineReport report, WelcomeSummary summary, Facts facts)
        {
            var news = NewsOf(report, summary, facts);
            var top = news.Where(n => n.Headline != null).DefaultIfEmpty(NoNews(report, facts)).First();
            var sentences = new List<string> { Opening(report, facts) };
            if (Runs(report.Fight) is { } runs) sentences.Add(runs);
            sentences.AddRange(news.Where(n => n.Sentence != null).Take(MostNews).Select(n => n.Sentence));
            if (Ending(report, facts) is { } ending) sentences.Add(ending);
            if (report.RipePlots > 0) sentences.Add(report.RipePlots == 1 ? "1 crop is ripe and waits for you." : $"{report.RipePlots} crops are ripe and wait for you.");
            return new WelcomeStory
            {
                Above = top.Above, Headline = top.Headline, Item = top.Item, SkillId = top.SkillId, PetId = top.PetId, Journal = top.Journal,
                Sentences = sentences,
            };
        }

        // ---- What happened, the best first ----

        private static List<News> NewsOf(OfflineReport report, WelcomeSummary summary, Facts facts)
        {
            var news = new List<News>();
            AddFinds(news, summary, 3, "Legendary find", "legendary");
            foreach (string id in report.MaxedSkills)
                news.Add(new News("The highest level", $"{facts.SkillName(id)} is level 99", $"{facts.SkillName(id)} reached level 99!", skillId: id));
            foreach (var pet in report.PetsFound.Select(CompanionCatalog.Find).Where(p => p != null))
                news.Add(new News("A new companion", $"{pet.Name} the {pet.Kind}", $"{pet.Name} the {pet.Kind} joined you.", petId: pet.Id));
            foreach (string map in report.Fight?.Maps ?? new List<string>())
                news.Add(new News("A map", $"The map of {ItemCatalog.DungeonInText(map)}", $"You found the map of {ItemCatalog.DungeonInText(map)}.", journal: "map_piece"));
            AddFinds(news, summary, 2, "Rare find", "rare");
            AddLevels(news, report, summary, facts);
            if (report.Fight is { Golden: > 0 } lucky)
                news.Add(new News("A lucky day", lucky.Golden == 1 ? "A golden enemy beaten" : $"{lucky.Golden:N0} golden enemies beaten",
                    lucky.Golden == 1 ? $"One of the enemies was golden and paid {GoldenEnemies.GoldTimes} times the gold."
                        : $"{lucky.Golden:N0} of the enemies were golden and paid {GoldenEnemies.GoldTimes} times the gold.", skillId: lucky.Style));
            bool runs = report.Fight is { IsDungeon: true, Runs: > 0 };
            if (runs || report.Fight?.Stop == CombatAwayStop.DungeonCleared)
            {
                var cleared = report.Fight;
                news.Add(new News("Dungeon cleared", cleared.Runs > 1 ? $"{cleared.Location} cleared {cleared.Runs:N0} times" : $"{cleared.Location} is cleared",
                    null, skillId: cleared.Style)); // the runs have their own sentence
            }
            if (!runs && (report.Goal ?? report.Fight?.Goal) is { why: null } goal)
                news.Add(new News("Goal reached", Capital(facts.GoalText(goal)), null, skillId: goal.skill));
            if (report.ContractsFinished.Count > 0)
                news.Add(new News("Contract finished", "Garrick's contract is done", "You finished a contract for Garrick.", skillId: report.Fight?.Style));
            if (report.MapPieces > 0)
                news.Add(new News("Treasure map", facts.MapWhole ? "A treasure map is whole" : report.MapPieces == 1 ? "You found a map piece" : $"You found {report.MapPieces:N0} map pieces",
                    (report.MapPieces == 1 ? "You found a piece of a treasure map" : $"You found {report.MapPieces:N0} pieces of a treasure map") + (facts.MapWhole ? ", and one map is whole now." : "."), journal: "map_piece"));
            if (report.StoryPages.Count > 0)
                news.Add(new News("Journal", report.StoryPages.Count == 1 ? "You found a story page" : $"You found {report.StoryPages.Count:N0} story pages",
                    report.StoryPages.Count == 1 ? "You found a page of an old story." : $"You found {report.StoryPages.Count:N0} pages of old stories.", journal: "story_page"));
            if (report.Fight is { ClosestHealth: > 0 } close && close.ClosestHealth <= close.MaximumHealth * CloseFight)
                news.Add(new News(null, null, $"It was close once: an enemy fell when you had only {close.ClosestHealth:N0} health left."));
            AddOrdinary(news, report, summary);
            return news;
        }

        private static void AddFinds(List<News> news, WelcomeSummary summary, int rank, string above, string kind)
        {
            var finds = summary.Finds.Where(f => WelcomeSummary.RankOf(f.Item) == rank).ToList();
            if (finds.Count == 0) return;
            string more = finds.Count == 1 ? "" : $" and {finds.Count - 1:N0} more";
            news.Add(new News(above, finds[0].Item.DisplayName, $"You found something {kind}: {finds[0].Item.DisplayName}{more}.", finds[0].Item));
        }

        private static void AddLevels(List<News> news, OfflineReport report, WelcomeSummary summary, Facts facts)
        {
            // A skill that reached 99 has its own news.
            var ups = summary.Gains.Where(g => g.To > g.From && !report.MaxedSkills.Contains(g.SkillId)).OrderByDescending(g => g.To - g.From).ThenByDescending(g => g.To).ToList();
            if (ups.Count == 0) return;
            string and = ups.Count > 1 ? $", and {facts.SkillName(ups[1].SkillId)} from {ups[1].From} to {ups[1].To}" : "";
            news.Add(new News(ups[0].To - ups[0].From == 1 ? "A new level" : "New levels", $"{facts.SkillName(ups[0].SkillId)} {ups[0].From} to {ups[0].To}",
                $"{facts.SkillName(ups[0].SkillId)} went up from level {ups[0].From} to {ups[0].To}{and}.", skillId: ups[0].SkillId));
        }

        // Only when nothing else is worth a word: what there was most of.
        private static void AddOrdinary(List<News> news, OfflineReport report, WelcomeSummary summary)
        {
            if (news.Any(n => n.Headline != null)) return;
            if (summary.Finds.Count == 0)
            {
                if (report.Fight is { Kills: > 0 } fight && fight.Stop != CombatAwayStop.Defeated)
                    news.Add(new News("While you were away", fight.Kills == 1 ? "1 enemy beaten" : $"{fight.Kills:N0} enemies beaten", null, skillId: fight.Style));
                return;
            }
            var best = summary.Finds[0];
            string what = best.Count == 1 ? best.Item.DisplayName : $"{best.Count:N0} × {best.Item.DisplayName}";
            news.Add(new News("While you were away", what, best.Item == summary.Product ? $"You {(report.Action.Skill.Group == SkillGroup.Crafting ? "made" : "got")} {what}." : $"The best of what you got: {what}.", best.Item));
        }

        private static News NoNews(OfflineReport report, Facts facts)
        {
            if (report.StoppedFight is { } stopped) return new News("Your fight was stopped", $"{stopped.Name} is too hard for you now", null, skillId: stopped.Style);
            if (report.Fight is { Stop: CombatAwayStop.Defeated } fall) return new News("The fight is over", $"{fall.EnemyName} beat you", null, skillId: fall.Style);
            if (NeverStarted(report)) return new News("No work was done", $"{facts.SkillName(report.Action.Skill.Id)} never started", null, skillId: report.Action.Skill.Id);
            if (report.RipePlots > 0) return new News("Farming", report.RipePlots == 1 ? "A crop is ripe" : "Your crops are ripe", null, skillId: "farming");
            return new News("", "All was quiet", null);
        }

        /// <summary>What dungeon runs brought. Always told, whatever else there is to tell.</summary>
        private static string Runs(CombatAwayReport fight)
        {
            if (fight is not { IsDungeon: true, Runs: > 0 }) return null;
            string brought = RareMomentWords.HaulText(fight.Gold, fight.Style, fight.StyleXp, fight.DefenceXp, fight.Chest, fight.ChestsFound);
            return $"You cleared {fight.Location} {(fight.Runs == 1 ? "once" : $"{fight.Runs:N0} times")}." + (brought.Length > 0 ? $" That brought you {brought}." : "");
        }

        // ---- How it began and how it ended ----

        private static bool NeverStarted(OfflineReport report) => report.Action != null && report.Completions == 0 && report.StopReason != OfflineStopReason.StillRunning;

        private static string Opening(OfflineReport report, Facts facts)
        {
            string away = $"You were away for {Duration(report.TimeAway)}";
            string counted = $"the {OfflineProgress.MaxOfflineHours:0} hours that count";
            if (report.StoppedFight is { } stopped) return $"{away}. Your fight was stopped, because {stopped.Why}.";
            if (report.Fight is { } fight)
            {
                string fell = fight.Kills == 0 ? "" : fight.Kills == 1 ? "1 enemy fell" : $"{fight.Kills:N0} enemies fell";
                if (fight.Stop == CombatAwayStop.StillFighting)
                    return (report.WasCapped ? $"{away}. You fought in {fight.Location} for {counted}, and you still do" : $"{away} and fought in {fight.Location} the whole time") + (fell.Length > 0 ? $": {fell}." : ".");
                return $"{away}. You fought in {fight.Location} for {Duration(TimeSpan.FromSeconds(fight.SecondsFought))}" + (fell.Length > 0 ? $", and {fell}." : ".");
            }
            if (report.Action != null)
            {
                string skill = facts.SkillName(report.Action.Skill.Id);
                if (NeverStarted(report)) return $"{away}, but your {skill} never started.";
                if (report.StopReason != OfflineStopReason.StillRunning) return $"{away}. Your {skill} went on for {Duration(report.TimeActive)}.";
                return report.WasCapped ? $"{away}. Your {skill} went on for {counted}, and it still does." : $"{away}, and your {skill} went on the whole time.";
            }
            return report.Harvests.Count > 0 || report.RipePlots > 0 ? $"{away}. No work was running, but your crops kept growing." : $"{away}. No work was running, so nothing was made.";
        }

        /// <summary>Why the work or the fight stopped. Null when it still goes on, or when there was none.</summary>
        private static string Ending(OfflineReport report, Facts facts)
        {
            if (report.StoppedFight != null) return "You lost nothing there, but you earned nothing either." + (report.Harvests.Count > 0 || report.RipePlots > 0 ? " Your crops kept growing." : "");
            if (report.Fight is { } fight)
                return fight.Stop switch
                {
                    CombatAwayStop.Defeated => $"Then {ItemCatalog.InText(fight.EnemyName)} beat you{WhyBeaten(fight, facts)} You lost nothing.",
                    CombatAwayStop.BankFull => "Then your bank was full, so the fight stopped.",
                    CombatAwayStop.DungeonCleared => $"Then {fight.Location} was cleared. Turn on Run again in the fight, and it goes on by itself.",
                    CombatAwayStop.PotionsLow => fight.Goal?.why ?? "Then your potions ran low.",
                    CombatAwayStop.GoalReached when fight.IsDungeon => "Those were all the runs you asked for.",
                    CombatAwayStop.GoalReached => $"The fight stopped at your goal: {facts.GoalText(fight.Goal)}.",
                    CombatAwayStop.Stopped => "Then the fight stopped. Look at your weapon in Combat.",
                    CombatAwayStop.StillFighting when fight.ArrowsOutAfter is { } after => $"Your {ArrowWord(fight)} ran out after {Duration(TimeSpan.FromSeconds(after))}. You go on with half the damage.",
                    CombatAwayStop.StillFighting when fight.DrankOthers && fight.WornPotion != null => $"Your {fight.WornPotion.DisplayName}s were used up, so you're drinking your other health potions now.",
                    _ => null,
                };
            if (report.Action == null) return null;
            bool never = NeverStarted(report);
            string missing = report.MissingItem != null ? report.MissingItem.DisplayName : "materials";
            return report.StopReason switch
            {
                OfflineStopReason.OutOfMaterials => never ? $"You had no {missing} for it." : $"It stopped when you ran out of {missing}.",
                OfflineStopReason.BankFull => never ? "Your bank was full." : "It stopped when your bank was full.",
                OfflineStopReason.ToolMissing => $"It needs {facts.ToolNeeded}.",
                OfflineStopReason.GoalReached => $"It stopped at your goal: {facts.GoalText(report.Goal)}.",
                _ => null,
            };
        }

        private static string ArrowWord(CombatAwayReport fight) => fight.AmmoUsed.Count > 0 && fight.AmmoUsed[0].item.IsBoltAmmo ? "bolts" : "arrows";

        private static string WhyBeaten(CombatAwayReport fight, Facts facts)
        {
            if (fight.Crushed) return " with one crushing blow. Your armor is far too weak there.";
            if (fight.ArrowsOutAfter is { } after) return $". Your {ArrowWord(fight)} had run out after {Duration(TimeSpan.FromSeconds(after))}, so you did half the damage.{(facts.NoPotions && !facts.KeepsOtherPotions ? " You have no health potions left either." : "")}";
            string worn = fight.WornPotion?.DisplayName;
            if (facts.NoPotions) return !facts.KeepsOtherPotions ? ": you have no health potions left."
                : worn == null ? ": your potion slot was empty." : $": your {worn}s were used up. You keep your other health potions out of fights.";
            if (facts.WeakPotion is not { } weak) return ".";
            return worn != null && fight.WornPotion != weak ? $": your {worn}s were used up, and the {weak.DisplayName}s you have left are too weak there."
                : $": {weak.DisplayName}s are too weak there. Better armor or a stronger potion helps.";
        }

        /// <summary>"8 hours and 5 minutes": the two biggest parts, in words.</summary>
        public static string Duration(TimeSpan time)
        {
            if (time.TotalMinutes < 1) return "less than a minute";
            string days = Part((int)time.TotalDays, "day"), hours = Part(time.Hours, "hour"), minutes = Part(time.Minutes, "minute");
            string first = days ?? hours ?? minutes, second = days != null ? hours : hours != null ? minutes : null;
            return second == null ? first : $"{first} and {second}";
        }

        private static string Part(int count, string unit) => count == 0 ? null : count == 1 ? $"1 {unit}" : $"{count} {unit}s";

        private static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
