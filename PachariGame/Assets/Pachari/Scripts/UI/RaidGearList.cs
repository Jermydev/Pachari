using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The pieces one raid boss has, each with a button that makes it from shards. On the raid page and in the bank.</summary>
    internal sealed class RaidGearList : VisualElement
    {
        private sealed class Row { public VisualElement Root; public Image Icon; public Label Name; public Button Make; public ItemDefinition Item; }

        private readonly List<Row> rows = new();
        private readonly Action made;

        public Action<ItemDefinition, VisualElement> ItemHovered;
        public Action ItemHoverEnded;

        /// <param name="made">Called after a piece was made, so the page can show the new numbers.</param>
        public RaidGearList(Action made)
        {
            this.made = made;
            for (int i = 0; i < RaidCatalog.Bosses.Max(b => b.GearIds.Count); i++) Add(MakeRow());
        }

        private Raids raids;

        private VisualElement MakeRow()
        {
            var row = new Row { Root = RaidView.Box("raid-gear"), Icon = RaidView.Picture("raid-gear__icon"), Name = RaidView.Text("raid-gear__name") };
            row.Make = RaidView.MakeButton("Make", () => { if (raids.Make(row.Item.Id)) made(); }, null, "raid__small-button");
            foreach (var part in new VisualElement[] { row.Icon, row.Name, row.Make }) row.Root.Add(part);
            row.Icon.RegisterCallback<PointerEnterEvent>(_ => { if (row.Item != null) ItemHovered?.Invoke(row.Item, row.Icon); });
            row.Icon.RegisterCallback<PointerLeaveEvent>(_ => ItemHoverEnded?.Invoke());
            rows.Add(row);
            return row.Root;
        }

        /// <summary>Shows this boss's pieces; the giant has none.</summary>
        /// <param name="canMake">False where the page is only for looking.</param>
        public void Refresh(Raids newRaids, SkillDatabase database, RaidBoss boss, bool canMake = true)
        {
            raids = newRaids;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.Item = i < boss.GearIds.Count ? database.FindItem(boss.GearIds[i]) : null;
                RaidView.Show(row.Root, row.Item != null);
                if (row.Item == null) continue;
                row.Icon.image = row.Item.Icon;
                row.Name.text = row.Item.DisplayName;
                RaidView.Show(row.Make, canMake);
                MainScreenController.Allow(row.Make, raids.WhyNotMake(row.Item.Id));
            }
        }
    }
}
