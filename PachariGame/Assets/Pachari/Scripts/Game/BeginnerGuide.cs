using System;
using System.Linq;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a beginner tip is about. The screen decides where each one points.</summary>
    public enum GuideTarget { FirstTree, BankIcon, SellButtons, QuestsIcon, NextGear, FirstFight, PotionSlot, HelpButton, Nothing }

    /// <summary>One short tip: its words and what it points at.</summary>
    public sealed class GuideTip
    {
        public string Id { get; }
        public string Text { get; }
        public GuideTarget Target { get; }
        public GuideTip(string id, string text, GuideTarget target) { Id = id; Text = PachariLocalization.Get("guide." + id, text); Target = target; }
    }

    /// <summary>
    /// The beginner tips of a new profile: ten short ones, one at a time, each waiting for the player to do
    /// the real thing it talks about. Skipping, and where the player is up to, are saved with the profile.
    /// Plain C#: the screen checks the player's actions and calls <see cref="Advance"/>.
    /// </summary>
    public sealed class BeginnerGuide
    {
        /// <summary>The first fight, the only one open at level 1. Any first weapon wins it for hours and saves the starter
        /// potions; bare hands drink them all and sometimes fall (see BeginnerFightTests). So the weapon has its tip before the fight.</summary>
        public const string FirstAreaId = "goblin_forest", FirstEnemyId = "goblin_scout";

        /// <summary>
        /// The quests come first and the selling late: the first quests ask for the first things a new player gathers, and for the first fight. Until
        /// something is sold that tip stands on every page, where it would hide what the quests lead to, and nothing needs the gold of the first logs.
        /// </summary>
        public static readonly GuideTip[] Tips =
        {
            new("tree", "Welcome. Click a tree in Woodcutting: the chopping carries on by itself.", GuideTarget.FirstTree),
            new("bank", "What you gather waits in the Bank. Click it to look.", GuideTarget.BankIcon),
            new("quest", "Quests pay gold and XP. Click Quests to see yours.", GuideTarget.QuestsIcon),
            new("weapon", "Make a weapon before you fight. Open Combat and choose a class: the box there shows you how.", GuideTarget.NextGear),
            new("fight", "With your weapon on, pick Goblin Forest, then the Goblin Scout, and press Fight. Bare hands use up your potions.", GuideTarget.FirstFight),
            new("gear", "Falling costs XP. Make a helmet, chest, legs and boots too: the box there shows you how.", GuideTarget.NextGear),
            new("potion", "The potion slot drinks a potion for you when your health is low.", GuideTarget.PotionSlot),
            new("sell", "Sell what you don't need: gold buys upgrades. \"Sell automatically\" does it for you.", GuideTarget.SellButtons),
            new("help", "The ? button explains the page you are on. It glows until you have read it.", GuideTarget.HelpButton),
            new("away", "You can close the game. Your work carries on for up to 48 hours.", GuideTarget.Nothing),
        };

        /// <summary>What the weapon tip says once there is a weapon in the bank.</summary>
        public static string WeaponWaits(string skillName) =>
            string.Format(PachariLocalization.Get("guide.weapon_waits", "Your weapon is in the bank. Open Combat, choose {0} and click Put it on."), skillName);

        /// <summary>The order in saves from before 20 December 2026, which kept a number and no name. Two of those tips are gone: the
        /// one after the arrow stands for them. A fight that was still to come waits for the weapon now.</summary>
        private static readonly string[] OldOrder = { "tree", "tree", "bank", "sell", "quest", "weapon", "weapon", "gear", "potion", "away" };

        /// <summary>True while tips are being shown. New profiles start with it on; older ones never had it.</summary>
        public bool Active { get; private set; }
        /// <summary>The tip the player is up to (Tips.Length when they are all done).</summary>
        public int Step { get; private set; }

        public event Action Changed;

        public bool Finished => Step >= Tips.Length;
        public GuideTip Current => Active && !Finished ? Tips[Step] : null;
        /// <summary>"Tip 3 of 10": every tip counts, also one that was done before it could show.</summary>
        public string CountText => $"Tip {Math.Min(Step + 1, Tips.Length)} of {Tips.Length}";
        /// <summary>One thing at a time: while there are tips, no help window opens by itself.</summary>
        public bool HoldsHelpBack => Current != null;

        /// <summary>Begins (or begins again) from the first tip.</summary>
        public void Start()
        {
            Active = true;
            Step = 0;
            Changed?.Invoke();
        }

        /// <summary>The player did what the current tip asked, or dismissed it.</summary>
        public void Advance()
        {
            if (!Active || Finished) return;
            Step++;
            if (Finished) Active = false;
            Changed?.Invoke();
        }

        /// <summary>"Skip tips": nothing more is shown until they are started again from Settings.</summary>
        public void Skip()
        {
            if (!Active) return;
            Active = false;
            Changed?.Invoke();
        }

        /// <summary>
        /// What the tip about selling points at in the bank: the first thing gathered. Never the seeds, potions and gear of the first day, and
        /// never what a quest still asks for.
        /// </summary>
        public static ItemDefinition FirstToSell(GameSession session, SkillDatabase database) =>
            session.Inventory.Slots.Select(database.FindItem).FirstOrDefault(i => i is { BaseValue: > 0, IsEquipment: false, HealingAmount: 0 }
                && !session.Quests.Wants(i.Id) && database.Get("farming")?.Crops.All(c => c?.SeedItem != i) != false);

        /// <param name="tipId">The tip by name; empty in older saves, which only have the number.</param>
        public void Restore(bool active, int step, string tipId = null)
        {
            if (string.IsNullOrEmpty(tipId) && step >= 0 && step < OldOrder.Length) tipId = OldOrder[step];
            int named = Array.FindIndex(Tips, t => t.Id == tipId);
            // Selling stood before the quests until 22 December 2026. Who was at it then has not seen those tips yet.
            if (tipId == "sell" && step < named) named = Array.FindIndex(Tips, t => t.Id == "quest");
            Step = named >= 0 ? named : Math.Clamp(step, 0, Tips.Length);
            Active = active && !Finished;
        }
    }
}
