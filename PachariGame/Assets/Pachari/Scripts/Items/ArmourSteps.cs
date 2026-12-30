namespace Pachari.Items
{
    /// <summary>
    /// The pieces of a set of armor can be worn one after the other and not all at once (December 29, 2026): the boots three levels before the body, the legs two
    /// and the helmet one. One rule for the metal, leather and cloth of every set from level 10 on, so helmets stay as far apart from helmets as they were.
    /// Nothing comes later than before. A piece counts for the level of its set whenever it is worn (<see cref="ItemDefinition.GearLevel"/>).
    /// </summary>
    public static class ArmourSteps
    {
        /// <summary>The sets below this one are there from the start.</summary>
        public const int FirstSet = 10;

        /// <summary>Off, all four pieces ask for the level of their set as before. The tests measure with it that nothing else hangs on it.</summary>
        internal static bool IsOn = true;

        /// <summary>So many levels before the body of its set a piece can be worn.</summary>
        public static int Earlier(EquipmentSlot slot) => !IsOn ? 0 : slot switch
        {
            EquipmentSlot.Boots => 3, EquipmentSlot.Legs => 2, EquipmentSlot.Helmet => 1, _ => 0
        };

        internal static int WornFrom(EquipmentSlot slot, int setLevel) => setLevel < FirstSet ? setLevel : setLevel - Earlier(slot);
    }
}
