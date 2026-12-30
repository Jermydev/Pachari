using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a choice gives, worked out when its event appears: gold, XP in one skill, or a number of one item.</summary>
    public readonly struct EventPrize
    {
        public readonly EventGift Gift;
        public readonly long Amount;
        public readonly ItemDefinition Item;
        public readonly SkillDefinition Skill;

        public EventPrize(EventGift gift, long amount, ItemDefinition item = null, SkillDefinition skill = null)
        {
            Gift = gift; Amount = amount; Item = item; Skill = skill;
        }

        public override string ToString() => Gift switch
        {
            EventGift.Gold => $"{Amount:N0} gold",
            EventGift.Xp => $"{Amount:N0} {Skill.DisplayName} XP",
            _ => $"{Amount:N0} {Item.DisplayName}",
        };
    }

    /// <summary>
    /// Now and then, while the player trains a skill with the game open, a small thing happens: a card that waits
    /// up to ten minutes for an answer and never stops the work.
    ///
    /// Every answer is worth one minute of the work being done (its plain XP, its materials or what they sell for); a
    /// risky one is worth more, but only comes off one time in four. Nothing the player owns is ever taken. One event
    /// in 30 to 60 minutes makes that less than 3% on top of an hour's work. One event in ten also has something to keep
    /// (RandomEvents.Keepsakes).
    ///
    /// Time only counts while a skill is trained, so nothing happens and nothing is missed while away. The dice of an
    /// event are thrown when it appears and saved with it: loading the game again does not change how it ends.
    /// </summary>
    public sealed partial class RandomEvents
    {
        public const float ShortestGap = 30 * 60f, LongestGap = 60 * 60f;
        public const float WaitSeconds = 10 * 60f;
        public const double SafeSeconds = 60, RiskySeconds = 280;
        public const int RiskyPercent = 25;
        // Something no skill can make, such as a crop, counts as this much work each.
        private const double UnknownSeconds = 30;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly Action<long> addGold;
        private readonly Dictionary<ItemDefinition, double> secondsToMake = new();
        private SkillAction action;
        private int roll;
        private string last = "";
        private EventPrize[] prizes;

        /// <summary>Dice; tests can give it known ones.</summary>
        public Random Random { get; set; } = new();
        /// <summary>Training time until the next event.</summary>
        public float NextIn { get; private set; }
        /// <summary>The event waiting for an answer, or null.</summary>
        public RandomEvent Waiting { get; private set; }
        public float SecondsLeft { get; private set; }
        /// <summary>Set while nothing may show: in a fight, a raid, a dungeon or the tower, or switched off in Settings.</summary>
        public bool IsHeld { get; private set; }

        /// <summary>An event came, was answered or went away, or is held back.</summary>
        public event Action Changed;

        public RandomEvents(GameSession session, SkillDatabase database, Action<long> addGold)
        {
            this.session = session; this.database = database; this.addGold = addGold;
            PlanNext();
        }

        private void PlanNext() => NextIn = ShortestGap + (float)Random.NextDouble() * (LongestGap - ShortestGap);

        /// <param name="held">True in any kind of fight, or with random events switched off: the clocks stand still and the card is hidden.</param>
        public void Tick(float deltaSeconds, bool held)
        {
            if (held != IsHeld)
            {
                IsHeld = held;
                if (Waiting != null) Changed?.Invoke();
            }
            if (held || deltaSeconds <= 0f) return;
            if (Waiting != null)
            {
                if (HasKeepsake) return; // it does not go away unseen
                SecondsLeft -= deltaSeconds;
                if (SecondsLeft <= 0f) Leave();
                return;
            }
            var current = session.Runner.Current;
            if (!CanHappenIn(current)) return;
            NextIn -= deltaSeconds;
            if (NextIn <= 0f) Appear(current);
        }

        private static bool CanHappenIn(SkillAction current) =>
            current?.Skill != null && current.Skill.Group != SkillGroup.Combat && current.Category != "Relics";

        /// <summary>Makes an event happen now in the skill being trained. False if none can.</summary>
        public bool Appear(SkillAction during, string id = null)
        {
            if (!CanHappenIn(during)) return false;
            var choices = RandomEventCatalog.For(during.Skill.Id, last);
            if (id != null) choices.RemoveAll(e => e.Id != id);
            if (choices.Count == 0) { PlanNext(); return false; }
            Begin(choices[Random.Next(choices.Count)], during, Random.Next(100), WaitSeconds, DrawKeepsake());
            Changed?.Invoke();
            return true;
        }

        private void Begin(RandomEvent what, SkillAction during, int dice, float seconds, int keepsake)
        {
            Waiting = what; action = during; roll = dice; SecondsLeft = seconds; keepsakeLot = keepsake;
            prizes = new EventPrize[what.Choices.Length];
            for (int i = 0; i < prizes.Length; i++)
                prizes[i] = PrizeFor(during, what.Choices[i].Gift, what.Choices[i].IsRisky ? RiskySeconds : SafeSeconds);
        }

        /// <summary>What this choice gives (for a risky one: if it goes well).</summary>
        public EventPrize Prize(int choice) => prizes[choice];

        /// <summary>The player answers. Gives the prize and returns what happened, or null if there is no such choice.</summary>
        public string Choose(int choice)
        {
            if (Waiting == null || IsHeld || choice < 0 || choice >= Waiting.Choices.Length) return null;
            var picked = Waiting.Choices[choice];
            var prize = prizes[choice];
            string text = picked.IsRisky && roll >= RiskyPercent ? picked.Failed : string.Format(picked.Done, Give(prize));
            GiveKeepsake();
            End();
            return text;
        }

        /// <summary>The player walks past it, or it has waited long enough.</summary>
        public void Leave()
        {
            if (Waiting != null) End();
        }

        private void End()
        {
            last = Waiting.Id;
            Waiting = null; action = null; prizes = null; SecondsLeft = 0f; keepsakeLot = 0;
            PlanNext();
            Changed?.Invoke();
        }

        private string Give(EventPrize prize)
        {
            switch (prize.Gift)
            {
                case EventGift.Xp: session.Skills.AddXp(prize.Skill.Id, prize.Amount); return prize.ToString();
                case EventGift.Gold: addGold(prize.Amount); return prize.ToString();
            }
            if (session.Inventory.Add(prize.Item.Id, prize.Amount)) return prize.ToString();
            long gold = Math.Max(1, session.SellPrice(prize.Amount, prize.Item));
            addGold(gold);
            return $"{prize} (no room in your bank, so you sold it for {gold:N0} gold)";
        }

        // How much this much time is worth -----------------------------------------------------

        /// <summary>What <paramref name="seconds"/> of this work is worth, without the player's bonuses.</summary>
        public EventPrize PrizeFor(SkillAction during, EventGift gift, double seconds)
        {
            var rod = session.Runner.CatchToolFor(during);
            var table = session.Runner.CatchTableFor(during);
            double cast = during.CatchesFromTool ? Math.Max(1, CatchOdds.BiteSeconds(rod, null, during.Duration)) : Math.Max(.1, during.Duration);
            if (gift == EventGift.Items && Materials(during, table, cast, seconds) is { } items) return items;
            if (gift == EventGift.Xp)
            {
                double xp = during.CatchesFromTool ? CatchOdds.ExpectedXp(table, null) : during.XpFor(session.Skills);
                return new EventPrize(EventGift.Xp, Math.Max(1, (long)(xp * seconds / cast)), null, during.Skill);
            }
            double value = 0;
            if (during.CatchesFromTool)
                for (int i = 0; i < table.Count; i++) value += (table[i].item?.BaseValue ?? 0) * CatchOdds.Percent(table, i, null) / 100.0 / cast;
            else if (during.Item != null) value = during.Item.ValueEach / SecondsFor(during, 0);
            return new EventPrize(EventGift.Gold, Math.Max(1, (long)(value * seconds)));
        }

        // Gathering gives more of what is being gathered; crafting gives a material it uses. Null if nothing fits in the time.
        private EventPrize? Materials(SkillAction during, IReadOnlyList<CatchEntry> table, double cast, double seconds)
        {
            if (during.CatchesFromTool)
            {
                int most = -1;
                for (int i = 0; i < table.Count; i++)
                    if (table[i].item != null && !table[i].junk && !table[i].rare && (most < 0 || table[i].weight > table[most].weight)) most = i;
                return most < 0 ? null : Some(table[most].item, seconds / cast);
            }
            if (during.Skill.Group == SkillGroup.Gathering) return during.Item == null ? null : Some(during.Item, seconds / SecondsFor(during, 0));
            EventPrize? best = null;
            foreach (var part in during.Ingredients)
                if (part.item != null && database.FindSourceAction(part.item.Id) != null && Some(part.item, seconds / SecondsToMake(part.item)) is { } some
                    && (best == null || some.Amount > best.Value.Amount)) best = some;
            return best;

            static EventPrize? Some(ItemDefinition item, double count) => count < 1 ? null : new EventPrize(EventGift.Items, (long)count, item);
        }

        /// <summary>How long one of this item takes to make from nothing, gathering its materials too.</summary>
        public double SecondsToMake(ItemDefinition item, int depth = 0)
        {
            if (item == null) return UnknownSeconds;
            if (secondsToMake.TryGetValue(item, out double known)) return known;
            var source = database?.FindSourceAction(item.Id);
            if (source == null || source.CatchesFromTool || source.Item != item || depth > 8) return UnknownSeconds;
            double seconds = SecondsFor(source, depth);
            if (depth == 0) secondsToMake[item] = seconds;
            return seconds;
        }

        private double SecondsFor(SkillAction source, int depth)
        {
            double seconds = source.Duration;
            foreach (var part in source.Ingredients) seconds += Math.Max(1, part.quantity) * SecondsToMake(part.item, depth + 1);
            return Math.Max(.1, seconds / Math.Max(1, source.Quantity));
        }

        // Save ----------------------------------------------------------------------------------

        public void Save(SaveData data)
        {
            data.randomEventNextIn = NextIn;
            data.randomEventLast = last;
            data.randomEventId = Waiting?.Id ?? "";
            data.randomEventAction = action?.Id ?? "";
            data.randomEventRoll = roll;
            data.randomEventSecondsLeft = SecondsLeft;
            data.randomEventKeepsake = keepsakeLot;
        }

        public void Restore(SaveData data)
        {
            last = data.randomEventLast ?? "";
            if (data.randomEventNextIn > 0) NextIn = Math.Min(LongestGap, data.randomEventNextIn);
            var what = RandomEventCatalog.Find(data.randomEventId);
            var during = string.IsNullOrEmpty(data.randomEventAction) ? null : database?.FindAction(data.randomEventAction);
            if (what == null || !CanHappenIn(during) || data.randomEventSecondsLeft <= 0) return;
            Begin(what, during, Math.Clamp(data.randomEventRoll, 0, 99), Math.Min(WaitSeconds, data.randomEventSecondsLeft), Math.Clamp(data.randomEventKeepsake, 0, Lots));
        }
    }
}
