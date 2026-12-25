using System;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>
    /// The one companion that sits beside the player at the camp. It is only for show: all that were found help in their own skill, whoever sits
    /// there. Until the player chooses, it is the newest one.
    /// </summary>
    public sealed partial class Companions
    {
        private const string NobodyAtCamp = "none";
        /// <summary>Longer texts from other players are ignored.</summary>
        public const int LongestCampText = 40;
        private string atCamp = ""; // an id, NobodyAtCamp, or nothing chosen yet
        private (string id, int stage, string text) campText = ("", 0, "");

        /// <summary>Who sits beside the player at the camp, or null for nobody.</summary>
        public Companion AtCamp => atCamp == NobodyAtCamp || found.Count == 0 ? null : CompanionCatalog.Find(found.Contains(atCamp) ? atCamp : Newest());

        // They are kept in the order they came.
        private string Newest()
        {
            string last = "";
            foreach (string id in found) last = id;
            return last;
        }

        /// <summary>This one sits at the camp from now on. The one that sits there already goes away, and nobody comes instead.</summary>
        public void ToggleAtCamp(Companion pet)
        {
            if (pet == null || !Has(pet.Id)) return;
            atCamp = AtCamp == pet ? NobodyAtCamp : pet.Id;
            Changed?.Invoke();
        }

        /// <summary>The same as text, for friends at the fire: its skill and how far it has grown, "mining:2"; "" for nobody.</summary>
        public string CampText
        {
            get
            {
                // Asked in every frame.
                if (AtCamp is not { } pet) return "";
                int stage = StageOf(pet.Id);
                if (campText.id != pet.Id || campText.stage != stage) campText = (pet.Id, stage, pet.SkillId + ":" + stage);
                return campText.text;
            }
        }

        /// <summary>Reads what a player sent. Whatever is no companion of this game counts as nobody.</summary>
        public static (Companion pet, int stage) ReadCampText(string text)
        {
            var parts = (text ?? "").Split(':');
            if (parts.Length != 2 || CompanionCatalog.ForSkill(parts[0]) is not { } pet) return (null, 0);
            return int.TryParse(parts[1], out int stage) && stage is >= CompanionGrowth.Small and <= CompanionGrowth.Grown ? (pet, stage) : (null, 0);
        }

        private void SaveCamp(SaveData data) => data.companionAtCamp = atCamp;

        private void RestoreCamp(SaveData data)
        {
            string saved = data?.companionAtCamp ?? "";
            atCamp = saved == NobodyAtCamp || found.Contains(saved) ? saved : "";
        }
    }
}
