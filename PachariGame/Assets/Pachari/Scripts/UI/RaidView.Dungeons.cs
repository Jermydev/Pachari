using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Dungeons together, on the raid page: the host picks one of the normal dungeons, everyone says whether they come
    /// along or why they can't, and the fight and its result are shown by the same parts as a raid.
    /// </summary>
    public sealed partial class RaidView
    {
        private sealed class DungeonRow { public RaidBoss Dungeon; public VisualElement Root; public Label Mark; }
        private sealed class WaveRow { public VisualElement Root; public Image Icon; public Label Name, Info; }

        private readonly VisualElement dungeonPage = Box("raid__page");
        private readonly Label pageTitle = new("Weekend Raids");
        private readonly VisualElement pageSwitch = Box("raid-pages");
        private Button raidsButton, dungeonsButton;
        private bool showDungeons;

        private readonly ScrollView dungeonList = new();
        private readonly List<DungeonRow> dungeonRows = new();
        private readonly Label dungeonName = Text("raid__heading"), dungeonText = Text("raid__copy"), dungeonPay = Text("raid__copy"), dungeonWhy = Text("raid__why");
        private readonly List<WaveRow> waveRows = new();
        private readonly VisualElement waveList = Box("raid-waves"), chestLine = Box("raid-shards");
        private readonly Image chestIcon = Picture("raid-shards__icon");
        private readonly Label chestName = Text("raid-shards__count");
        private readonly List<PlayerRow> dungeonPlayers = new();
        private StylePicker dungeonStyles;
        private Button dungeonReady, dungeonStart;
        private string viewedDungeon, hostDungeon;

        private RaidBoss ViewedDungeon => raids.FindBoss(viewedDungeon) ?? raids.ChosenDungeon;

        /// <summary>Opens the page at the dungeons, or at the weekend raids.</summary>
        public void ShowPage(bool dungeons)
        {
            showDungeons = dungeons;
            Refresh();
        }

        private void BuildDungeons()
        {
            raidsButton = Add(pageSwitch, MakeButton("Weekend raids", () => ShowPage(false), "raid-page-raids"));
            dungeonsButton = Add(pageSwitch, MakeButton("Dungeons together", () => ShowPage(true), "raid-page-dungeons"));

            var columns = Add(dungeonPage, Box("raid__columns"));
            var left = Add(columns, Box("raid__column raid__column--dungeons"));
            Add(left, Text("raid__caption")).text = "DUNGEONS";
            dungeonList.AddToClassList("raid-dungeons");
            left.Add(dungeonList);

            var middle = Add(columns, Box("raid__column raid__column--supplies"));
            foreach (var part in new VisualElement[] { dungeonName, dungeonText, waveList, chestLine, dungeonPay }) middle.Add(part);
            chestLine.Add(chestIcon);
            chestLine.Add(chestName);
            Hover(chestIcon, () => ViewedDungeon?.Dungeon.Chest?.Id);

            var right = Add(columns, Box("raid__column raid__column--last"));
            Add(right, Text("raid__caption")).text = "WHO COMES ALONG";
            for (int i = 0; i < RaidCatalog.MaximumPlayers; i++) right.Add(MakePlayerRow(dungeonPlayers));
            Add(right, Text("raid__caption raid__caption--next")).text = "YOUR STYLE";
            dungeonStyles = new StylePicker(this);
            right.Add(dungeonStyles.Root);
            right.Add(dungeonWhy);
            var buttons = Add(right, Box("raid__buttons"));
            dungeonReady = Add(buttons, MakeButton("", () => { raids.SetReadyForDungeon(!raids.IsReadyForDungeon); Refresh(); }, "dungeon-ready"));
            dungeonStart = Add(buttons, MakeButton("Enter the dungeon", () => { raids.StartDungeon(); Refresh(); }, "dungeon-start", "button--primary"));
        }

        private void BindDungeons()
        {
            viewedDungeon = hostDungeon = null;
            dungeonRows.Clear();
            dungeonList.Clear();
            if (raids == null) return;
            foreach (var dungeon in raids.Dungeons)
            {
                var row = new DungeonRow { Dungeon = dungeon, Root = Box("raid-dungeon"), Mark = Text("raid-card__mark") };
                row.Root.name = dungeon.Id.Replace('.', '-');
                Add(row.Root, Picture("raid-dungeon__picture")).image = PictureOf(dungeon);
                var body = Add(row.Root, Box("raid-card__body"));
                Add(body, Text("raid-card__name")).text = dungeon.Name;
                Add(body, Text("raid-card__level")).text = $"Level {dungeon.Level}";
                body.Add(row.Mark);
                row.Root.RegisterCallback<ClickEvent>(_ =>
                {
                    viewedDungeon = dungeon.Id;
                    raids?.ChooseDungeon(dungeon.Id); // only counts for the host
                    Refresh();
                });
                dungeonRows.Add(row);
                dungeonList.Add(row.Root);
            }
        }

        private void RefreshPages(bool lobby)
        {
            Show(dungeonPage, lobby && showDungeons);
            Show(pageSwitch, lobby);
            Show(countdown, !lobby || !showDungeons);
            bool dungeon = showDungeons;
            if (!lobby) dungeon = (raids.Result?.Boss ?? raids.FindBoss(raids.Board.fight.boss))?.IsDungeon == true;
            if (!lobby && dungeon) Show(countdown, false);
            pageTitle.text = dungeon ? "Dungeons Together" : "Weekend Raids";
            raidsButton.EnableInClassList("raid-pages__button--on", !showDungeons);
            dungeonsButton.EnableInClassList("raid-pages__button--on", showDungeons);
        }

        private void RefreshDungeons()
        {
            var chosen = raids.ChosenDungeon;
            if (chosen == null) return;
            if (hostDungeon != chosen.Id) viewedDungeon = hostDungeon = chosen.Id; // follow the host
            var dungeon = ViewedDungeon;
            foreach (var row in dungeonRows)
            {
                row.Root.EnableInClassList("raid-card--viewed", row.Dungeon == dungeon);
                row.Mark.text = row.Dungeon == chosen && raids.InCamp ? "Chosen" : "";
                row.Root.EnableInClassList("raid-card--won", session.Combat.DefeatedCount(row.Dungeon.Dungeon.Id) > 0);
            }
            dungeonName.text = $"{dungeon.Name} · Level {dungeon.Level}";
            dungeonText.text = "The enemies have their full health for each of you, so it is as hard for two as for four. If you fall, you are out until the end, but you lose nothing, and the others hit harder to do your part too.";
            RefreshWaves(dungeon);
            var chest = dungeon.Dungeon.Chest;
            Show(chestLine, chest != null);
            chestIcon.image = chest?.Icon;
            chestName.text = chest == null ? "" : $"{chest.DisplayName} for everyone who did a fair part";
            dungeonPay.text = "Gold, XP and drops are the same for each of you as when you go alone. It is open every day and needs no supplies.";
            RefreshDungeonPlayers(dungeon, chosen);
        }

        private void RefreshWaves(RaidBoss dungeon)
        {
            while (waveRows.Count < dungeon.Phases)
            {
                var row = new WaveRow { Root = Box("raid-wave"), Icon = Picture("raid-wave__icon"), Name = Text("raid-supply__name"), Info = Text("raid-supply__own") };
                row.Root.Add(row.Icon);
                var body = Add(row.Root, Box("raid-supply__body"));
                body.Add(row.Name);
                body.Add(row.Info);
                waveRows.Add(row);
                waveList.Add(row.Root);
            }
            for (int i = 0; i < waveRows.Count; i++)
            {
                Show(waveRows[i].Root, i < dungeon.Phases);
                if (i >= dungeon.Phases) continue;
                var wave = dungeon.Wave(i);
                waveRows[i].Icon.image = wave.Enemy.Icon;
                waveRows[i].Name.text = $"Wave {i + 1}: {wave.Count} × {wave.Enemy.DisplayName}";
                waveRows[i].Info.text = $"Level {wave.Enemy.Level}, {wave.Enemy.MaximumHealth:N0} health for each of you, {WeakText(dungeon, i)}";
            }
        }

        private string WeakText(RaidBoss dungeon, int wave) => dungeon.WeakStyle(wave) is { } weak ? $"weak to {StyleName(weak)}" : "no weakness";

        private void RefreshDungeonPlayers(RaidBoss dungeon, RaidBoss chosen)
        {
            var line = raids.Board.dungeon;
            var rows = raids.Members.Select(m =>
            {
                string id = m.Key.ToString();
                bool ready = line.ready.Contains(id);
                string cannot = line.cannot.Find(c => c.player == id)?.why;
                return (name: Titled(m.Value, id), text: ready ? "Ready" : string.IsNullOrEmpty(cannot) ? "Not ready" : id == raids.LocalKey ? "Not yet, see below" : cannot, good: ready);
            }).ToList();
            if (rows.Count == 0) rows.Add((Titled(session.ProfileName, "0"), "Alone in the camp", false));
            for (int i = 0; i < dungeonPlayers.Count; i++)
            {
                Show(dungeonPlayers[i].Root, i < rows.Count);
                if (i >= rows.Count) continue;
                dungeonPlayers[i].Name.text = rows[i].name;
                dungeonPlayers[i].State.text = rows[i].text;
                dungeonPlayers[i].State.EnableInClassList("raid-player__state--good", rows[i].good);
            }
            dungeonStyles.Refresh(dungeon.WeakStyle(0));

            string reason = raids.WhyNotDungeon(dungeon);
            if (reason.Length == 0 && dungeon != chosen) reason = "The host has chosen another dungeon.";
            bool free = reason.Length == 0;
            if (free) reason = raids.IsHost ? raids.WhyNotStartDungeon() : raids.IsReadyForDungeon ? "Waiting for the host to start." : "";
            dungeonWhy.text = reason;
            Show(dungeonWhy, reason.Length > 0);
            dungeonReady.text = raids.IsReadyForDungeon ? "Not ready after all" : "I am ready";
            dungeonReady.SetEnabled(free);
            dungeonReady.EnableInClassList("button--primary", !raids.IsReadyForDungeon);
            Show(dungeonStart, raids.IsHost || !raids.InCamp);
            dungeonStart.SetEnabled(raids.IsHost && raids.WhyNotStartDungeon().Length == 0);
        }

        // In the fight ----------------------------------------------------------------------------

        /// <summary>A dungeon shows the wave that is fought, where a raid shows the boss and its temper.</summary>
        private void RefreshWave(RaidBoss dungeon, RaidFightLine fight)
        {
            var wave = dungeon.Wave(fight.phase);
            var (left, full, enemies) = dungeon.WaveHealth(fight.phase, fight.health, fight.maximum);
            string count = wave.Count > 1 ? $"{enemies} × " : "";
            fightBoss.text = $"{dungeon.Name} · Wave {fight.phase + 1} of {dungeon.Phases}: {count}{wave.Enemy.DisplayName}";
            double elapsed = raids.FightElapsed;
            fightClock.text = elapsed < 0 ? $"Starts in {Math.Ceiling(-elapsed):0} s" : Clock(elapsed);
            fightHealth.text = $"{left:N0} / {full:N0}";
            SetBar(fightFill, full > 0 ? left / full : 0);
            fightTemper.text = "";
            fightPicture.image = wave.Enemy.Icon;
            if (markedBoss == dungeon.Id + fight.phase) return;
            // A line between the enemies of one wave.
            markedBoss = dungeon.Id + fight.phase;
            fightMarks.Clear();
            for (int i = 1; i < wave.Count; i++) Add(fightMarks, Box("raid-fight__mark")).style.left = Length.Percent(100f * i / wave.Count);
        }

        private static string DungeonResultTitle(RaidResult result) => result.Won ? $"{result.Boss.Name} is cleared" : "The dungeon was too strong";

        private static Texture2D PictureOf(RaidBoss boss) =>
            boss.IsDungeon ? boss.Wave(boss.Phases - 1).Enemy.Icon : Resources.Load<Texture2D>(PicturePath + boss.Id);
    }
}
