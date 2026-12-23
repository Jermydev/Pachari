using System;
using System.Collections.Generic;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The late game of a profile: treasure maps, growing companions, story pages, the people of the story, the nights at the fire, level goals, secret recipes and mastery choices.</summary>
    public partial class GameSession
    {
        public TreasureMaps Maps { get; private set; }
        public Stories Stories { get; private set; }
        public PeopleBook People { get; private set; }
        public FireNights Fire { get; private set; }
        public SecretRecipes Secrets { get; private set; }

        /// <summary>
        /// Real time worked, whatever the work: the skill, the place (an area, a dungeon or an action) and the seconds. It is
        /// told with every finished action and every defeat, so it is the same with the game open and closed.
        /// </summary>
        public event Action<string, string, double> Worked;

        private void WireLate(SkillDatabase database)
        {
            Runner.Completed += (action, _) =>
            {
                if (action?.Skill != null) Worked?.Invoke(action.Skill.Id, action.Id, Runner.FinishedSeconds);
            };
            Combat.EnemyDefeated += _ =>
            {
                double seconds = Combat.TakeFoughtSeconds();
                if (seconds > 0) Worked?.Invoke(Combat.ActiveSkillId, Combat.PlaceId, seconds);
            };

            Maps = new TreasureMaps(this, database, AddGold);
            Worked += (skillId, _, seconds) => Maps.Work(skillId, seconds);
            Worked += (skillId, _, seconds) => Companions.Grow(skillId, seconds);

            Secrets = new SecretRecipes(this, database);
            Stories = new Stories(this);
            People = new PeopleBook(Quests, playerName: ProfileName);
            Fire = new FireNights(Quests);
            People.HasBegun = () => !Fire.BeginningWaits;
            Worked += (skillId, placeId, seconds) => Stories.Work(skillId, placeId, seconds);
            Combat.DungeonCleared += Stories.DungeonCleared;
            Raids.Won += boss => Stories.BossBeaten(boss.Id);
        }

        /// <summary>What else lies in a treasure chest, in words, or empty.</summary>
        internal string TreasureExtra() =>
            Stories.FromTreasure() is { } page ? $"An old page lay in the chest, too: {page.Story.Name}."
            : Secrets.FromTreasure(Maps.Dice) is { } recipe ? $"A secret recipe lay in the chest, too: {recipe.Item.DisplayName}, for {recipe.Skill.DisplayName} level {recipe.RequiredLevel}." : "";

        private void RestoreLate(SaveData data)
        {
            Maps.Restore(data);
            Stories.Restore(data);
            People.Restore(data);
            if (Fire.Restore(data) && StorySwitch.IsOn) LoadNotes.Add("The story has been written anew. You can read it from the beginning in the journal.");
            Secrets.Restore(data);
        }

        /// <summary>What an older profile has earned already, all at once and in one quiet line. Needs the raids and the tower.</summary>
        private void CatchUpLate()
        {
            int pages = Stories.CatchUp();
            if (pages > 0) LoadNotes.Add(pages == 1 ? $"An old story page was in your bag. {(StorySwitch.IsOn ? "Read it in" : "It is in")} your journal: the button is at the top." : $"{pages} old story pages were in your bag. {(StorySwitch.IsOn ? "Read them in" : "They are in")} your journal: the button is at the top.");
            int recipes = Secrets.CatchUp();
            if (recipes > 0) LoadNotes.Add(recipes == 1 ? "You know a secret recipe now. It is in your journal: the button is at the top." : $"You know {recipes} secret recipes now. They are in your journal: the button is at the top.");
        }

        private void SaveLate(SaveData data)
        {
            Maps.Save(data);
            Stories.Save(data);
            People.Save(data);
            Fire.Save(data);
            Secrets.Save(data);
        }
    }
}
