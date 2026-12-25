using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The shop's Outfits tab: a big picture of your own character to try things on, and the outfits and dyes beside it.</summary>
    public partial class MainScreenController
    {
        private const string OutfitsCategory = ShopTabs.OutfitsKey;
        // What is being tried on: an item's id, or null for what is really worn.
        private string triedLookId;
        private FireLitFigure lookFigure;

        private void AddOutfitRows()
        {
            var wardrobe = currentSession.Wardrobe;
            var page = new VisualElement();
            page.AddToClassList("outfits");
            shopList.Add(page);

            var side = new VisualElement();
            side.AddToClassList("outfits__side");
            page.Add(side);
            var tried = Wardrobe.Find(triedLookId);
            var stage = new VisualElement();
            stage.AddToClassList("outfits__stage");
            side.Add(stage);
            stage.Add(LookPreview(tried));
            var name = new Label(tried?.Name ?? "Your character");
            name.AddToClassList("outfits__name");
            side.Add(name);
            var note = new Label(tried == null ? "Pick an outfit or a dye to try it on."
                : wardrobe.IsWorn(tried.Id) ? "You have this on."
                : wardrobe.Owns(tried.Id) ? "Yours. Changing is free."
                : Wardrobe.IsHunterLook(tried) ? "Garrick Thorn gives it for contract marks, at the notice board in the town."
                : LevelGoalCatalog.GoalOfLook(tried.Id) is { } goal ? $"You get it for level {goal.Level} {CombatManager.InSkill(database.Get(goal.SkillId))}."
                : "Looks only: it does not change any numbers.");
            note.AddToClassList("outfits__note");
            side.Add(note);
            if (tried != null)
            {
                bool owns = wardrobe.Owns(tried.Id), worn = wardrobe.IsWorn(tried.Id);
                if (!owns && !Wardrobe.IsHunterLook(tried) && !Wardrobe.IsGoalLook(tried) && GoldShort(tried.GoldCost) is { } why) side.Add(PlainPrice(tried.GoldCost, why));
                else
                {
                    var button = new Button(() => UseLook(tried))
                        { text = worn ? "Take off" : owns ? (tried.IsDye ? "Use this dye" : "Put on") : Wardrobe.IsHunterLook(tried) ? "Go to Garrick" : Wardrobe.IsGoalLook(tried) ? "Show the goal" : IsBigBuyAsked(tried.Id) ? "Click again to buy" : $"Buy · {tried.GoldCost:N0} gold" };
                    button.AddToClassList("button");
                    button.AddToClassList("button--primary");
                    side.Add(button);
                }
            }

            var lists = new VisualElement();
            lists.AddToClassList("outfits__lists");
            page.Add(lists);
            foreach (bool dyes in new[] { false, true })
            {
                var heading = new Label(dyes ? "Dyes" : "Outfits");
                heading.AddToClassList("upgrade-heading");
                lists.Add(heading);
                var grid = new VisualElement();
                grid.AddToClassList("outfits__grid");
                lists.Add(grid);
                foreach (var item in shopShelf.Keep(dyes ? "dyes" : "outfits", Wardrobe.Items.Concat(Wardrobe.HunterItems).Concat(LevelGoalCatalog.Dyes.Select(d => d.dye)).Where(i => i.IsDye == dyes)
                    .OrderBy(i => ShopOrder.RankOf(currentSession, i)), i => i.Id)) grid.Add(LookTile(item));
            }
        }

        private VisualElement LookPreview(LookItem tried)
        {
            var wardrobe = currentSession.Wardrobe;
            string outfit = tried is { IsDye: false } ? tried.Id : wardrobe.OutfitId;
            string dye = tried is { IsDye: true } ? tried.Id : wardrobe.DyeId;
            string style = LocalCampStyle;
            var sprite = Resources.Load<Texture2D>($"Pachari/CampSeats/near_{CampView.CharacterFor(style, LocalCampLevel(style))}");
            // The figure is kept between redraws: working out its lighting is the slow part.
            lookFigure ??= new FireLitFigure();
            lookFigure.AddToClassList("outfits__figure");
            if (sprite != null && lookFigure.userData as Texture2D != sprite)
            {
                lookFigure.SetSprite(sprite, new Vector2(60, 10), true);
                lookFigure.userData = sprite;
            }
            lookFigure.SetLook(Wardrobe.LookText(outfit, dye), Color.white, CampView.CharacterFor(style, LocalCampLevel(style)), false);
            lookFigure.ApplyLight(.5f);
            return lookFigure;
        }

        private Button LookTile(LookItem item)
        {
            var wardrobe = currentSession.Wardrobe;
            bool owns = wardrobe.Owns(item.Id), worn = wardrobe.IsWorn(item.Id);
            var tile = new Button(() => { triedLookId = triedLookId == item.Id ? null : item.Id; RefreshShopView(); });
            tile.AddToClassList("upgrade-group");
            tile.AddToClassList("outfits__tile");
            tile.EnableInClassList("upgrade-group--ready", owns);
            tile.EnableInClassList("upgrade-group--selected", item.Id == triedLookId);
            if (item.IsDye)
            {
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                swatch.AddToClassList("outfits__swatch");
                swatch.style.backgroundColor = LookArt.Tint(item);
                tile.Add(swatch);
            }
            else
            {
                var icon = new Image { image = LookArt.Outfit(item.Id), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("outfits__icon");
                tile.Add(icon);
            }
            void Text(string text, string style)
            {
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.AddToClassList(style);
                tile.Add(label);
            }
            Text(item.Name, "upgrade-group__name");
            Text(worn ? "Worn" : owns ? "Owned" : Wardrobe.IsHunterLook(item) ? $"{Contracts.Find(item.Id).Price} marks" : LevelGoalCatalog.GoalOfLook(item.Id) is { } goal ? $"{database.Get(goal.SkillId)?.DisplayName} {goal.Level}" : $"{item.GoldCost:N0} gold", "upgrade-group__count");
            return tile;
        }

        private void UseLook(LookItem item)
        {
            if (currentSession == null) return;
            var wardrobe = currentSession.Wardrobe;
            if (wardrobe.IsWorn(item.Id)) { wardrobe.TakeOff(item.Id); triedLookId = null; shopStatus.text = $"You took off: {item.Name}."; }
            else if (wardrobe.Owns(item.Id)) { wardrobe.Wear(item.Id); shopStatus.text = $"You put on: {item.Name}."; }
            else if (Wardrobe.IsHunterLook(item)) { ShowContracts(true); return; }
            else if (LevelGoalCatalog.GoalOfLook(item.Id) is { } goal) { OpenMasteryOf(database.Get(goal.SkillId)); return; }
            else if (AsksBigBuy(item.Id, item.Name, item.GoldCost)) return;
            else shopStatus.text = currentSession.BuyLook(item.Id) ? $"Bought: {item.Name}. Your campmates see it too." : "Not enough gold for that yet.";
            RefreshCamp();
            RefreshShopView();
        }
    }
}
