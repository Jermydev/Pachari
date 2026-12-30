using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The Party screen on a computer: the boss stands on the war table, what a raid costs and what it gives stands on shelves, and no box is round any of it.
    /// A phone keeps its columns. The same parts are used for both, only their places change.
    /// </summary>
    public sealed partial class RaidView
    {
        private const string SeatPicture = "Pachari/CampSeats/near_";

        private bool onPhone;
        private readonly List<(Label label, string words)> captions = new();
        private readonly VisualElement header = Box("raid__header party-header"), ground = Box("raid-ground");
        private VisualElement bossColumn, bossScroll, supplyScroll, rewardScroll, dungeonColumn, dungeonColumns;
        private readonly Image bossStand = Picture("raid-stand");
        private readonly Label bossMeta = Text("raid-meta"), dungeonMeta = Text("raid-meta"), weakCaption = Text("raid__caption");
        private readonly VisualElement bossLine = Box("raid-boss-line"), weakParts = Box("raid-weak"), supplyShelf = Box("raid-supplies"), winShelf = Box("raid-win"), resultParty = Box("raid-party");
        private Label supplyHeading, giftHeading;
        private string weakShown, winShown;

        /// <summary>A small heading: plain on a computer, in capitals on a phone.</summary>
        private Label Caption(VisualElement parent, string words, string classes = "raid__caption")
        {
            var label = Add(parent, Text(classes));
            captions.Add((label, words));
            return label;
        }

        /// <summary>Puts every part where this kind of screen has it.</summary>
        public void ArrangeForPhone(bool on)
        {
            onPhone = on;
            Element.EnableInClassList("party--place", !on);
            Element.EnableInClassList("party--lying", on);
            foreach (var (label, words) in captions) label.text = on ? words.ToUpperInvariant() : words;
            (on ? fightPicture.parent : ownColumn).Add(leaveButton);

            // The boss: on a computer its name, and below it the boss itself.
            if (on) Put(bossScroll, bossName, bossText, bossRules);
            else
            {
                Put(bossLine, bossName, bossMeta);
                Put(bossColumn, bossLine, bossText, bossStand);
                supplyScroll.Insert(0, weakCaption);
                supplyScroll.Insert(1, weakParts);
                supplyScroll.Insert(2, bossRules);
            }
            foreach (var part in new VisualElement[] { bossLine, bossMeta, bossStand, weakCaption, weakParts, winShelf, dungeonMeta, resultParty }) SetDisplay(part, !on);
            SetDisplay(bossScroll, on);
            SetDisplay(shardIcon, on);

            // The dungeons: a list at the side, or all of them in one row like the bosses.
            if (on) dungeonColumns.Insert(1, dungeonColumn); else dungeonPage.Insert(0, dungeonColumn);
            gear.OnlyWhatCanBeMade = !on;
            SetDisplay(roleHint, on);
            fightPicture.parent.style.backgroundImage = StyleKeyword.Null;
            markedBoss = weakShown = winShown = null;
            shownResult = null;
            Refresh();
        }

        private static void Put(VisualElement parent, params VisualElement[] parts) { foreach (var part in parts) parent.Add(part); }

        /// <summary>What the boss is weak to in each part of its health, one beside the other.</summary>
        private void ShowWeak(IReadOnlyList<string> weak, string caption)
        {
            weakCaption.text = caption;
            string now = string.Join("|", weak);
            if (now == weakShown) return;
            weakShown = now;
            weakParts.Clear();
            foreach (string words in weak)
            {
                var part = Add(weakParts, Box("raid-weak__part"));
                Add(part, Box("raid-weak__bar"));
                Add(part, Text("raid-weak__words")).text = char.ToUpperInvariant(words[0]) + words.Substring(1);
            }
        }

        /// <summary>What a win brings to everybody: gold, shards, and the first time a trophy.</summary>
        private void ShowWin(string gold, string shards, string classXp, string guardXp, RaidBoss boss)
        {
            bool trophy = !raids.HasTrophy(boss.Id);
            var shard = database.FindItem(boss.IsGiant ? RaidCatalog.Bosses[0].ShardId : boss.ShardId);
            string now = $"{boss.Id} {gold} {shards} {classXp} {guardXp} {raids.Style} {trophy}";
            if (now == winShown) return;
            winShown = now;
            winShelf.Clear();
            Good(winShelf, null, gold, "Gold").AddToClassList("raid-good--gold");
            if (classXp != null) Good(winShelf, database.Get(raids.Style)?.Icon, classXp, StyleName(raids.Style) + " XP");
            if (guardXp != null) Good(winShelf, database.Get("defence")?.Icon, guardXp, StyleName("defence") + " XP");
            var shardCell = Good(winShelf, shard?.Icon, shards, boss.IsGiant ? "Shards" : shard?.DisplayName);
            if (!boss.IsGiant) Hover(shardCell, () => boss.ShardId);
            if (trophy) Good(winShelf, TrophyPicture(boss.Id), "First win", "Trophy");
        }

        /// <summary>One thing on a shelf: its picture, a word on the edge of the plank and its name below.</summary>
        private static VisualElement Good(VisualElement shelf, Texture2D picture, string onEdge, string name)
        {
            var cell = Add(shelf, Box("raid-good"));
            Add(cell, Picture("raid-good__picture")).image = picture;
            Add(cell, Text("raid-good__edge")).text = onEdge;
            Add(cell, Text("raid-good__name")).text = name;
            return cell;
        }

        /// <summary>The fighter of this class, standing. A phone shows the figure that sits at the camp fire for the class and level.</summary>
        private Texture2D FigureOf(string style, int level) => !onPhone ? Resources.Load<Texture2D>($"Pachari/Frontier/{style}_0") : Resources.Load<Texture2D>(SeatPicture + CampView.CharacterFor(style, level));

        /// <summary>A place nobody has taken yet: a shadow stands there.</summary>
        private Texture2D ShadowFor(int seat) => FigureOf(RaidFighter.Styles[seat % RaidFighter.Styles.Length], 1);

        /// <summary>The painting of the place where they fight: behind the whole page on a computer, behind the boss on a phone.</summary>
        private void ShowPlace(string dungeonId)
        {
            bool field = !onPhone && string.IsNullOrEmpty(dungeonId);
            (onPhone ? fightPicture.parent : ground).style.backgroundImage = DungeonScenes.Style(field ? DungeonScenes.Field : DungeonScenes.Of(dungeonId) ?? (onPhone ? null : DungeonScenes.Night));
            fightPage.EnableInClassList("raid-fight--field", field); // the words keep clear of the flag, the drum and the moon
        }

        /// <summary>Who fought, with the damage they did.</summary>
        private void ShowResultParty(RaidResult result)
        {
            resultParty.Clear();
            foreach (var fighter in result.Group.OrderByDescending(f => f.damage))
            {
                bool gaveUp = result.Left && fighter.player == raids.LocalKey, down = fighter.gone || fighter.health <= 0;
                var cell = Add(resultParty, Box("raid-party__one"));
                var figure = Add(cell, Picture("raid-party__figure"));
                figure.image = FigureOf(fighter.style, LevelOf(fighter));
                figure.EnableInClassList("raid-party__figure--down", down || gaveUp);
                Add(cell, Text("raid-party__name")).text = fighter.name;
                Add(cell, Text("raid-party__damage")).text = $"{fighter.damage:N0} damage";
                if (gaveUp || down) Add(cell, Text("raid-party__state")).text = gaveUp ? "Gave up" : "Fallen";
            }
        }

        private int LevelOf(RaidFighterLine fighter) => fighter.player == raids.LocalKey ? session.Skills.GetLevel(fighter.style)
            : ulong.TryParse(fighter.player, out ulong key) && raids.Members.ContainsKey(key) ? ClassOf(key).level : 1;
    }
}
