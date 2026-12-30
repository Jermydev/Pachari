using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Dungeons together, on the Party screen: the host picks one of the normal dungeons, everyone says whether they come
    /// along or why they can't, and the fight and its result are shown by the same parts as a raid.
    /// </summary>
    public sealed partial class RaidView
    {
        private sealed class DungeonRow { public RaidBoss Dungeon; public VisualElement Root; public Label Mark; }
        private sealed class WaveRow { public VisualElement Root; public Image Icon; public Label Name, Info; }

        private readonly VisualElement dungeonPage = Box("raid__page");
        private readonly Label pageTitle = new("Party");

        private readonly ScrollView dungeonList = new();
        private readonly List<DungeonRow> dungeonRows = new();
        private readonly Label dungeonName = Text("raid__heading"), dungeonText = Text("raid__copy"), dungeonPay = Text("raid__copy");
        private readonly List<WaveRow> waveRows = new();
        private readonly VisualElement waveList = Box("raid-waves"), chestLine = Box("raid-shards");
        private readonly Image chestIcon = Picture("raid-shards__icon");
        private readonly Label chestName = Text("raid-shards__count");
        private readonly BossRuleCard dungeonRule = new();
        private Button dungeonReady, dungeonStart;
        private string viewedDungeon, hostDungeon;

        private RaidBoss ViewedDungeon => raids.FindBoss(viewedDungeon) ?? raids.ChosenDungeon;

        private void BuildDungeons()
        {
            var columns = dungeonColumns = Add(dungeonPage, Box("raid__columns raid__columns--waves"));
            SoftShade.Behind(columns);
            var left = dungeonColumn = Box("raid__column raid__column--dungeons");
            dungeonList.AddToClassList("raid-dungeons");
            left.Add(dungeonList);

            var middle = Add(Add(columns, Box("raid__column raid__column--supplies")), Scroll());
            foreach (var part in new VisualElement[] { dungeonName, dungeonMeta, dungeonText, waveList, dungeonRule }) middle.Add(part);
            chestLine.Add(chestIcon);
            chestLine.Add(chestName);
            Hover(chestIcon, () => ViewedDungeon?.Dungeon.Chest?.Id);

            var right = Add(dungeonRewards = Add(columns, Box("raid__column raid__column--last raid__column--chest")), Scroll());
            Caption(right, "Rewards");
            right.Add(chestLine);
            right.Add(dungeonPay);
            dungeonReady = MakeButton("", () =>
            {
                if (OnlyLooks) { BringFriend?.Invoke(); return; }
                raids.SetReadyForDungeon(!raids.IsReadyForDungeon);
                Refresh();
            }, "dungeon-ready");
            dungeonStart = MakeButton("Enter the dungeon", () => { raids.StartDungeon(); Refresh(); }, "dungeon-start", "button--primary");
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
                    if (!OnlyLooks) raids.ChooseDungeon(dungeon.Id); // only counts for the host
                    LookAt(dungeon.Id);
                });
                dungeonRows.Add(row);
                dungeonList.Add(row.Root);
            }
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
                row.Mark.text = MarkOf(row.Root, row.Dungeon, row.Dungeon == chosen);
                row.Root.EnableInClassList("raid-card--won", session.Combat.DefeatedCount(row.Dungeon.Dungeon.Id) > 0);
            }
            dungeonName.text = onPhone ? $"{dungeon.Name} · Level {dungeon.Level}" : dungeon.Name;
            dungeonMeta.text = $"Level {dungeon.Level}, {dungeon.Phases} waves";
            dungeonText.text = "Every extra player makes the enemies tougher, so it is as hard for two as for four. If you fall, you are out until the end, but you lose nothing. The others then do more damage to make up for you.";
            RefreshWaves(dungeon);
            dungeonRule.Show(BossRules.ToShow(dungeon.Dungeon, session.Combat), raids.Style, session.Combat, database, together: true);
            var chest = dungeon.Dungeon.Chest;
            SetDisplay(chestLine, chest != null);
            chestIcon.image = chest?.Icon;
            chestName.text = chest == null ? "" : $"{chest.DisplayName} for everyone who does a fair part";
            dungeonPay.text = "Each of you gets the same gold, XP and drops as when you go alone.\n\nDungeons are open every day and need no supplies.";
            RefreshDungeonPlayers(dungeon, chosen);
        }

        private readonly PicturesAhead wavesAhead = new();

        private void RefreshWaves(RaidBoss dungeon)
        {
            if (Visible) wavesAhead.Ask(dungeon.Dungeon);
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
                SetDisplay(waveRows[i].Root, i < dungeon.Phases);
                if (i >= dungeon.Phases) continue;
                var wave = dungeon.Wave(i);
                waveRows[i].Icon.image = onPhone ? wave.Enemy.Icon : wave.Enemy.Picture;
                waveRows[i].Root.EnableInClassList("raid-wave--boss", wave.Enemy.IsBoss);
                string weak = WeakText(dungeon, i);
                waveRows[i].Name.text = onPhone ? $"Wave {i + 1}: {wave.Count} × {wave.Enemy.DisplayName}" : wave.Count > 1 ? $"{wave.Count} × {wave.Enemy.DisplayName}" : wave.Enemy.DisplayName;
                waveRows[i].Info.text = $"Level {wave.Enemy.Level}{(onPhone ? ", " : "\n")}{wave.Enemy.MaximumHealth:N0} health for each of you" + (onPhone ? ", " + weak : "\n" + char.ToUpperInvariant(weak[0]) + weak.Substring(1));
                waveRows[i].Root.tooltip = DamageWords.ElementAndDodge(wave.Enemy.Spot);
            }
        }

        private string WeakText(RaidBoss dungeon, int wave) => DamageWords.Kinds(dungeon.WeakIn(wave)) is { Length: > 0 } weak ? $"weak to {weak}" : "no weakness";

        private void RefreshDungeonPlayers(RaidBoss dungeon, RaidBoss chosen)
        {
            var line = raids.Board.dungeon;
            RefreshRoles(true);
            RefreshSeats(id =>
            {
                if (line.ready.Contains(id)) return ("Ready", true);
                string cannot = line.cannot.Find(c => c.player == id)?.why;
                // The player's own reason stands beside their buttons.
                return (string.IsNullOrEmpty(cannot) || id == raids.LocalKey ? "Not ready" : AboutFriend(cannot), false);
            });
            lobbyStyles.Refresh(dungeon);
            RefreshTypes(dungeon);
            ShowPotionNote(dungeon);

            string reason = raids.WhyNotDungeon(dungeon);
            if (ShowOnlyLooks(dungeonReady, reason)) return;
            if (reason.Length == 0 && dungeon != chosen) reason = $"{raids.HostName} hosts the camp and has chosen {chosen.Name}.";
            bool free = reason.Length == 0;
            if (free) reason = raids.IsHost ? raids.WhyNotStartDungeon() : raids.IsReadyForDungeon ? $"Waiting for {raids.HostName} to start." : "";
            why.text = reason;
            SetDisplay(why, reason.Length > 0);
            SetDisplay(dungeonReady, true);
            dungeonReady.text = raids.IsReadyForDungeon ? "I am not ready" : "I am ready";
            dungeonReady.SetEnabled(free || raids.IsReadyForDungeon);
            dungeonReady.EnableInClassList("button--primary", !raids.IsReadyForDungeon);
            SetDisplay(dungeonStart, raids.IsHost);
            dungeonStart.SetEnabled(raids.IsHost && raids.WhyNotStartDungeon().Length == 0);
        }

        // A friend's game gives its reason to the friend ("You are in a fight."). Here it stands under their name, and short.
        internal static string AboutFriend(string why)
        {
            if (why.StartsWith(WeaponPlaces.NeededStart)) return "Has no weapon for this class";
            if (why.StartsWith("Free a bank slot")) return "Has no room in the bank";
            foreach (var (to, about) in new[] { ("You are ", "Is "), ("You have ", "Has ") })
                if (why.StartsWith(to)) return about + why.Substring(to.Length).Split('.')[0];
            return why;
        }

        // In the fight ----------------------------------------------------------------------------

        /// <summary>A dungeon shows the wave that is fought, where a raid shows the boss and its temper.</summary>
        private void RefreshWave(RaidBoss dungeon, RaidFightLine fight)
        {
            var wave = dungeon.Wave(fight.phase);
            var (left, full, enemies) = dungeon.WaveHealth(fight.phase, fight.health, fight.maximum);
            string count = wave.Count > 1 ? $"{enemies} × " : "";
            var form = SecondForms.With(wave.Enemy.Id, dungeon.FoeHealthLeft(fight.phase, fight.health, fight.maximum));
            ShowChange(fight, form);
            if (formChange?.IsBeforeSwap == true) form = null;
            fightBoss.text = $"{dungeon.Name} · Wave {fight.phase + 1} of {dungeon.Phases}: {count}{form?.Name ?? wave.Enemy.DisplayName}";
            double elapsed = raids.FightElapsed;
            fightClock.text = elapsed < 0 ? $"Starts in {Math.Ceiling(-elapsed):0} s" : Clock(elapsed);
            fightHealth.text = $"{left:N0} / {full:N0}";
            SetBar(fightFill, full > 0 ? left / full : 0);
            fightTemper.text = "";
            if (Visible) wavesAhead.Ask(dungeon.Dungeon); // a friend who comes back into the running fight has not seen the page before it
            fightPicture.image = (form != null ? form.Picture : null) ?? wave.Enemy.Picture;
            if (markedBoss == dungeon.Id + fight.phase) return;
            // A line between the enemies of one wave.
            markedBoss = dungeon.Id + fight.phase;
            ShowPlace(dungeon.Dungeon.Id);
            fightMarks.Clear();
            for (int i = 1; i < wave.Count; i++) Add(fightMarks, Box("raid-fight__mark")).style.left = Length.Percent(100f * i / wave.Count);
        }

        private FormChangeFx formChange;
        private int firstFormFight;
        private float firstFormSeen;

        /// <summary>
        /// The boss changes for everybody who looks on, also for a friend who only watches: each game sees it by the health that the host tells. Who comes to this
        /// page later finds it changed already.
        /// </summary>
        private void ShowChange(RaidFightLine fight, SecondForm form)
        {
            if (form == null) { (firstFormFight, firstFormSeen) = (fight.id, Time.realtimeSinceStartup); formChange?.Stop(); return; }
            bool isNow = firstFormFight == fight.id && Time.realtimeSinceStartup - firstFormSeen < 2;
            firstFormFight = 0;
            if (!isNow) return;
            formChange ??= new FormChangeFx(fightPicture.parent, fightPicture, true);
            if (formChange.Play(form, Refresh, form.Note)) raids.Fighter?.StandStill(SecondForms.ShowSeconds);
        }

        private static string DungeonResultTitle(RaidResult result) => result.Won ? $"{result.Boss.Name} is cleared" : result.Left ? "You left the dungeon" : "The dungeon was too strong";

        internal static Texture2D PictureOf(RaidBoss boss, bool large = false) =>
            boss.IsDungeon ? large ? boss.Wave(boss.Phases - 1).Enemy.Picture : boss.Wave(boss.Phases - 1).Enemy.Icon : Resources.Load<Texture2D>(PicturePath + boss.Id);
    }
}
