using System;
using System.Collections.Generic;
using Pachari.Audio;
using Pachari.Items;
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

        // Each skill's impact pose (the axe in the stump, the hammer on the anvil, the arrow
        // loosed) and how long each pose holds, starting from the impact and going round
        // the four poses in order. The lengths are fractions of one action and add up to 1.
        // Read every frame, so the tables are built once.
        private static readonly float[] Even = { .25f, .25f, .25f, .25f };
        private static readonly float[] Swing = { .20f, .30f, .32f, .18f };   // hit, recover, raised, swing
        private static readonly float[] Pick = { .22f, .30f, .28f, .20f };    // pull, basket, reach, cut
        private static readonly float[] Bow = { .20f, .25f, .25f, .30f };     // loose, nock, aim, full draw
        private static readonly float[] Hammer = { .22f, .28f, .25f, .25f };  // strike, rest, lift, raised
        private static readonly float[] Cast = { .15f, .10f, .10f, .65f };    // catch, rest, cast, line out
        private static readonly float[] Stir = { .30f, .25f, .25f, .20f };
        private static readonly float[] Pour = { .28f, .27f, .25f, .20f };
        private static (int impact, float[] holds) Timing(string skillId) => skillId switch
        {
            "woodcutting" or "mining" => (2, Swing),
            "herbalism" => (2, Pick),
            "hunting" => (3, Bow),
            "smithing" => (3, Hammer),
            "fishing" => (3, Cast),
            "cooking" => (2, Stir),
            "alchemy" => (2, Pour),
            _ => (2, Even)
        };

        /// <summary>
        /// The pose for a point in the action. <paramref name="hitPhase"/> is where the completion
        /// sound's hit falls, as a fraction of the action after it completes: the impact pose
        /// starts there, so what you see lands with what you hear.
        /// </summary>
        public static int Pose(string skillId, float progress, float hitPhase)
        {
            float u = Mathf.Repeat(progress - hitPhase, 1f);
            // Sawing is a steady back-and-forth: three strokes per action, kept in step with the sound.
            if (skillId == "woodworking") return (2 + Mathf.FloorToInt(u * 12)) % 4;
            var (impact, holds) = Timing(skillId);
            for (int i = 0; i < holds.Length; i++)
            {
                if (u < holds[i]) return (impact + i) % 4;
                u -= holds[i];
            }
            return (impact + 3) % 4;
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

        private static readonly string[] SceneGatheringSkills = { "woodcutting", "mining", "fishing", "herbalism" };
        private Dictionary<string, Texture2D> itemSceneArt;

        /// <summary>
        /// The picture to show for an item in tooltips, the bottom bar and pop-ups. Gathered items
        /// use the same painted art as their skill card (the stone pile, the log, the fish), so the
        /// item looks the same everywhere; everything else keeps its icon.
        /// </summary>
        private Texture2D ItemImage(ItemDefinition item)
        {
            if (item == null) return null;
            if (itemSceneArt == null && database != null)
            {
                itemSceneArt = new Dictionary<string, Texture2D>();
                foreach (var skillId in SceneGatheringSkills)
                {
                    var skill = database.Get(skillId);
                    if (skill == null) continue;
                    foreach (var action in skill.Actions)
                    {
                        if (action?.Item == null || itemSceneArt.ContainsKey(action.Item.Id)) continue;
                        var art = Resources.Load<Texture2D>($"Pachari/Frontier/{skillId}_{Species(action)}");
                        if (art != null) itemSceneArt[action.Item.Id] = art;
                    }
                }
            }
            return itemSceneArt != null && itemSceneArt.TryGetValue(item.Id, out var picture) ? picture : item.Icon;
        }

        private void StyleSkillScene(SkillDefinition skill)
        {
            if (skill.Id != "fishing") RemoveFishingHeaderWaters();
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
            // Gathering is shown as a place; making something there (bait) is a plain crafting card.
            if ((id == "woodcutting" || id == "fishing" || id == "herbalism" || id == "mining") && action.Ingredients.Count == 0)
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
            bool working = runner?.Current?.Skill?.Id == id;
            float t = working ? runner.Progress : Mathf.Repeat(Time.unscaledTime * .4f, 1);
            // The sound starts when the action completes; its hit comes a moment later.
            float hitPhase = working && runner.CurrentDuration > 0f
                ? Mathf.Min(.5f, SoundEffects.HitOffset(id) / runner.CurrentDuration)
                : 0f;
            int pose = animate ? SkillPoses.Pose(id, t, hitPhase) : 0;
            var image = sequence[pose] ?? selected.ActionCharacter;
            if (actionActorImage.image != image) actionActorImage.image = image;
        }
    }
}
