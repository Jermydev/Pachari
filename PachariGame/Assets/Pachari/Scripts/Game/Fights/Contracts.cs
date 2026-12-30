using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A job of the monster hunter: beat this many of one enemy. The numbers are fixed when it is offered.</summary>
    public sealed class Contract
    {
        public string EnemyId = "";
        public int Goal, Progress, Marks;
        public long Gold, Xp;
        public bool Done => Progress >= Goal;
    }

    /// <summary>Something in the hunter's own shop, paid with contract marks.</summary>
    public sealed class ContractGood
    {
        public string Id, Name, Text;
        public int Price;
        /// <summary>An item it gives; empty for something that is yours for good.</summary>
        public string ItemId = "";
        /// <summary>The one that has to be bought first, or empty.</summary>
        public string After = "";
    }

    /// <summary>
    /// Garrick Thorn's contracts. He offers three enemies at a time that the player can really fight, a short, a middle and a
    /// long job; one is taken at a time and counts everywhere that enemy is beaten, also while the game is closed. Finished
    /// ones pay by themselves: gold, combat XP and contract marks. There is no day, no streak and no end date.
    /// </summary>
    public sealed class Contracts
    {
        public const string HunterName = "Garrick Thorn";
        public const int Offers = 3, MinimumLevel = 10;
        /// <summary>How long the three jobs take, in minutes.</summary>
        public static readonly int[] Minutes = { 35, 80, 160 };
        /// <summary>What a job pays on top of the fights themselves, as a share of their own gold and XP.</summary>
        public const double GoldShare = .15, XpShare = .10;
        /// <summary>Marks for an hour of fighting enemies of a level, whatever gear the player wears.</summary>
        public const int MarksPerHour = 12;
        /// <summary>Enemies from this part of the player's level on, in percent. XP grows so fast with the level that a much easier one would cost most of the XP of those hours.</summary>
        public const int NearPercent = 90;
        /// <summary>The most potions he gives at once.</summary>
        public const int MostPotions = 25;

        public const string SecondSet = "second_set", Potions = "hunter_potions";
        private static readonly (string id, int percent)[] GoldenEyes = { ("golden_eye_1", 25), ("golden_eye_2", 25), ("golden_eye_3", 50) };

        public static readonly IReadOnlyList<ContractGood> Goods = new[]
        {
            new ContractGood { Id = "golden_eye_1", Name = "Golden Eye", Price = 40, Text = "Golden enemies come 25% more often." },
            new ContractGood { Id = "golden_eye_2", Name = "Golden Eye II", Price = 90, Text = "Golden enemies come 50% more often.", After = "golden_eye_1" },
            new ContractGood { Id = "golden_eye_3", Name = "Golden Eye III", Price = 180, Text = "Golden enemies come twice as often.", After = "golden_eye_2" },
            new ContractGood { Id = SecondSet, Name = "Second Special Set", Price = 80, Text = "Choose two other special attacks for dungeons, raids and the tower." },
            new ContractGood { Id = "hunters_compass", Name = "Garrick's Compass", Price = 120, ItemId = "hunters_compass", Text = "A charm for level 30." },
            new ContractGood { Id = "trophy_necklace", Name = "Garrick's Trophy Necklace", Price = 300, ItemId = "trophy_necklace", Text = "A charm for level 70." },
            new ContractGood { Id = "hunter_green", Name = "Hunter Green", Price = 50, Text = "A dye for your clothes. Looks only." },
            new ContractGood { Id = "monster_hunter_hat", Name = "Monster Hunter's Hat", Price = 100, Text = "An outfit. Looks only." },
            new ContractGood { Id = Potions, Name = "Hunter's Potions", Price = 5, Text = "" },
        };

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly Action<long> awardGold;
        private readonly Random dice = new();
        private readonly List<Contract> offers = new();
        private readonly HashSet<string> bought = new(StringComparer.Ordinal);
        private readonly HashSet<string> boughtLater = new(StringComparer.Ordinal); // goods this game does not know (GameSession.IsFromLater): paid for, so the save keeps them
        private Dictionary<string, (CombatAreaDefinition area, CombatEnemyDefinition enemy)> enemies;

        public IReadOnlyList<Contract> Offered => offers;
        /// <summary>The job the player is on, or null.</summary>
        public Contract Current { get; private set; }
        public long Marks { get; private set; }
        public long DoneCount => session.Stats.Get(GameStats.Contracts);
        /// <summary>What was said last, for the window.</summary>
        public string LastMessage { get; private set; } = "";

        public event Action Changed;
        /// <summary>One more was beaten, and the job is not done yet.</summary>
        public event Action Counted;
        /// <summary>A job is done and was paid.</summary>
        public event Action<Contract> Finished;

        public Contracts(GameSession session, SkillDatabase database, Action<long> awardGold)
        {
            this.session = session; this.database = database; this.awardGold = awardGold;
            session.Combat.EnemyDefeated += Record;
            session.Combat.GoldenLuckPercent = () => GoldenLuck;
        }

        // ---- Who can be hunted ----

        private Dictionary<string, (CombatAreaDefinition area, CombatEnemyDefinition enemy)> Enemies
        {
            get
            {
                if (enemies != null) return enemies;
                enemies = new(StringComparer.Ordinal);
                foreach (var area in database?.CombatAreas ?? Enumerable.Empty<CombatAreaDefinition>())
                    foreach (var enemy in area.Enemies)
                        if (enemy != null && !enemy.IsBoss) enemies.TryAdd(enemy.Id, (area, enemy));
                return enemies;
            }
        }

        public CombatEnemyDefinition EnemyOf(Contract job) => job != null && Enemies.TryGetValue(job.EnemyId, out var found) ? found.enemy : null;
        public CombatAreaDefinition AreaOf(Contract job) => job != null && Enemies.TryGetValue(job.EnemyId, out var found) ? found.area : null;

        /// <summary>The fighting style the player is best at. The jobs are made for it.</summary>
        public string BestStyle => RaidFighter.Styles.OrderByDescending(session.Skills.GetLevel).First();
        public int Level => session.Skills.GetLevel(BestStyle);
        public bool IsOpen => Level >= MinimumLevel;

        private List<CombatEnemyDefinition> Fightable()
        {
            string style = BestStyle;
            return Enemies.Values.Where(e => session.Combat.CanEnter(Math.Max(e.area.RequiredLevel, e.enemy.Level), style) && session.Combat.Gate(e.area.Id).Length == 0)
                .Select(e => e.enemy).OrderByDescending(e => e.Level).ToList();
        }

        // ---- The three offers ----

        // Near the player's own level, and only when there are too few of those also the hardest of the easier ones: so there is always one more than he offers.
        private List<CombatEnemyDefinition> Pool()
        {
            var all = Fightable();
            int near = Level * NearPercent / 100;
            return all.Where((e, i) => e.Level >= near || i <= Offers).ToList();
        }

        private void MakeOffers()
        {
            offers.Clear();
            var pool = Pool();
            string last = Current?.EnemyId ?? lastHunted;
            if (pool.Count > Offers) pool.RemoveAll(e => e.Id == last);
            foreach (int minutes in Minutes)
            {
                if (pool.Count == 0) break;
                var enemy = pool[dice.Next(pool.Count)];
                pool.Remove(enemy);
                offers.Add(Make(enemy, minutes));
            }
        }
        private string lastHunted = "";

        internal Contract Make(CombatEnemyDefinition enemy, int minutes)
        {
            int goal = Math.Max(10, (int)Math.Round(session.Combat.KillsPerHour(enemy, BestStyle) * minutes / 60 / 5) * 5);
            return new Contract
            {
                EnemyId = enemy.Id, Goal = goal, Gold = GoldOf(enemy, goal), Xp = XpOf(enemy, goal),
                // By the kills an hour usually gives at that level, so weak gear never makes marks cheaper.
                Marks = Math.Max(1, (int)Math.Round(goal / (double)BountyCalendar.KillsPerHour(enemy.Level) * MarksPerHour))
            };
        }

        private static long GoldOf(CombatEnemyDefinition enemy, int goal) => Math.Max(1, (long)(goal * CombatManager.GoldFor(enemy) * GoldShare));
        private static long XpOf(CombatEnemyDefinition enemy, int goal) => Math.Max(1, (long)(goal * (long)enemy.ExperienceReward * XpShare));

        /// <summary>The armour of the style the jobs are made for is so weak that one blow of this enemy can take all health.</summary>
        public bool IsRisky(Contract job) => session.Combat.CanBeCrushed(EnemyOf(job), BestStyle);

        /// <summary>Makes sure there are offers to look at. Called when the window opens.</summary>
        public void Look()
        {
            if (!IsOpen || database == null || Current != null) return;
            var pool = Pool();
            // Once the player has outgrown one of them, there are three new ones. The same for offers from before December 29, 2026, when they began at 60% of the level.
            if (offers.Count == 0 || offers.Any(o => !pool.Contains(EnemyOf(o)))) MakeOffers();
        }

        /// <summary>Gold for three other offers.</summary>
        public long RerollCost => 25L * Math.Max(MinimumLevel, Level);

        public bool Reroll()
        {
            if (!IsOpen || !session.TakeGold(RerollCost)) return false;
            MakeOffers();
            LastMessage = "";
            Changed?.Invoke();
            return true;
        }

        public bool Take(Contract job)
        {
            if (Current != null || job == null || !offers.Remove(job)) return false;
            Current = job;
            LastMessage = "";
            Changed?.Invoke();
            return true;
        }

        /// <summary>Puts the job back among the offers; what was done of it is lost.</summary>
        public bool GiveBack()
        {
            if (Current == null) return false;
            Current.Progress = 0;
            offers.Add(Current);
            offers.Sort((a, b) => a.Marks.CompareTo(b.Marks));
            Current = null;
            LastMessage = "";
            Changed?.Invoke();
            return true;
        }

        private void Record(string enemyId)
        {
            if (Current == null || Current.EnemyId != enemyId) return;
            Current.Progress++;
            if (Current.Done) Pay(); else Counted?.Invoke();
        }

        private void Pay()
        {
            var job = Current;
            lastHunted = job.EnemyId;
            Current = null;
            offers.Clear();
            Marks += job.Marks;
            awardGold?.Invoke(job.Gold);
            session.Skills.AddXp(session.Combat.ActiveSkillId, job.Xp);
            session.Stats.Add(GameStats.Contracts, 1);
            LastMessage = $"Well done! {job.Goal:N0} × {EnemyOf(job)?.DisplayName}: +{job.Gold:N0} gold, +{job.Xp:N0} XP and {job.Marks} marks.";
            Finished?.Invoke(job);
            Changed?.Invoke();
        }

        // ---- The shop ----

        public static ContractGood Find(string id) => Goods.FirstOrDefault(g => g.Id == id);

        public int GoldenLuck => GoldenEyes.Where(e => bought.Contains(e.id)).Sum(e => e.percent);

        /// <summary>The potion of the shop: the best one that an alchemist of the player's fighting level could brew and that is sold to the player.</summary>
        public ItemDefinition Potion => database?.Get("alchemy")?.Actions.Where(a => a?.Item != null && a.Item.HealingAmount > 0 && a.RequiredLevel <= Math.Max(Level, 1)
            && session.WhyNotSold(a.Item).Length == 0).OrderByDescending(a => a.Item.HealingAmount).Select(a => a.Item).FirstOrDefault();

        /// <summary>As many as the shop would sell for the gold that the time for these marks brings: he is another way, never a cheaper one.</summary>
        public int PotionPack
        {
            get
            {
                if (Potion is not { } potion) return 1;
                double hours = Find(Potions).Price / (double)MarksPerHour;
                return Math.Clamp((int)(QuestPay.FightGold(Level, hours) / (double)(ShopCatalog.PotionPrice(database, potion) ?? potion.BaseValue * 3)), 1, MostPotions);
            }
        }

        internal ItemDefinition ItemOf(ContractGood good) => good.Id == Potions ? Potion : good.ItemId.Length > 0 ? database?.FindItem(good.ItemId) : null;

        public string NameOf(ContractGood good) => good.Id == Potions && Potion is { } potion ? $"{PotionPack} × {potion.DisplayName}" : good.Name;

        /// <summary>What it does, in one sentence. A charm says what it gives.</summary>
        public string TextOf(ContractGood good)
        {
            var item = ItemOf(good);
            if (good.Id == Potions) return item == null ? "" : $"Each heals {item.HealingAmount:N0} health.";
            if (item == null) return good.Text;
            var extras = item.GearPerks.Select(p => GearPerks.Describe(p.perk, p.amount, "combat")).Prepend($"+{item.CombatPower} power, +{item.CombatGuard} defense");
            return $"{good.Text} {string.Join(", ", extras)}.";
        }

        /// <summary>About how many hours of fighting are left on a job, with the gear worn now.</summary>
        public double HoursLeft(Contract job) => EnemyOf(job) is { } enemy ? (job.Goal - job.Progress) / Math.Max(1, session.Combat.KillsPerHour(enemy, BestStyle)) : 0;

        /// <summary>A charm that was lost or sold can be bought again.</summary>
        public bool Owns(ContractGood good) =>
            Wardrobe.Find(good.Id) != null ? session.Wardrobe.Owns(good.Id)
            : good.ItemId.Length > 0 ? session.Inventory.Count(good.ItemId) > 0 || session.Equipment.GetItemId("combat", EquipmentSlot.Charm) == good.ItemId
            : bought.Contains(good.Id);

        /// <summary>Why it can't be bought now, or empty.</summary>
        public string WhyNot(ContractGood good)
        {
            if (Owns(good)) return "Yours";
            if (good.After.Length > 0 && !bought.Contains(good.After)) return $"Needs {Find(good.After).Name}";
            if (Marks < good.Price) return $"{good.Price - Marks:N0} marks short";
            var item = ItemOf(good);
            if ((good.ItemId.Length > 0 || good.Id == Potions) && (item == null || !session.HasRoomFor(item.Id))) return "Your bank is full";
            return "";
        }

        public bool Buy(ContractGood good)
        {
            if (good == null || WhyNot(good).Length > 0) return false;
            var item = ItemOf(good);
            if (item != null)
            {
                if (!session.AddBought(item.Id, good.Id == Potions ? PotionPack : 1)) return false;
                session.Statistics.RecordFound(item.Id);
            }
            else if (Wardrobe.Find(good.Id) != null) { session.Wardrobe.Add(good.Id); session.Wardrobe.Wear(good.Id); }
            else bought.Add(good.Id);
            Marks -= good.Price;
            ApplyGoods();
            Changed?.Invoke();
            return true;
        }

        private void ApplyGoods() => session.Combat.Specials.HasSecondSet = bought.Contains(SecondSet);

        // ---- Saving ----

        public void Save(SaveData data)
        {
            data.contractMarks = Marks;
            data.contractLast = lastHunted;
            data.contractGoods.AddRange(bought.Concat(boughtLater).OrderBy(b => b, StringComparer.Ordinal));
            if (Current != null) data.contractJobs.Add(Entry(Current, true));
            foreach (var offer in offers) data.contractJobs.Add(Entry(offer, false));
        }

        private static ContractEntry Entry(Contract job, bool taken) =>
            new() { enemyId = job.EnemyId, goal = job.Goal, progress = job.Progress, marks = job.Marks, gold = job.Gold, xp = job.Xp, taken = taken };

        public void Restore(SaveData data)
        {
            if (data == null) return;
            Marks = Math.Max(0, data.contractMarks);
            lastHunted = data.contractLast ?? "";
            foreach (string id in data.contractGoods ?? new List<string>()) if (!string.IsNullOrEmpty(id)) (Find(id) != null ? bought : boughtLater).Add(id);
            foreach (var entry in data.contractJobs ?? new List<ContractEntry>())
            {
                // An enemy that is gone or a broken line: new offers come by themselves.
                if (!Enemies.ContainsKey(entry.enemyId ?? "") || entry.goal <= 0) continue;
                var job = new Contract { EnemyId = entry.enemyId, Goal = entry.goal, Progress = Math.Clamp(entry.progress, 0, entry.goal - 1), Marks = Math.Max(0, entry.marks), Gold = Math.Max(0, entry.gold), Xp = Math.Max(0, entry.xp) };
                if (entry.taken && Current == null) { Current = job; continue; } // it keeps the pay that was agreed
                offers.Add(job);
                // An offer from before the new numbers of fighting pays by them now, as a new one would.
                if (!data.fightNumbersTold && EnemyOf(job) is { } enemy) (job.Gold, job.Xp) = (Math.Min(job.Gold, GoldOf(enemy, job.Goal)), Math.Min(job.Xp, XpOf(enemy, job.Goal)));
            }
            ApplyGoods();
        }
    }

    public sealed partial class CombatManager
    {
        /// <summary>About how many of this enemy the player beats in an hour with this style and the gear they wear.</summary>
        internal double KillsPerHour(CombatEnemyDefinition enemy, string style) => WithNext(() => WinsAnHour(enemy, style));
        private double WinsAnHour(CombatEnemyDefinition enemy, string style)
        {
            var fight = SpecialForecast.PerEnemy(Specials, false, style, StyleLevel(style), RaidHit(enemy, style) * LuckyHitsOnAverage(style), HitChance(enemy, style), RaidHitSeconds(style),
                EvasionFor(style) / 100.0, new CombatEnemyFacts(enemy.MaximumHealth, enemy.AttackInterval, enemy.IsBoss), PlayerMaximumHealth);
            return 3600 / (fight.Seconds + EnemyRespawnDelaySeconds);
        }
    }
}
