using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What a player has come across. The journal shows everything else as "???", without its name or its picture. Places where a
    /// player needs the name to play (recipes on a skill's page, the shop, fights, quests) do not ask here.
    /// </summary>
    public sealed class Finds
    {
        public const string Unknown = StoryNames.Unknown;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        // For items that work gives: the skill and the lowest level. The same for every player of this database.
        private Dictionary<string, (SkillDefinition skill, int level)> work;
        private HashSet<string> sold, fights;

        public Finds(GameSession session, SkillDatabase database) { this.session = session; this.database = database; }

        /// <summary>True for an item the player had at any time, and for one whose secret recipe they have found: that names it.</summary>
        public bool IsKnown(ItemDefinition item) =>
            item != null && (session.ItemSets.HasItem(item.Id) || SecretRecipes.MakerOf(database, item) is { } secret && session.Secrets.Knows(secret.Id));

        /// <summary>True for a monster the player has stood before, beaten or not.</summary>
        public bool IsMet(string enemyId) => session.Book.Kills(enemyId) > 0
            || session.Statistics.MonstersFought.TryGetValue(CombatManager.CountsAs(enemyId) ?? "", out long fought) && fought > 0;

        /// <summary>Where an unknown item comes from, without a name: "Smithing, level 15". Empty when there is nothing short to say.</summary>
        public string HintFor(ItemDefinition item)
        {
            if (item == null || database == null) return "";
            if (SecretRecipes.MakerOf(database, item) != null) return "Made with a secret recipe";
            if (work == null) LookAround();
            return work.TryGetValue(item.Id, out var from) ? $"{from.skill.DisplayName}, level {from.level}"
                : sold.Contains(item.Id) ? "Sold in the Shop" : fights.Contains(item.Id) ? "Won in fights" : "";
        }

        private void LookAround()
        {
            work = new Dictionary<string, (SkillDefinition, int)>(StringComparer.Ordinal);
            void Note(ItemDefinition item, SkillDefinition skill, int level)
            {
                if (item != null && (!work.TryGetValue(item.Id, out var known) || level < known.level)) work[item.Id] = (skill, level);
            }
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    Note(action.Item, skill, action.RequiredLevel);
                    foreach (var extra in action.Byproducts) Note(extra.item, skill, action.RequiredLevel);
                    foreach (var extra in action.ChanceDrops) Note(extra.item, skill, action.RequiredLevel);
                    foreach (var table in action.RodTables) if (table?.catches != null) foreach (var fish in table.catches) Note(fish.item, skill, action.RequiredLevel);
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) Note(crop.ProduceItem, skill, crop.RequiredLevel);
            }
            sold = ShopCatalog.GetOffers(database).Where(o => o?.Item != null).Select(o => o.Item.Id).ToHashSet(StringComparer.Ordinal);
            var enemies = database.CombatAreas.Where(a => a != null).SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.Where(d => d != null).SelectMany(d => d.Waves).Select(w => w?.Enemy)).Where(e => e != null);
            fights = enemies.SelectMany(e => e.Drops).Select(d => d?.Item)
                .Concat(database.Dungeons.Where(d => d != null).SelectMany(d => d.ChestDrops.Select(c => c?.Item).Append(d.Chest)))
                .Concat(RaidCatalog.RewardItems(database)).Where(i => i != null).Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        }
    }
}
