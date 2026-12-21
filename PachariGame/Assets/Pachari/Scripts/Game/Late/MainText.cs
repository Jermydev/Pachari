namespace Pachari.Game
{
    /// <summary>Sentences that more than one screen says about the late game.</summary>
    public static class MainText
    {
        /// <summary>About the companion that comes for finishing Act 1, and about all others.</summary>
        public const string FreePet = "This companion is your reward for finishing the first act. It is the only one you will ever get for free.";
        public const string OtherPets = "All the others are very rare. You can only find them by training their skill, and that takes a long time.";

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
