using System;
using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// The one companion that is a present: the first claimed finale of Act 1 brings one the player does not have yet, picked
    /// at random with the same chance for each. It happens once for every profile, also for one that finished the act before
    /// this existed. A player who has them all already gets nothing.
    /// </summary>
    public sealed partial class Companions
    {
        private const string NobodyLeft = "none"; // saved instead of a name when there was no companion left to give

        /// <summary>The companion that came for free, or empty.</summary>
        public string FreeId { get; private set; } = "";
        /// <summary>Whether the present has been given (or there was nobody left to give).</summary>
        public bool FreeGiven { get; private set; }
        /// <summary>The player has not been told about it yet (see MainScreenController.PetGift). Saved, so closing the game does not lose the news.</summary>
        public bool FreeNews { get; private set; }

        public void FreeSeen() => FreeNews = false;

        /// <summary>Gives the present, the first time only. Returns who came, or null.</summary>
        public Companion GiveFree()
        {
            if (FreeGiven) return null;
            FreeGiven = true;
            var missing = CompanionCatalog.All.Where(c => !found.Contains(c.Id)).ToList();
            if (missing.Count == 0) return null;
            var pet = missing[Math.Clamp((int)(roll() * missing.Count), 0, missing.Count - 1)];
            FreeId = pet.Id; // before it joins, so those who hear of it know that it is the present
            FreeNews = true;
            Add(pet);
            return pet;
        }

        /// <summary>
        /// Developer tool: act 1 lies ahead again, so its present comes once more at its end, or it was passed over and brings none. Nobody who is here leaves.
        /// </summary>
        internal void FollowActOne(bool finished)
        {
            if (finished != FreeGiven) (FreeGiven, FreeId, FreeNews) = (finished, "", false);
        }

        private void SaveFree(SaveData data)
        {
            data.companionFree = !FreeGiven ? "" : FreeId == "" ? NobodyLeft : FreeId;
            data.companionFreeNews = FreeNews;
        }

        private void RestoreFree(SaveData data)
        {
            string saved = data?.companionFree ?? "";
            FreeGiven = saved != "";
            FreeId = found.Contains(saved) ? saved : "";
            FreeNews = FreeId != "" && data.companionFreeNews;
        }
    }
}
