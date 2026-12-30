using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    // The fighter in combat: four poses per fighting style and for guarding, on a common ground line.
    // One load per style, no frame allocations.
    internal static class SkillPoses
    {
        public static Texture2D[] Load(string skillId)
        {
            var poses = new Texture2D[4];
            for (int i = 0; i < poses.Length; i++)
                poses[i] = Resources.Load<Texture2D>($"Pachari/Frontier/{skillId}_{i}");
            return poses;
        }

    }

    public partial class MainScreenController
    {
        // The picture behind the animals of an area.
        private static string LandscapeOf(string area) => area switch { "Pasture" => "pasture", "Wetlands" => "marsh", "Highlands" => "peaks", "Caldera" => "caldera", _ => "forest" };

        private static string Species(SkillAction action) => GatherAreas.Species(action);

        private static Texture2D ItemImage(ItemDefinition item) => item != null ? item.Icon : null;

        private readonly Dictionary<string, float> skillScrolls = new();
        private string scrolledSkillId;

        // Every skill page opens where it was left. The first time it opens on what runs there, or on the best the player has reached.
        private void KeepScrollOf(SkillDefinition skill)
        {
            if (skillDetail is not ScrollView scroll) return;
            if (scrolledSkillId != null) skillScrolls[scrolledSkillId] = scroll.scrollOffset.y;
            scrolledSkillId = skill.Id;
            scroll.scrollOffset = Vector2.zero;
            OnceLaidOut(scroll, () =>
            {
                if (selected != skill || playerSkills == null) return; // the profile may be closed by now
                if (skillScrolls.TryGetValue(skill.Id, out float y)) { scroll.scrollOffset = new Vector2(0, y); return; }
                if (skill.Id is "fishing" or "farming" or Cauldrons.SkillId || IsCombatSkill(skill.Id)) return;
                // What a link or the search opened comes first, or the page would run away from the card that is lit up.
                var goal = openedCard?.Skill == skill ? openedCard : runner?.Current?.Skill == skill ? runner.Current : IsCraftingSkill(skill) ? selectedCraftingRecipe
                    : skill.Actions.Where(a => a != null && a.IsUnlocked(playerSkills) && cards.ContainsKey(a)).OrderByDescending(a => a.RequiredLevel).FirstOrDefault();
                if (goal == null || !cards.TryGetValue(goal, out var card)) return;
                // A card that can be seen well enough stays where it is, with the top of the page.
                void Show()
                {
                    var view = scroll.contentViewport.worldBound;
                    var box = card.Root.worldBound;
                    if (selected == skill && card.Root.panel != null && box.yMin + box.height * .7f > view.yMax) scroll.ScrollTo(card.Root);
                }
                Show();
                scroll.schedule.Execute(Show).StartingIn(250); // while the game loads, the cards find their places a little later
            });
        }

        /// <summary>
        /// The parts that look different on every skill. The page around them does not get these classes: Unity then matches the styles of all below it again,
        /// and the whole fight page lies there too, seen or not (13 ms on every change of the page).
        /// </summary>
        private IEnumerable<VisualElement> PlaceParts => new[] { skillDetail, gatherPanel }.Where(part => part != null);

        private void StylePlaceParts(SkillDefinition skill)
        {
            var parts = PlaceParts.Append(skillBackdrop);
            if (IsCombatSkill(skill.Id)) parts = new[] { skillBackdrop }; // the others are hidden there, and keep what they had
            string scene = "scene-" + skill.Id;
            foreach (var part in parts)
            {
                if (part == null || part.ClassListContains(scene)) continue;
                foreach (string old in part.GetClasses().Where(c => c.StartsWith("scene-")).ToList()) part.RemoveFromClassList(old);
                part.AddToClassList(scene);
            }
        }

        private void StyleSkillScene(SkillDefinition skill)
        {
            if (skill.Id != "fishing") RemoveFishingHeaderWaters();
            KeepScrollOf(skill);
            StylePlaceParts(skill);
            var title = actionsSection.Q<Label>(className: "section-title");
            if (title != null) title.text = skill.Id switch
            {
                "hunting" => "HUNTING GROUNDS",
                "woodcutting" => "FOREST STANDS",
                "mining" => "ORE VEINS",
                "fishing" => "FISHING WATERS",
                "herbalism" => "FIELD JOURNAL",
                "smithing" => "FOUNDRY",
                "woodworking" => "CARVER'S BENCH",
                "leatherworking" => "TANNER'S RACK",
                "weaving" => "LOOM & SPINDLE",
                "runecarving" => "RUNE BENCH",
                "cooking" => "HEARTH & PANTRY",
                "alchemy" => "APOTHECARY",
                _ => skill.DisplayName
            };
        }

        private void BuildTrails()
        {
            string area = BuildAreaTabs();
            var trail = selected.Actions.Where(a => a != null && GatherAreas.AreaOf(database, a) == area).ToList();
            int low = FoldLowCards(trail);
            foreach (var action in trail)
                if (!foldedCards.Contains(action)) actionList.Add(CreateCard(action));
            AddLowCardsLine(low);
            MarkSquares();
            SetDisplay(actionsEmpty, false);
            SetDisplay(actionsHint, false);
            RefreshCards();
            FitCardsToWidth(actionList);
            actionList.schedule.Execute(() => FitCardsToWidth(actionList));
        }

        // The scenic preview is part of the existing action target. Costs, tool gates,
        // owned counts, tooltip and progress all continue to use the original action.
        private void AddScenery(VisualElement card, SkillAction action, Image icon)
        {
            var id = action.Skill.Id;
            if (id == "hunting")
            {
                var animal = Species(action);
                string area = GatherAreas.OfAnimal(animal);
                var portrait = Resources.Load<Texture2D>("Pachari/Frontier/" + animal);
                Landscape(card, LandscapeOf(area), area, portrait);
                return;
            }
            // Gathering is shown as a place; making something there (bait) is a plain crafting card.
            if ((id == "woodcutting" || id == "fishing" || id == "herbalism" || id == "mining") && action.Ingredients.Count == 0)
            {
                GatherLandscape(card, action);
                icon.parent.style.display = DisplayStyle.None;
            }
        }

        // The same drawing painted larger and sharper, where there is one. The phone draws it small and keeps the small file.
        internal const string LargeFolder = "Pachari/Gathering/";
        private Texture2D GatherPicture(string name) =>
            (phoneLayout ? null : Resources.Load<Texture2D>(LargeFolder + name)) ?? Resources.Load<Texture2D>("Pachari/Frontier/" + name);

        private void GatherLandscape(VisualElement card, SkillAction action, bool undiscovered = false)
        {
            string id = action.Skill.Id;
            string place = id switch
            {
                "woodcutting" => action.RequiredLevel < 35 ? "oakwood" : "forest",
                "mining" => Species(action) switch
                {
                    "stone" or "quartz" or "sand_bucket" => "quarry_terraces",
                    "jade_vein" => "quarry_pink", // the pink Tourmaline
                    "copper_ore" or "topaz_vein" => "quarry_canyon",
                    "emerald_vein" => "quarry_grotto",
                    "coal" => "quarry_lanterns",
                    "iron_ore" or "bloodstone" => "quarry_rail",
                    "amethyst_vein" or "diamond_vein" or "worldheart_ore" => "quarry_cathedral",
                    "obsidian" or "ruby_vein" => "quarry_caldera",
                    "silver_ore" or "sapphire_vein" or "cobalt_ore" => "quarry_depths",
                    "starmetal_ore" or "aetherite_ore" => "quarry_crater",
                    _ => "mine"
                },
                "fishing" => action.RequiredLevel < 35 ? "lake" : "marsh",
                _ => "garden"
            };
            var art = GatherPicture($"{id}_{Species(action)}");
            Landscape(card, place, null, art != null ? art : action.Item?.Icon);
            if (undiscovered)
            {
                var scene = card.Q(className: "landscape");
                scene.style.unityBackgroundImageTintColor = new Color(.52f, .56f, .65f);
                scene.Q<Image>().tintColor = HasGatherCard ? new Color(.2f, .18f, .2f) : new Color(.07f, .09f, .13f);
            }
        }

        private void Landscape(VisualElement card, string landscape, string caption, Texture2D art)
        {
            var view = new VisualElement { pickingMode = PickingMode.Ignore };
            view.AddToClassList("landscape");
            // On its own page it stands in the painting of the page and needs no second one behind it.
            var background = HasGatherCard ? null : Resources.Load<Texture2D>("Pachari/Frontier/" + landscape);
            if (background != null) view.style.backgroundImage = new StyleBackground(background);
            var shade = new VisualElement { pickingMode = PickingMode.Ignore };
            shade.AddToClassList("landscape__ground");
            view.Add(shade);
            var subject = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            subject.AddToClassList("landscape__subject");
            view.Add(subject);
            if (caption != null)
            {
                var tag = new Label(caption.ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
                tag.AddToClassList("landscape__tag");
                view.Add(tag);
            }
            card.Add(view);
        }

    }
}
