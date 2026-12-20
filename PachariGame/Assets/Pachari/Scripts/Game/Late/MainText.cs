namespace Pachari.Game
{
    /// <summary>Sentences that more than one screen says about the late game.</summary>
    public static class MainText
    {
        public static string Grew(Companion pet, CompanionGrowth.Step step)
        {
            string now = step.Hours switch
            {
                CompanionGrowth.GrownHours => $"{pet.Name} is full grown",
                30 => $"{pet.Name} is growing well",
                _ => $"{pet.Name} is not small any more",
            };
            return $"{now}: +{step.Xp}% XP and {step.Speed}% faster now.";
        }
    }
}
