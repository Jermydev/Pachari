using System;

namespace Pachari.UI
{
    /// <summary>How far the contract is, behind the name of the area it is fought in.</summary>
    public sealed partial class CombatPanel
    {
        /// <summary>What to say about the contract for an enemy, or empty.</summary>
        public Func<string, string> ContractLine;

        private string ContractText() =>
            combat.CurrentEnemy != null && combat.DungeonWaveCount == 0 && ContractLine?.Invoke(combat.CurrentEnemy.Id) is { Length: > 0 } text ? " · " + text : "";
    }
}
