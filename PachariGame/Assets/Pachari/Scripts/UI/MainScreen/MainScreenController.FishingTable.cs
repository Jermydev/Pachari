using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>What can be caught at a spot, with its chances.</summary>
    public partial class MainScreenController
    {
        private string fishingDrawnRodId, fishingDrawnEquippedId, fishingDrawnBaitId;
        private readonly List<(ItemDefinition item, Label count)> fishingCounts = new();

        private void DrawFishingTable(ItemDefinition rod, ItemDefinition equipped, ItemDefinition bait)
        {
            fishingDrawnRodId = rod?.Id;
            fishingDrawnEquippedId = equipped?.Id;
            fishingDrawnBaitId = bait?.Id;
            fishingTable.Clear();
            fishingCounts.Clear();
            if (fishingFront != null) { DrawCatch(rod, bait); return; }
            UpdateCastCard(equipped ?? rod, bait);
            if (rod == null)
            {
                var none = new Label("No fishing rods yet.");
                none.AddToClassList("fishing__hint");
                fishingTable.Add(none);
                return;
            }
            // A rod below this spot's tier can't fish it: show what the rod it needs would catch instead.
            var tooWeak = rod.ToolTier < fishingCast.RequiredToolTier ? rod : null;
            if (tooWeak != null) rod = database?.ToolForTier("fishing", fishingCast.RequiredToolTier) ?? rod;

            // Header: the water on top; under it, in its own box, the rod (picture, name, bite time,
            // average XP) and what the player can do with it, so the picture clearly belongs to the rod.
            var header = new VisualElement();
            header.AddToClassList("fishing-table__header");
            header.AddToClassList("fishing-table__header--stacked");
            var title = new Label(SpotName(fishingCast));
            title.AddToClassList("fishing-table__title");
            header.Add(title);
            var rodRow = new VisualElement();
            rodRow.AddToClassList("fishing-table__rod-row");
            var icon = new Image { image = rod.Icon, scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("fishing-table__rod-icon");
            rodRow.Add(icon);
            var headerRod = rod;
            var titles = new VisualElement();
            titles.AddToClassList("fishing-table__titles");
            var caption = new Label(rod == equipped ? "YOUR ROD" : "ROD SHOWN");
            caption.AddToClassList("fishing-table__rod-caption");
            titles.Add(caption);
            var rodName = new Label(RodLabel(rod));
            rodName.AddToClassList("fishing-table__rod-name");
            titles.Add(rodName);
            ItemHover.MarkRow(rodRow, () => RodKnown(headerRod) ? headerRod : null, icon, rodName);
            var table = fishingCast.CatchTableFor(rod.ToolTier);
            if (!RodKnown(rod)) icon.tintColor = UnknownRodTint;
            var sub = new Label($"Bite every {BiteSecondsFor(rod, bait):0.#}s  ·  ~{CatchOdds.ExpectedXp(table, bait):N0} XP per catch");
            sub.AddToClassList("fishing-table__sub");
            titles.Add(sub);
            rodRow.Add(titles);
            rodRow.Add(FishingRodAction(rod, equipped));
            header.Add(rodRow);
            if (bait != null)
            {
                var withBait = new Label($"Chances with {bait.DisplayName}: {bait.BaitEffectText}");
                withBait.AddToClassList("fishing-table__bait");
                header.Add(withBait);
            }
            fishingTable.Add(header);

            if (tooWeak != null)
            {
                var weak = new Label(WeakRodText(tooWeak, rod));
                weak.AddToClassList("fishing-table__weak");
                fishingTable.Add(weak);
            }

            // The table itself, in three groups. The chance column is what the player compares.
            // Lines this rod can't bring up at all (0%, such as treasure on a Wooden Rod) are left out.
            var lines = Enumerable.Range(0, table.Count).Where(i => table[i].item != null && CatchOdds.Percent(table, i, bait) >= .005f).ToList();
            AddCatchGroup(table, bait, "FISH", lines.Where(i => !table[i].junk && !table[i].rare), "");
            AddCatchGroup(table, bait, "JUNK", lines.Where(i => table[i].junk), "fishing-catch--junk");
            AddCatchGroup(table, bait, "RARE FINDS", lines.Where(i => table[i].rare), "fishing-catch--rare");

            var summary = new Label(CatchSummary(table, lines, bait));
            summary.AddToClassList("fishing-table__summary");
            fishingTable.Add(summary);
        }

        private string WeakRodText(ItemDefinition tooWeak, ItemDefinition rod)
        {
            // The rod on show may be one the player only looks at.
            string named = WithArticle(tooWeak.DisplayName);
            string whose = tooWeak == EquippedFishingRod() || inventory.Count(tooWeak.Id) > 0 ? $"Your {tooWeak.DisplayName}" : char.ToUpperInvariant(named[0]) + named.Substring(1);
            return $"{whose} can't reach {SpotName(fishingCast)}: it needs {SuitedRodName(fishingCast)} or better. This is what {(RodKnown(rod) ? WithArticle(rod.DisplayName) : "that rod")} would catch here.";
        }

        private string CatchSummary(IReadOnlyList<CatchEntry> table, List<int> lines, ItemDefinition bait)
        {
            float Share(System.Func<CatchEntry, bool> which) => lines.Where(i => which(table[i])).Sum(i => CatchOdds.Percent(table, i, bait));
            float rareShare = Share(c => c.rare);
            string summary = $"{Chance(Share(c => !c.junk && !c.rare))} fish  ·  {Chance(Share(c => c.junk))} junk" +
                                    (rareShare > 0 ? $"  ·  {Chance(rareShare)} rare" : "  ·  no rare finds with this rod");
            if (Pachari.Game.GearFinds.WithLater(Pachari.Game.GearFinds.ForWater(fishingCast), "fishing", database) is { IsNone: false } gear) summary += $"  ·  {gear.Total:0.##}% Fishing gear";
            return summary;
        }

        /// <summary>A fishing spot by its water and depth: "Mill Pond · Deep Waters".</summary>
        private static string SpotName(SkillAction spot) =>
            spot == null ? "" : $"{spot.WaterName}  ·  {(spot.IsDeepSpot ? "Deep Waters" : "Shallow Waters")}";

        private void AddCatchGroup(IReadOnlyList<CatchEntry> table, ItemDefinition bait, string heading, IEnumerable<int> lines, string rowClass)
        {
            var list = lines.ToList();
            if (list.Count == 0) return;
            var caption = new VisualElement();
            caption.AddToClassList("fishing-catch__caption");
            foreach (var (text, cls) in new[] { (heading, "fishing-catch__name"), ("CHANCE", "fishing-catch__chance"), ("XP", "fishing-catch__xp"), ("BANK", "fishing-catch__bank") })
            {
                var label = new Label(text);
                label.AddToClassList(cls);
                caption.Add(label);
            }
            fishingTable.Add(caption);
            foreach (int line in list)
            {
                var entry = table[line];
                var row = new VisualElement();
                row.AddToClassList("fishing-catch");
                if (!string.IsNullOrEmpty(rowClass)) row.AddToClassList(rowClass);
                RegisterCursorItemTooltip(row, entry.item);
                var nameBox = new VisualElement();
                nameBox.AddToClassList("fishing-catch__name");
                var icon = new Image { image = ItemImage(entry.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("fishing-catch__icon");
                nameBox.Add(icon);
                var name = new Label(entry.item.DisplayName.Replace("Raw ", "")) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("fishing-catch__label");
                nameBox.Add(name);
                row.Add(nameBox);
                float percent = CatchOdds.Percent(table, line, bait);
                var chance = new Label(Chance(percent));
                chance.AddToClassList("fishing-catch__chance");
                // Green when the bait raises a chance, grey when it lowers one.
                if (bait != null)
                {
                    float plain = CatchOdds.Percent(table, line, null);
                    chance.EnableInClassList("fishing-catch__chance--up", percent > plain + .005f);
                    chance.EnableInClassList("fishing-catch__chance--down", percent < plain - .005f);
                    chance.tooltip = $"{Chance(plain)} without bait";
                }
                row.Add(chance);
                var xp = new Label(entry.xp.ToString("N0"));
                xp.AddToClassList("fishing-catch__xp");
                row.Add(xp);
                var count = new Label();
                count.AddToClassList("fishing-catch__bank");
                row.Add(count);
                fishingCounts.Add((entry.item, count));
                fishingTable.Add(row);
            }
        }

        // 20%, 4.8%, 0.33%: enough digits to tell small chances apart.
        private static string Chance(float percent) =>
            percent >= 10 ? $"{percent:0.#}%" : $"{percent:0.0#}%";
    }
}
