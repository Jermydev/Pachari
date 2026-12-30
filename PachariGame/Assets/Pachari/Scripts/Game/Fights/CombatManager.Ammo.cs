using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What a hit uses up: the arrows of a bow, the bolts of a crossbow and the runes of a mage's spells. One rule for both classes. The first kind does what the weapon does and
    /// better ones add to it. Without any an archer shoots makeshift arrows, which always pierce, and a mage casts weak spells, which have no element: those never run out and do
    /// half the damage. The best kind goes first and then the others in the bank. An archer has a slot for the kind that goes before all others, and an empty slot means none; a
    /// mage only chooses the element, and another one is never used. A staff takes two runes for a spell, all else one for a hit. It is the same with friends and in the tower. Every forecast counts what is really there.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>What a hit without arrows, bolts or runes still does.</summary>
        public const float MakeshiftDamage = .5f;

        /// <summary>
        /// The same for this player. Nobody gives a new mage runes, and without any the first goblins must not be too much: a mage learns with weak spells, which lose
        /// hardly anything at first (3% at level 5, 13% at level 10) and more with each level, until it is half at level 20, after about an hour of fights. An archer has the arrows that came with the first bow.
        /// </summary>
        public float MakeshiftShare(string style) => style == "magic" ? System.Math.Max(MakeshiftDamage, 1 - skills.GetLevel("magic") * skills.GetLevel("magic") / 800f) : MakeshiftDamage;

        // Every sentence about it says "half the damage", and as long as it is less than that, "less damage".
        private string InWords(string text, string style) => MakeshiftShare(ValidStyle(style)) > MakeshiftDamage ? text.Replace("half the damage", "less damage") : text;

        /// <summary>An archer and a mage use something up with every hit, a knight nothing.</summary>
        public static bool UsesAmmo(string style) => style is "ranged" or "magic";

        /// <summary>
        /// For time away from before the game knew makeshift arrows, and only for that: a bow without arrows shoots as before, they add 10 to 15% and only the
        /// kind in the slot is shot. One lasted five shots then and is ten arrows now, so a shot takes two. See GameSession.Ammo.
        /// </summary>
        internal bool OldArrowRule { get; set; }
        /// <summary>The same for the runes, which came later: a spell takes nothing and has its element.</summary>
        internal bool OldRuneRule { get; set; }
        private bool IsOldRule(string style) => style == "magic" ? OldRuneRule : style == "ranged" && OldArrowRule;
        /// <summary>Every shot and every spell of a wand takes one, a spell of a staff two. What a special attack adds takes none.</summary>
        internal int AmmoPerHit(string style) => style == "magic" ? MageWeapons.RunesFor(EquippedFocus) : style == "ranged" && OldArrowRule ? 2 : 1;
        /// <summary>What a kind added then: 10, 11, 11, 12, 12 and so on up to 15.</summary>
        private static int OldPercent(ItemDefinition ammo) => 10 + (ammo.AmmoDamagePercent / 2 + 1) / 2;

        /// <summary>A running quest still asks for this item, set by the session. It is never used unless the player puts it in the slot.</summary>
        internal Func<string, bool> IsAskedFor;

        // While a forecast looks at the time with one kind, or at the time without any.
        private bool assumesAmmo;
        private ItemDefinition assumedAmmo;

        /// <summary>The arrow, bolt or rune of the next hit; null when it is a makeshift one.</summary>
        public ItemDefinition AmmoInUse => AmmoFor(ActiveSkillId);

        /// <summary>The same for any class: what an archer would shoot with now, or a mage cast with.</summary>
        public ItemDefinition AmmoFor(string style)
        {
            if (!UsesAmmo(style) || inventory == null || style == "magic" && OldRuneRule) return null;
            if (assumesAmmo) return assumedAmmo;
            if (style == "magic") return NextOther(RunesOf(Element), null, null);
            if (LoadedAmmo is not { } loaded) return null;
            return IsUsed(loaded) ? loaded : OldArrowRule ? null : NextOther(ArrowKinds, loaded, null);
        }

        /// <summary>An archer has nothing but makeshift arrows or bolts for the next shot, or a mage nothing but a weak spell.</summary>
        public bool IsMakeshift(string styleId) => ValidStyle(styleId) is var style && UsesAmmo(style) && !IsOldRule(style) && HasRequiredWeapon(style) && AmmoFor(style) == null;

        /// <summary>"Makeshift Arrows", "Makeshift Bolts" with a crossbow in hand, or "Weak spell".</summary>
        public string MakeshiftName(string style) => style == "magic" ? AmmoWords.WeakSpell : HoldsCrossbow ? "Makeshift Bolts" : "Makeshift Arrows";

        /// <summary>On the slot while there are none.</summary>
        public string NoAmmoText(string style) => style == "magic" ? InWords(AmmoWords.WeakSpellsText, style)
            : $"{MakeshiftName(style)} do half the damage. Put {AmmoWord(style)} from your bank here. Woodworking makes them, and the Shop sells the first ones.";

        /// <summary>For the pages of a raid and the tower: what is used now and how many are left, or that there are none. Empty for a knight.</summary>
        public string AmmoLine(string styleId) => ValidStyle(styleId) is var style && AmmoFor(style) is { } now ? $"{now.DisplayName}{(now.IsRune ? "s" : "")}: {AmmoHeld(style):N0} left"
            : IsMakeshift(style) ? MakeshiftText(style) : "";

        /// <summary>The first kind for the weapon in hand, or of the element. Its picture stands for the makeshift ones, and pale.</summary>
        public ItemDefinition FirstAmmo(string style) => style == "magic" ? RunesOf(Element).LastOrDefault()
            : ArrowKinds.LastOrDefault(i => i.AmmoFitsWeapon(WornNow("ranged", EquipmentSlot.Tool)) || WornNow("ranged", EquipmentSlot.Tool) == null && !i.IsBoltAmmo);

        /// <summary>With fewer the slot warns: less than about 20 minutes of shooting.</summary>
        internal bool IsLowOnAmmo(string style, long count) => count < FewAmmo * AmmoPerHit(style);
        private const int FewAmmo = 500;

        private ItemDefinition LoadedAmmo => WornNow("ranged", EquipmentSlot.Ammo);

        // It fits the weapon, the level is high enough, and there is one.
        private bool IsUsed(ItemDefinition ammo) => IsUsedBy(ammo.IsRune ? null : WornNow("ranged", EquipmentSlot.Tool), ammo);
        private bool IsUsedBy(ItemDefinition weapon, ItemDefinition ammo) => skills.GetLevel(ammo.EquipmentSkillId) >= ammo.RequiredSkillLevel && ammo.AmmoFitsWeapon(weapon)
            && inventory.Count(ammo.Id) > 0;

        /// <summary>What this bow or crossbow would shoot first if it were in the hands; null for makeshift ones.</summary>
        internal ItemDefinition ArrowsFor(ItemDefinition weapon)
        {
            if (inventory == null || weapon == null || LoadedAmmo is not { } loaded) return null;
            return IsUsedBy(weapon, loaded) ? loaded : OldArrowRule ? null : ArrowKinds.FirstOrDefault(kind => IsUsedBy(weapon, kind) && !IsKept(kind));
        }

        // Every arrow and bolt of the game, and every rune by its element, the best first.
        private ItemDefinition[] arrowKinds;
        private Dictionary<CombatDamageType, ItemDefinition[]> runeKinds;
        private ItemDefinition[] ArrowKinds => arrowKinds ??= AmmoOf("ranged").ToArray();
        private ItemDefinition[] RunesOf(CombatDamageType element) =>
            (runeKinds ??= AmmoOf("magic").GroupBy(i => i.RuneElement).ToDictionary(g => g.Key, g => g.ToArray())).TryGetValue(element, out var kinds) ? kinds : Array.Empty<ItemDefinition>();
        private IEnumerable<ItemDefinition> AmmoOf(string style) => database == null ? Enumerable.Empty<ItemDefinition>()
            : database.GearFor(style, EquipmentSlot.Ammo).Where(i => i.IsAmmo).OrderByDescending(i => i.AmmoDamagePercent);

        // Locked ones are being kept for something, and what a quest asks for is for the quest.
        private bool IsKept(ItemDefinition kind) => inventory.IsLocked(kind.Id) || IsAskedFor?.Invoke(kind.Id) == true;

        private ItemDefinition NextOther(ItemDefinition[] kinds, ItemDefinition loaded, HashSet<ItemDefinition> without)
        {
            foreach (var kind in kinds)
                if (kind != loaded && inventory.Count(kind.Id) > 0 && without?.Contains(kind) != true && IsUsed(kind) && !IsKept(kind)) return kind;
            return null;
        }

        /// <summary>The kinds that are used one after the other from now on, with how many there are. Makeshift ones come after them.</summary>
        public List<(ItemDefinition ammo, long count)> AmmoInOrder(string style)
        {
            var order = new List<(ItemDefinition, long)>();
            if (!UsesAmmo(style) || inventory == null || style == "magic" && OldRuneRule) return order;
            if (assumesAmmo)
            {
                if (assumedAmmo != null) order.Add((assumedAmmo, Plenty));
                return order;
            }
            return style == "magic" ? RunesInOrder(Element) : ArrowsInOrder();
        }

        private List<(ItemDefinition ammo, long count)> ArrowsInOrder()
        {
            var order = new List<(ItemDefinition, long)>();
            if (LoadedAmmo is not { } loaded) return order;
            if (IsUsed(loaded)) order.Add((loaded, inventory.Count(loaded.Id)));
            if (!OldArrowRule) AddOthers(order, ArrowKinds, loaded);
            return order;
        }

        private List<(ItemDefinition ammo, long count)> RunesInOrder(CombatDamageType element)
        {
            var order = new List<(ItemDefinition, long)>();
            AddOthers(order, RunesOf(element), null);
            return order;
        }

        private void AddOthers(List<(ItemDefinition, long)> order, ItemDefinition[] kinds, ItemDefinition loaded)
        {
            var seen = new HashSet<ItemDefinition>();
            while (NextOther(kinds, loaded, seen) is { } next)
            {
                order.Add((next, inventory.Count(next.Id)));
                seen.Add(next);
            }
        }

        // More than any fight uses.
        private const long Plenty = 1_000_000;

        /// <summary>How many arrows or bolts are left for the weapon in hand, or runes of the element, of all kinds that would be used.</summary>
        public long AmmoHeld(string style) => AmmoInOrder(style).Sum(a => a.count);

        /// <summary>How many runes of this element a mage could cast with now, of all kinds together.</summary>
        public long RunesHeld(CombatDamageType element) => inventory == null ? 0 : RunesInOrder(element).Sum(a => a.count);

        /// <summary>The best rune of this element that a mage could cast with now; null when there is none.</summary>
        internal ItemDefinition BestRune(CombatDamageType element) => inventory == null ? null : NextOther(RunesOf(element), null, null);

        /// <summary>The strongest that this class would come to, for the most damage it can do.</summary>
        internal ItemDefinition BestAmmo(string style) => AmmoInOrder(style).Select(a => a.ammo).OrderByDescending(a => a.AmmoDamagePercent).FirstOrDefault();

        // What the arrows or runes make of a hit.
        private float AmmoFactor => !UsesAmmo(ActiveSkillId) ? 1f : AmmoInUse is { } ammo ? 1f + (IsOldRule(ActiveSkillId) ? OldPercent(ammo) : ammo.AmmoDamagePercent) / 100f
            : IsOldRule(ActiveSkillId) ? 1f : MakeshiftShare(ActiveSkillId);

        private void ConsumeAmmo()
        {
            var ammo = AmmoInUse;
            if (ammo == null) return;
            long used = Math.Min(AmmoPerHit(ActiveSkillId), inventory.Count(ammo.Id));
            inventory.TryRemove(ammo.Id, used);
            if (away != null && !elsewhere) away.CountAmmo(ammo, used);
            if (!assumesAmmo && !IsOldRule(ActiveSkillId) && AmmoInUse == null) AmmoOut?.Invoke(ammo);
        }

        /// <summary>The last arrow, bolt or rune was used: from now on they are makeshift.</summary>
        public event Action<ItemDefinition> AmmoOut;

        // Reads an estimate as if only this kind were used; null is makeshift ones.
        private T WithAmmo<T>(ItemDefinition kind, Func<T> read)
        {
            var before = (assumesAmmo, assumedAmmo);
            (assumesAmmo, assumedAmmo) = (true, kind);
            try { return read(); }
            finally { (assumesAmmo, assumedAmmo) = before; }
        }

        // ---- How long they last ----

        // So many of this kind against the current enemy, the waits between two enemies counted.
        private double SecondsWith(ItemDefinition kind, long count) => WithAmmo(kind, () =>
            count / (double)AmmoPerHit(ActiveSkillId) * LastingAttackInterval * (1 + RespawnDelaySeconds / EstimatedFightSeconds));

        /// <summary>
        /// The weakest kind that is used against the current enemy in this time, for a judgement that has to hold until its end. Null when all are gone before.
        /// </summary>
        private ItemDefinition AmmoForTime(double seconds)
        {
            ItemDefinition weakest = null;
            double lasts = 0;
            foreach (var (kind, count) in AmmoInOrder(ActiveSkillId))
            {
                if (weakest == null || kind.AmmoDamagePercent < weakest.AmmoDamagePercent) weakest = kind;
                if ((lasts += SecondsWith(kind, count)) >= seconds) return weakest;
            }
            return null;
        }

        // ---- Dungeons ----

        /// <summary>What one run takes at worst: some more than the unluckiest run used.</summary>
        private const double SpareAmmoShare = 1.1;
        private const int SpareAmmo = 20;

        /// <summary>
        /// The arrows or runes that a run of this dungeon is judged with: the weakest kind that is used in it, when all of them together last to its end even with the worst luck. Null
        /// means makeshift ones, for whoever has too few as well: their run is judged as if they had none, so nothing is called safe that is only safe while they last.
        /// </summary>
        /// <param name="rest">For the run that goes on now: only what is left of it.</param>
        private ItemDefinition RunAmmo(DungeonDefinition dungeon, string style, bool rest = false)
        {
            if (!UsesAmmo(style)) return null;
            if (assumesAmmo) return assumedAmmo;
            rest &= activeDungeon == dungeon && ActiveSkillId == style && IsActive && !IsBetweenRuns;
            ItemDefinition weakest = null;
            long held = 0;
            foreach (var (kind, count) in AmmoInOrder(style))
            {
                if (weakest == null || kind.AmmoDamagePercent < weakest.AmmoDamagePercent) weakest = kind;
                if ((held += count) >= AmmoNeeded(dungeon, style, weakest, rest)) return weakest;
            }
            return null;
        }

        private long AmmoNeeded(DungeonDefinition dungeon, string style, ItemDefinition kind, bool rest)
        {
            var from = NeedWith(dungeon, style, kind).ammoFrom;
            double used = from[0];
            if (rest)
            {
                // The wave that goes on, by what is left of it, and all after it.
                double after = waveIndex + 1 < from.Length ? from[waveIndex + 1] : 0;
                double here = (IsEnemyRespawning ? enemiesLeftInWave : enemiesLeftInWave - 1 + Math.Max(0.0, enemyHealth) / CurrentEnemy.MaximumHealth) / dungeon.Waves[waveIndex].Count;
                used = after + (from[waveIndex] - after) * Math.Min(1, here);
            }
            return (long)Math.Ceiling(used * SpareAmmoShare) + SpareAmmo;
        }
    }
}
