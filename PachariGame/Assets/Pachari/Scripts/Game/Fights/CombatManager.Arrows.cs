using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What a bow or crossbow shoots. Stone arrows do what the weapon does and better kinds add to it. Without any the player shoots makeshift ones: they
    /// never run out, always pierce and do half the damage. As with the potions, the kind in the slot goes first and then the others in the bank, and an empty
    /// slot means none. Unlike them it is the best first, and it is the same with friends and in the tower. Every forecast counts what is really there.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>Arrows and bolts are picked up again: one is used up for this many shots. So the ammo for an hour of fighting is about five minutes of work.</summary>
        public const int ShotsPerAmmo = 10;
        /// <summary>What a shot without arrows or bolts still does.</summary>
        public const float MakeshiftDamage = .5f;
        private int shotsWithAmmo;

        /// <summary>
        /// For time away from before the game knew makeshift arrows, and only for that: a bow without arrows shoots as before, one lasts five shots, they add 10 to 15% and
        /// only the kind in the slot is shot. See GameSession.Arrows.
        /// </summary>
        internal bool OldArrowRule { get; set; }
        private const int OldShotsPerAmmo = 5;
        private int Shots => OldArrowRule ? OldShotsPerAmmo : ShotsPerAmmo;
        /// <summary>What a kind added then: 10, 11, 11, 12, 12 and so on up to 15.</summary>
        private static int OldPercent(ItemDefinition ammo) => 10 + (ammo.AmmoDamagePercent / 2 + 1) / 2;

        /// <summary>A running quest still asks for this item, set by the session. It is never shot unless the player puts it in the slot.</summary>
        internal Func<string, bool> IsAskedFor;

        // While a forecast looks at the time with one kind, or at the time without any.
        private bool assumesArrows;
        private ItemDefinition assumedArrows;

        /// <summary>The arrow or bolt of the next shot; null when it is a makeshift one.</summary>
        public ItemDefinition AmmoInUse => AmmoFor(ActiveSkillId);

        /// <summary>The same for any class: what an archer would shoot with now.</summary>
        public ItemDefinition AmmoFor(string style)
        {
            if (style != "ranged" || inventory == null) return null;
            if (assumesArrows) return assumedArrows;
            if (WornNow("ranged", EquipmentSlot.Ammo) is not { } loaded) return null;
            return IsShot(loaded) ? loaded : NextOtherArrows(loaded, null);
        }

        /// <summary>An archer has nothing but makeshift arrows or bolts for the next shot.</summary>
        public bool IsMakeshift(string style) => !OldArrowRule && ValidStyle(style) == "ranged" && HasRequiredWeapon("ranged") && AmmoFor("ranged") == null;

        /// <summary>"Makeshift Arrows", or "Makeshift Bolts" with a crossbow in hand.</summary>
        public string MakeshiftName => HoldsCrossbow ? "Makeshift Bolts" : "Makeshift Arrows";

        /// <summary>On the ammo slot while none are shot.</summary>
        public string NoAmmoText => $"{MakeshiftName} do half the damage. Put {AmmoWord} from your bank here. Woodworking makes them, and the Shop sells the first ones.";

        /// <summary>The first kind for the weapon in hand. Its picture stands for the makeshift ones, and pale.</summary>
        public ItemDefinition FirstAmmo => ArrowKinds.LastOrDefault(i => i.AmmoFitsWeapon(WornNow("ranged", EquipmentSlot.Tool)) || WornNow("ranged", EquipmentSlot.Tool) == null && !i.IsBoltAmmo);

        /// <summary>With fewer the slot warns: less than about 20 minutes of shooting.</summary>
        public const int FewArrows = 50;

        // It fits the weapon, the level is high enough, and there is one.
        private bool IsShot(ItemDefinition ammo) => IsShotBy(WornNow("ranged", EquipmentSlot.Tool), ammo);
        private bool IsShotBy(ItemDefinition weapon, ItemDefinition ammo) => skills.GetLevel("ranged") >= ammo.RequiredSkillLevel && ammo.AmmoFitsWeapon(weapon)
            && inventory.Count(ammo.Id) > 0;

        /// <summary>What this bow or crossbow would shoot first if it were in the hands; null for makeshift ones.</summary>
        internal ItemDefinition ArrowsFor(ItemDefinition weapon)
        {
            if (inventory == null || weapon == null || WornNow("ranged", EquipmentSlot.Ammo) is not { } loaded) return null;
            return IsShotBy(weapon, loaded) ? loaded : OldArrowRule ? null
                : ArrowKinds.FirstOrDefault(kind => IsShotBy(weapon, kind) && !inventory.IsLocked(kind.Id) && IsAskedFor?.Invoke(kind.Id) != true);
        }

        // Every arrow and bolt of the game, the best first.
        private ItemDefinition[] arrowKinds;
        private ItemDefinition[] ArrowKinds => arrowKinds ??= database == null ? Array.Empty<ItemDefinition>()
            : database.GearFor("ranged", EquipmentSlot.Ammo).Where(i => i.IsAmmo).OrderByDescending(i => i.AmmoDamagePercent).ToArray();

        // Locked ones are being kept for something, and what a quest asks for is for the quest.
        private ItemDefinition NextOtherArrows(ItemDefinition loaded, HashSet<ItemDefinition> without)
        {
            if (OldArrowRule) return null;
            foreach (var kind in ArrowKinds)
                if (kind != loaded && inventory.Count(kind.Id) > 0 && without?.Contains(kind) != true && IsShot(kind) && !inventory.IsLocked(kind.Id) && IsAskedFor?.Invoke(kind.Id) != true) return kind;
            return null;
        }

        /// <summary>The kinds that are shot one after the other from now on, with how many there are. Makeshift ones come after them.</summary>
        public List<(ItemDefinition ammo, long count)> ArrowsInOrder()
        {
            var order = new List<(ItemDefinition, long)>();
            if (assumesArrows)
            {
                if (assumedArrows != null) order.Add((assumedArrows, Plenty));
                return order;
            }
            if (inventory == null || WornNow("ranged", EquipmentSlot.Ammo) is not { } loaded) return order;
            if (IsShot(loaded)) order.Add((loaded, inventory.Count(loaded.Id)));
            var seen = new HashSet<ItemDefinition>();
            while (NextOtherArrows(loaded, seen) is { } next)
            {
                order.Add((next, inventory.Count(next.Id)));
                seen.Add(next);
            }
            return order;
        }

        // More than any fight shoots.
        private const long Plenty = 1_000_000;

        /// <summary>How many arrows or bolts are left for the weapon in hand, of all kinds that would be shot.</summary>
        public long ArrowsHeld => ArrowsInOrder().Sum(a => a.count);

        /// <summary>For the pages of a raid and the tower: what is shot now and how many are left, or that there are none. Empty for the other classes.</summary>
        public string ArrowLine(string style) => ValidStyle(style) != "ranged" ? "" : AmmoFor("ranged") is { } now ? $"{now.DisplayName}: {ArrowsHeld:N0} left"
            : IsMakeshift(style) ? MakeshiftText : "";

        /// <summary>The strongest that an archer would come to, for the most damage they can do.</summary>
        internal ItemDefinition BestArrows => ArrowsInOrder().Select(a => a.ammo).OrderByDescending(a => a.AmmoDamagePercent).FirstOrDefault();

        // What the arrows make of a hit.
        private float ArrowFactor => ActiveSkillId != "ranged" ? 1f : AmmoInUse is { } ammo ? 1f + (OldArrowRule ? OldPercent(ammo) : ammo.AmmoDamagePercent) / 100f
            : OldArrowRule ? 1f : MakeshiftDamage;

        private void ConsumeAmmo()
        {
            var ammo = AmmoInUse;
            if (ammo == null || ++shotsWithAmmo < Shots) return;
            shotsWithAmmo = 0;
            inventory.TryRemove(ammo.Id, 1);
            if (away != null && !elsewhere) away.CountAmmo(ammo);
            if (!assumesArrows && !OldArrowRule && AmmoInUse == null) ArrowsOut?.Invoke(ammo);
        }

        /// <summary>The last arrow or bolt was shot: from now on they are makeshift.</summary>
        public event Action<ItemDefinition> ArrowsOut;

        // Reads an estimate as if only this kind were shot; null is makeshift ones.
        private T WithArrows<T>(ItemDefinition kind, Func<T> read)
        {
            var before = (assumesArrows, assumedArrows);
            (assumesArrows, assumedArrows) = (true, kind);
            try { return read(); }
            finally { (assumesArrows, assumedArrows) = before; }
        }

        // ---- How long they last ----

        // So many of this kind against the current enemy, the waits between two enemies counted.
        private double SecondsWith(ItemDefinition kind, long count) => WithArrows(kind, () =>
            count * (double)Shots * LastingAttackInterval * (1 + RespawnDelaySeconds / EstimatedFightSeconds));

        /// <summary>The seconds until the arrows for the current enemy are gone; infinite for the other classes, 0 when none are left.</summary>
        private double SecondsWithArrows
        {
            get
            {
                if (ActiveSkillId != "ranged" || OldArrowRule && AmmoInUse == null) return double.PositiveInfinity;
                double seconds = 0;
                foreach (var (kind, count) in ArrowsInOrder())
                    seconds += SecondsWith(kind, count);
                return seconds;
            }
        }

        /// <summary>
        /// The weakest kind that is shot against the current enemy in this time, for a judgement that has to hold until its end. Null when the arrows are gone before.
        /// </summary>
        private ItemDefinition ArrowsForTime(double seconds)
        {
            ItemDefinition weakest = null;
            double lasts = 0;
            foreach (var (kind, count) in ArrowsInOrder())
            {
                if (weakest == null || kind.AmmoDamagePercent < weakest.AmmoDamagePercent) weakest = kind;
                if ((lasts += SecondsWith(kind, count)) >= seconds) return weakest;
            }
            return null;
        }

        // ---- Dungeons ----

        /// <summary>The arrows one run takes at worst: some more than the unluckiest run shot.</summary>
        private const double SpareArrowsShare = 1.1;
        private const int SpareArrows = 2;

        /// <summary>
        /// The arrows that a run of this dungeon is judged with: the weakest kind that is shot in it, when all of them together last to its end even with the worst luck. Null means
        /// makeshift ones, for whoever has too few as well: their run is judged as if they had none, so nothing is called safe that is only safe while the arrows last.
        /// </summary>
        /// <param name="rest">For the run that goes on now: only what is left of it.</param>
        private ItemDefinition RunArrows(DungeonDefinition dungeon, string style, bool rest = false)
        {
            if (style != "ranged") return null;
            if (assumesArrows) return assumedArrows;
            rest &= activeDungeon == dungeon && ActiveSkillId == "ranged" && IsActive && !IsBetweenRuns;
            ItemDefinition weakest = null;
            long held = 0;
            foreach (var (kind, count) in ArrowsInOrder())
            {
                if (weakest == null || kind.AmmoDamagePercent < weakest.AmmoDamagePercent) weakest = kind;
                if ((held += count) >= ArrowsNeeded(dungeon, weakest, rest)) return weakest;
            }
            return null;
        }

        private long ArrowsNeeded(DungeonDefinition dungeon, ItemDefinition kind, bool rest)
        {
            var from = NeedWith(dungeon, "ranged", kind).arrowsFrom;
            double shot = from[0];
            if (rest)
            {
                // The wave that goes on, by what is left of it, and all after it.
                double after = waveIndex + 1 < from.Length ? from[waveIndex + 1] : 0;
                double here = (IsEnemyRespawning ? enemiesLeftInWave : enemiesLeftInWave - 1 + Math.Max(0.0, enemyHealth) / CurrentEnemy.MaximumHealth) / dungeon.Waves[waveIndex].Count;
                shot = after + (from[waveIndex] - after) * Math.Min(1, here);
            }
            return (long)Math.Ceiling(shot * SpareArrowsShare) + SpareArrows;
        }

        /// <summary>Some arrows or bolts are there, but too few for a run, and without them it could go wrong.</summary>
        private bool ArrowsRunLowFor(DungeonDefinition dungeon) =>
            !OldArrowRule && ActiveSkillId == "ranged" && AmmoInUse != null && RunArrows(dungeon, "ranged") == null && !NeedOf(dungeon).IsHarmless;
    }
}
