using System;
using System.Collections.Generic;
using Pachari.Skills;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    // Each sequence is registered on a common ground line. One load per skill, no frame allocations.
    internal static class SkillPoses
    {
        public static Texture2D[] Load(string skillId)
        {
            var poses = new Texture2D[4];
            for (int i = 0; i < poses.Length; i++)
                poses[i] = Resources.Load<Texture2D>($"Pachari/Frontier/{skillId}_{i}");
            return poses;
        }

        public static int Pose(string skillId, float progress)
        {
            if (skillId == "fishing") return progress < .10f ? 0 : progress < .21f ? 1 : progress < .83f ? 2 : 3;
            if (skillId == "woodworking") return Mathf.FloorToInt(progress * 12) % 4;
            if (skillId == "hunting" || skillId == "smithing") return progress < .26f ? 0 : progress < .46f ? 1 : progress < .79f ? 2 : 3;
            return progress < .24f ? 0 : progress < .41f ? 1 : progress < .69f ? 2 : 3;
        }
    }

    public partial class MainScreenController
    {
        private readonly Dictionary<string, Texture2D[]> workSequences = new();
        private string sceneClass;
        private string huntingRegion;
        private static readonly string[] HuntingRegions = { "All trails", "Pasture", "Forest", "Wetlands", "Highlands", "Caldera" };

        private static (string landscape, string place) Habitat(string species) => species switch
        {
            "chicken" or "rabbit" or "pig" or "turkey" or "cow" => ("pasture", "Pasture"),
            "duck" or "goose" or "moose" or "basilisk" => ("marsh", "Wetlands"),
            "goat" or "hawk" or "eagle" or "lynx" or "direwolf" or "griffin" or "thunderbird" => ("peaks", "Highlands"),
            "phoenix" or "wyvern" or "manticore" => ("caldera", "Caldera"),
            _ => ("forest", "Forest")
        };

        private static string Species(SkillAction action) => action.Id.Substring(action.Id.LastIndexOf('.') + 1);

        private void StyleSkillScene(SkillDefinition skill)
        {
            if (sceneClass != null) skillDetailHost.RemoveFromClassList(sceneClass);
            sceneClass = "scene-" + skill.Id;
            skillDetailHost.AddToClassList(sceneClass);
            if (skillDetail is ScrollView scroll) scroll.scrollOffset = Vector2.zero;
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
                "cooking" => "HEARTH & PANTRY",
                "alchemy" => "APOTHECARY",
                _ => skill.DisplayName
            };
        }

        private void BuildTrails()
        {
            actionTabs.Clear();
            actionTabs.style.display = DisplayStyle.Flex;
            huntingRegion ??= HuntingRegions[0];
            foreach (string region in HuntingRegions)
            {
                var button = new Button(() => { huntingRegion = region; BuildActionCards(); }) { text = region };
                button.AddToClassList("shop-category");
                button.EnableInClassList("shop-category--selected", region == huntingRegion);
                actionTabs.Add(button);
            }
            foreach (var action in selected.Actions)
                if (action != null && (huntingRegion == HuntingRegions[0] || Habitat(Species(action)).place == huntingRegion))
                    actionList.Add(CreateCard(action));
            SetDisplay(actionsEmpty, false);
            SetDisplay(actionsHint, false);
            RefreshCards();
        }

        // The scenic preview is part of the existing action target. Costs, tool gates,
        // owned counts, tooltip and progress all continue to use the original action.
        private void AddScenery(VisualElement card, SkillAction action, Image icon)
        {
            var id = action.Skill.Id;
            if (id == "hunting")
            {
                var animal = Species(action);
                var location = Habitat(animal);
                var portrait = Resources.Load<Texture2D>("Pachari/Frontier/" + animal);
                Landscape(card, location.landscape, location.place, portrait);
                return;
            }
            if (id == "woodcutting" || id == "fishing" || id == "herbalism" || id == "mining")
            {
                GatherLandscape(card, action);
                icon.parent.style.display = DisplayStyle.None;
            }
        }

        private static void GatherLandscape(VisualElement card, SkillAction action, bool undiscovered = false)
        {
            string id = action.Skill.Id;
            string place = id switch
            {
                "woodcutting" => action.RequiredLevel < 35 ? "oakwood" : "forest",
                "mining" => action.RequiredLevel < 35 ? "mine" : "geode",
                "fishing" => action.RequiredLevel < 35 ? "lake" : "marsh",
                _ => "garden"
            };
            var art = Resources.Load<Texture2D>($"Pachari/Frontier/{id}_{Species(action)}");
            Landscape(card, place, null, art != null ? art : action.Item?.Icon);
            if (undiscovered)
            {
                var scene = card.Q(className: "landscape");
                scene.style.unityBackgroundImageTintColor = new Color(.52f, .56f, .65f);
                scene.Q<Image>().tintColor = new Color(.07f, .09f, .13f);
            }
        }

        private static void Landscape(VisualElement card, string landscape, string caption, Texture2D art)
        {
            var view = new VisualElement { pickingMode = PickingMode.Ignore };
            view.AddToClassList("landscape");
            var background = Resources.Load<Texture2D>("Pachari/Frontier/" + landscape);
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

        // Keep the worker's feet on the same ground line even with the loadout open.
        private void FitWorkerToScene()
        {
            if (actionActorImage == null) return;
            var stage = actionActorStage.worldBound;
            float size = Mathf.Min(stage.width, stage.height);
            if (equipmentDrawer.style.display == DisplayStyle.Flex && equipmentDrawer.worldBound.xMin < stage.xMax)
                size = Mathf.Min(size, Mathf.Max(0f, stage.yMax - equipmentDrawer.worldBound.yMax - 10f));
            if (!float.IsNaN(size)) actionActorImage.style.height = size;
        }

        private void DrawWorker(string id)
        {
            if (id == null || actionActorImage == null) return;
            if (!workSequences.TryGetValue(id, out var sequence))
                workSequences[id] = sequence = SkillPoses.Load(id);
            bool animate = GameSettings.BackgroundMotion && GameSettings.ActionAnimations;
            float t = runner?.Current?.Skill?.Id == id ? runner.Progress : Mathf.Repeat(Time.unscaledTime * .4f, 1);
            int pose = animate ? SkillPoses.Pose(id, t) : 0;
            var image = sequence[pose] ?? selected.ActionCharacter;
            if (actionActorImage.image != image) actionActorImage.image = image;
        }
    }
}
