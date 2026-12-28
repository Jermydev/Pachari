using Pachari.Items;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>The arrows of a new archer, and what a save from before makeshift arrows is told.</summary>
    public partial class GameSession
    {
        /// <summary>So many stone arrows or bolts come with the first bow or crossbow: about the first hour of fighting.</summary>
        public const int FirstArrows = 150;
        private bool firstArrowsGiven;

        /// <summary>Told once to every archer from before the update.</summary>
        public const string ArrowsNote = "New: bows need arrows now, and crossbows need bolts. Without them you do only half the damage and can lose fights you used to win. Make them with Woodworking or buy the first ones in the Shop, and put them in the Ammo slot. Each one lasts twice as long as before.";

        private void WireArrows()
        {
            Combat.IsAskedFor = Quests.WantsArrows;
            Combat.TookBow = GiveFirstArrows;
        }

        private void GiveFirstArrows()
        {
            if (firstArrowsGiven || skillDatabase?.FindItem(Equipment.GetItemId("ranged", EquipmentSlot.Tool)) is not { } bow) return;
            foreach (var ammo in skillDatabase.GearFor("ranged", EquipmentSlot.Ammo))
            {
                if (ammo.RequiredSkillLevel > 1 || !ammo.AmmoFitsWeapon(bow)) continue;
                firstArrowsGiven = true;
                Inventory.PutBack(ammo.Id, FirstArrows); // also into a full bank
                Statistics.RecordFound(ammo.Id);
                if (string.IsNullOrEmpty(Equipment.GetItemId("ranged", EquipmentSlot.Ammo))) Equipment.TryEquip("ranged", EquipmentSlot.Ammo, ammo, Inventory);
                return;
            }
        }

        // Before the fight is restored: the time away from before the update is paid as it was played.
        private void RestoreArrows(SaveData data)
        {
            firstArrowsGiven = data.firstArrowsGiven;
            if (data.arrowRuleTold) return;
            bool wasArcher = Skills.GetXp("ranged") > 0;
            firstArrowsGiven |= wasArcher; // whoever shot before has had a first bow
            Combat.OldArrowRule = data.lastSavedUtcTicks > 0;
            if (wasArcher) LoadNotes.Add(ArrowsNote);
            else GiveFirstArrows(); // a bow that was never shot is in the hands already
        }
    }
}
