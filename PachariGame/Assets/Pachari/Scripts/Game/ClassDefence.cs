using System;
using Pachari.Items;

namespace Pachari.Game
{
    /// <summary>
    /// What each class has besides plain defence: a knight's metal and shield block, an archer's leather dodges, and a
    /// mage's cloth holds a magic barrier. The numbers go by the tier of a piece (the Defence level it needs), so a part
    /// of a set gives a part. The one place for these rules: live fights, estimates, raids and every text read them here.
    /// </summary>
    public static class ClassDefence
    {
        /// <summary>Every knight can parry a little; metal and the shield do the rest. All of it together, with the best shield and the Guard stance, is 76.</summary>
        public const int BaseBlock = 5, MostBlock = 80, MostEvasion = 45;
        /// <summary>What the Guard (or Ward) stance adds to the class's own way of staying alive.</summary>
        public const int StanceBlock = 10, StanceEvasion = 5, StanceBarrier = 3;
        /// <summary>A dodge brings the archer's next shot this much of a whole wait closer.</summary>
        public const double QuickShot = .25;
        /// <summary>In a long fight, as with a boss, the barrier comes back bit by bit: from this moment on, and from empty to
        /// full in the second number of seconds.</summary>
        public const float BarrierWaitSeconds = 30f, BarrierRefillSeconds = 10f;

        // The Defence levels of the eleven armour sets are 1, 10, 20 ... 90 and 95.
        private static int Tier(int level) => level >= 95 ? 10 : Math.Clamp(level / 10, 0, 9);

        // Steep up to steel, so that a knight is the sturdy one from the first copper set on. After steel the defence of the
        // metal grows most, and block only a little.
        private static readonly int[] MetalBlock = { 20, 28, 32, 40, 40, 40, 41, 41, 41, 41, 41 };
        private static readonly int[] LeatherEvasion = { 5, 8, 12, 16, 20, 24, 27, 30, 32, 34, 35 };
        private static readonly int[] ClothBarrier = { 2, 3, 5, 6, 7, 9, 10, 11, 13, 14, 15 };

        /// <summary>What a full set of this tier gives, in percent.</summary>
        public static int SetBlock(int level) => MetalBlock[Tier(level)];
        public static int SetEvasion(int level) => LeatherEvasion[Tier(level)];
        public static int SetBarrier(int level) => ClothBarrier[Tier(level)];

        /// <summary>Extra chance to block a hit, in percent: metal armour and shields.</summary>
        public static int BlockOf(ItemDefinition item) =>
            item == null ? 0 : item.IsShield ? Shields.BlockOf(item)
            : item.ArmourStyle == "melee" ? Part(SetBlock(item.RequiredSkillLevel), item.EquipmentSlot) : 0;

        /// <summary>Chance to dodge a hit, in percent: leather armour.</summary>
        public static int EvasionOf(ItemDefinition item) =>
            item?.ArmourStyle == "ranged" ? Part(SetEvasion(item.RequiredSkillLevel), item.EquipmentSlot) : 0;

        /// <summary>Magic barrier, in percent of maximum health: cloth armour and a spell book.</summary>
        public static int BarrierOf(ItemDefinition item) =>
            item.IsSpellBook() ? MageWeapons.BarrierOfBook(item.RequiredSkillLevel) : item?.ArmourStyle == "magic" ? Part(SetBarrier(item.RequiredSkillLevel), item.EquipmentSlot) : 0;

        /// <summary>The class part of a piece in words, as "+9% block"; empty for everything else.</summary>
        public static string TextOf(ItemDefinition item) =>
            BlockOf(item) is > 0 and var block ? $"+{block}% block" : EvasionOf(item) is > 0 and var evasion ? $"+{evasion}% evasion"
            : BarrierOf(item) is > 0 and var barrier ? $"+{barrier}% barrier" : "";

        /// <summary>What an armour piece does, for the crafting pages: "+12 defence  ·  +4% evasion".</summary>
        public static string ArmourText(ItemDefinition item, string between = " · ")
        {
            if (item == null) return "";
            string text = $"+{item.CombatGuard} defense", own = TextOf(item);
            if (own.Length > 0) text += between + own;
            return item.CombatPower > 0 ? $"{text}{between}+{item.CombatPower} power" : text;
        }

        public static string Explain(string style) => style switch
        {
            "ranged" => "Evasion is your chance to dodge a hit. You lose nothing and your next shot comes sooner. Leather armor gives it.",
            "magic" => "The magic barrier takes the first damage of every fight and is full again for the next enemy. In a long fight it comes back slowly. Robes give it, and a spell book adds to it.",
            _ => "Block is your chance to stop a whole hit. Metal armor and a shield give it."
        };

        // A quarter each in whole percents; what is left over goes to the chest, the legs and the helmet, in this order.
        private static int Part(int set, EquipmentSlot slot)
        {
            int order = slot switch { EquipmentSlot.Chest => 0, EquipmentSlot.Legs => 1, EquipmentSlot.Helmet => 2, _ => 3 };
            return set / 4 + (order < set % 4 ? 1 : 0);
        }
    }

    /// <summary>
    /// How much of a mage's magic barrier is left. Kept as a share, so other robes in the middle of a fight change its size
    /// but never fill it up.
    /// </summary>
    public sealed class MagicBarrier
    {
        private double share = 1, age;

        /// <summary>A new fight.</summary>
        public void Fill() { share = 1; age = 0; }

        /// <summary>A part of it comes back at once.</summary>
        public void GetBack(double part) => share = Math.Min(1, share + part);

        /// <summary>Time in a fight.</summary>
        public void Recover(float seconds)
        {
            double before = Math.Max(age, ClassDefence.BarrierWaitSeconds);
            age += Math.Max(0, seconds);
            if (age > before) share = Math.Min(1, share + (age - before) / ClassDefence.BarrierRefillSeconds);
        }

        /// <summary>How many times its size the barrier can take in a fight of this many seconds.</summary>
        public static double TimesIn(double fightSeconds) =>
            1 + Math.Max(0, fightSeconds - ClassDefence.BarrierWaitSeconds) / ClassDefence.BarrierRefillSeconds;

        public int Left(int maximum) => maximum <= 0 ? 0 : (int)Math.Round(maximum * share);

        /// <summary>The barrier takes what it can of a hit. Returns how much that was.</summary>
        public int Take(int damage, int maximum)
        {
            int taken = Math.Min(Math.Max(0, damage), Left(maximum));
            if (taken > 0) share = Math.Max(0, share - taken / (double)maximum);
            return taken;
        }
    }
}
