using System;
using Pachari.Localization;

namespace Pachari.Game
{
    /// <summary>What a beginner tip is about. The screen decides where each one points.</summary>
    public enum GuideTarget { WoodcuttingRow, FirstAction, BankIcon, SellButtons, QuestsIcon, EquipmentButton, MeleeRow, NextGear, PotionSlot, Nothing }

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
        public static readonly GuideTip[] Tips =
        {
            new("woodcutting", "Welcome. Click Woodcutting in the skill list to start.", GuideTarget.WoodcuttingRow),
            new("tree", "Click a tree to start chopping. It carries on by itself.", GuideTarget.FirstAction),
            new("bank", "What you gather waits in the Bank. Click it to look.", GuideTarget.BankIcon),
            new("sell", "Sell what you don't need: gold buys upgrades. \"Sell automatically\" does it for you.", GuideTarget.SellButtons),
            new("quest", "Quests pay gold and XP. Open Quests and accept the first one.", GuideTarget.QuestsIcon),
            new("tool", "Gear makes you faster. Buy or craft it, then wear it from Equipment (starter gear needs level 10).", GuideTarget.EquipmentButton),
            new("fight", "Ready for a fight? Click Melee, then choose an area and an enemy.", GuideTarget.MeleeRow),
            new("gear", "Falling costs XP. Get a weapon first, then a helmet, chest, legs and boots, one by one.", GuideTarget.NextGear),
            new("potion", "The potion slot drinks a potion for you when your health is low.", GuideTarget.PotionSlot),
            new("away", "You can close the game. Your work carries on for up to 48 hours.", GuideTarget.Nothing),
        };

        /// <summary>True while tips are being shown. New profiles start with it on; older ones never had it.</summary>
        public bool Active { get; private set; }
        /// <summary>The tip the player is up to (Tips.Length when they are all done).</summary>
        public int Step { get; private set; }

        public event Action Changed;

        public bool Finished => Step >= Tips.Length;
        public GuideTip Current => Active && !Finished ? Tips[Step] : null;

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

        public void Restore(bool active, int step)
        {
            Step = Math.Clamp(step, 0, Tips.Length);
            Active = active && !Finished;
        }
    }
}
