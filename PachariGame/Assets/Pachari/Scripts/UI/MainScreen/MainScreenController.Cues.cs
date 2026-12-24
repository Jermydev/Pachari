using System;
using Pachari.Audio;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.UI
{
    /// <summary>
    /// Plays the small placeholder sounds (PlaceholderCues) for moments in the game: a rare find, a finished
    /// contract, buying and selling, blows and blocks in a fight, falling, a harvested plot and an error.
    /// </summary>
    public partial class MainScreenController
    {
        private GameSession cueSession;
        private CombatManager cueCombat;
        private PassiveFarming cueFarming;
        private ActionRunner cueRunner;

        private void BindCues(GameSession session)
        {
            UnbindCues();
            BindFeelSounds(session);
            cueSession = session;
            cueCombat = session.Combat;
            cueFarming = session.Farming;
            cueRunner = session.Runner;
            cueCombat.Hit += OnCueHit;
            cueCombat.AttackBlocked += OnCueBlock;
            cueCombat.AttackDodged += OnCueBlock;
            cueCombat.BarrierHit += OnCueBarrier;
            cueCombat.Died += OnCueDied;
            session.Quests.QuestCompleted += OnCueQuest;
            session.Traded += OnCueTrade;
            cueFarming.Harvested += OnCueHarvest;
            cueRunner.BankFull += OnCueActionError;
            cueRunner.MaterialsMissing += OnCueActionError;
            cueRunner.ToolMissing += OnCueActionError;
        }

        private void UnbindCues()
        {
            UnbindFeelSounds();
            if (cueSession == null) return;
            cueCombat.Hit -= OnCueHit;
            cueCombat.AttackBlocked -= OnCueBlock;
            cueCombat.AttackDodged -= OnCueBlock;
            cueCombat.BarrierHit -= OnCueBarrier;
            cueCombat.Died -= OnCueDied;
            cueSession.Quests.QuestCompleted -= OnCueQuest;
            cueSession.Traded -= OnCueTrade;
            cueFarming.Harvested -= OnCueHarvest;
            cueRunner.BankFull -= OnCueActionError;
            cueRunner.MaterialsMissing -= OnCueActionError;
            cueRunner.ToolMissing -= OnCueActionError;
            cueSession = null;
        }

        private static void OnCueHit(bool byPlayer) => SoundEffects.PlayCue(Cue.Hit);
        private static void OnCueBlock() => SoundEffects.PlayCue(Cue.Block);
        private void OnCueBarrier(int held) { if (cueCombat.LastBlow <= 0) SoundEffects.PlayCue(Cue.Block); } // the rest of the blow has its own sound
        private static void OnCueDied(long lost, string skill) => SoundEffects.PlayCue(Cue.Fall);
        private static void OnCueQuest() => SoundEffects.PlayCue(Cue.QuestDone);
        // Buying has its own sound, asked for when the gold went out (MainScreenController.Feel).
        private void OnCueTrade()
        {
            if (wantedCue == Cue.Buy) return;
            if (PlayerJustActed) WantCue(Cue.Coins);
            else SoundEffects.PlayCue(Cue.Coins);
        }
        private static void OnCueHarvest(string itemId, long amount) => SoundEffects.PlayCue(Cue.Harvest);
        private static void OnCueActionError(SkillAction action) => SoundEffects.PlayCue(Cue.Error);

        /// <summary>A find of a rare or trophy item rings a small bell.</summary>
        private void CueForItem(string itemId)
        {
            var item = database?.FindItem(itemId);
            if (item == null || item.GearRarity != Items.GearRarity.None) return; // special gear has its own moment (MainScreenController.Gear)
            var rarity = item.Rarity;
            if (rarity == "Rare" || rarity == "Trophy") SoundEffects.PlayCue(Cue.RareDrop);
        }
    }
}
