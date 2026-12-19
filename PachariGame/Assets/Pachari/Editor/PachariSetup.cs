using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Pachari.Editor
{
    /// <summary>Menu tools that generate the default skill assets and the main screen scene.</summary>
    public static class PachariSetup
    {
        private const string SkillsFolder = "Assets/Pachari/Data/Skills";
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private const string PanelSettingsPath = "Assets/Pachari/UI/PachariPanelSettings.asset";
        private const string ThemePath = "Assets/Pachari/UI/PachariTheme.tss";
        private const string MainScreenUxmlPath = "Assets/Pachari/UI/MainScreen.uxml";
        private const string ScenePath = "Assets/Scenes/MainScreen.unity";
        private const string CampArtFolder = "Assets/Pachari/Art/Camp/";
        private const string TownArtFolder = "Assets/Pachari/Art/Town/";
        private const string IconFolder = "Assets/Pachari/Art/Icons/";

        private static readonly (string id, string name, SkillGroup group, string description)[] DefaultSkills =
        {
            ("woodcutting", "Woodcutting", SkillGroup.Gathering, "Fell trees for logs used in woodworking and camp buildings. Each chop can also yield sticks."),
            ("mining", "Mining", SkillGroup.Gathering, "Dig ore and stone for smithing and camp buildings, and gem veins for uncut gems."),
            ("fishing", "Fishing", SkillGroup.Gathering, "Catch fish to cook into food for combat and raids."),
            ("herbalism", "Herbalism", SkillGroup.Gathering, "Gather herbs for potions, and fibre plants to spin into thread."),
            ("farming", "Farming", SkillGroup.Gathering, "Grow crops in real time while you work on other skills."),
            ("hunting", "Hunting", SkillGroup.Gathering, "Hunt animals for leather and meat; birds also drop feathers for arrows."),
            ("smithing", "Smithing", SkillGroup.Crafting, "Forge ore into bars, weapons, armour and tools."),
            ("woodworking", "Woodworking", SkillGroup.Crafting, "Shape logs into bows, staves, shields and furniture."),
            ("cooking", "Cooking", SkillGroup.Crafting, "Turn raw fish and ingredients into healing food."),
            ("alchemy", "Alchemy", SkillGroup.Crafting, "Brew potions that boost skills and keep raids going."),
            ("leatherworking", "Leatherworking", SkillGroup.Crafting, "Stitch hunted leather into light armour that trains Defence quickly."),
            ("weaving", "Weaving", SkillGroup.Crafting, "Spin plants into thread for bowstrings and cloth, and sew cloth into armour for mages."),
            ("melee", "Melee", SkillGroup.Combat, "Fight up close with swords, axes and maces. Strong against Ranged."),
            ("ranged", "Ranged", SkillGroup.Combat, "Attack from a distance with bows and thrown weapons. Strong against Magic."),
            ("magic", "Magic", SkillGroup.Combat, "Cast spells with staves and tomes. Strong against Melee."),
            ("defence", "Defence", SkillGroup.Combat, "Take less damage and wear heavier armour."),
        };

        private const string ItemsFolder = "Assets/Pachari/Data/Items";
        private const string ActionsFolder = "Assets/Pachari/Data/Actions";

        // Every action in the game takes a flat 3 seconds.
        public const float ActionSeconds = 3f;

        /// <summary>XP per action that keeps the XP per second of an action that took <paramref name="seconds"/>.</summary>
        public static int XpForActionSeconds(int xp, float seconds) =>
            xp <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(xp * ActionSeconds / seconds));

        // The 14 original gathering tiers: tier n unlocks at TierLevels[n]. Crafting tiers follow them.
        internal static readonly int[] TierLevels = { 1, 5, 10, 15, 20, 27, 35, 42, 50, 57, 65, 72, 80, 90 };
        internal static readonly int[] TierValue = { 1, 2, 3, 4, 6, 9, 12, 16, 20, 27, 35, 46, 60, 80 };

        // Every gathering unlock level, the original tiers plus the extra actions between them
        // (25-26 per skill), and the XP per 3-second action at each. Fitted with XpTable so levels
        // 1-40 take ~1.25 days, 40-60 ~3.75, 60-80 ~8.75 and 80-99 ~16.9 (~30 days to 99) when always
        // using the best unlocked action, whether a skill uses level 3 (Mining) or not.
        internal static readonly int[] LadderLevels =
            { 1, 3, 5, 8, 10, 15, 20, 24, 27, 31, 35, 38, 42, 46, 50, 53, 57, 61, 65, 68, 72, 76, 80, 85, 90, 95 };
        internal static readonly int[] LadderXp =
            { 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 30, 45, 66, 92, 142, 190, 285, 419, 698, 1140, 1850, 3067, 5083, 8425 };

        /// <summary>XP per action for a gathering action unlocked at <paramref name="level"/> (a ladder level).</summary>
        public static int GatheringXpAt(int level)
        {
            int i = System.Array.IndexOf(LadderLevels, level);
            if (i < 0) throw new System.ArgumentException($"{level} is not a gathering ladder level", nameof(level));
            return LadderXp[i];
        }

        /// <summary>
        /// XP per action for one of <paramref name="skillId"/>'s gathering actions. Where the skill skips
        /// ladder levels after this one (retired ores and logs), the action earns at the rate that crosses
        /// the gap in the full ladder's time, so the ~30-day pace to 99 holds (BalanceTests).
        /// </summary>
        public static int GatheringXpFor(string skillId, int level)
        {
            // Early XP is a handful of points, too coarse to tune, and those levels take hours.
            if (level < 35) return GatheringXpAt(level);
            // Just under 40 a gap reaches past it, so the action makes up only part of it: the full
            // rate would speed up levels 1-40 more than it slows 40 and up.
            double share = level < 40 ? 0.75 : 1;
            int next = GatheringEntries(skillId).Select(e => e.level).Where(l => l > level).DefaultIfEmpty(99).Min();
            next = System.Math.Min(next, 99);
            double xpNeeded = 0, ladderSeconds = 0;
            for (int j = 0; j < LadderLevels.Length; j++)
            {
                int from = System.Math.Max(LadderLevels[j], level);
                int to = System.Math.Min(j + 1 < LadderLevels.Length ? LadderLevels[j + 1] : 99, next);
                if (to <= from) continue;
                double xp = Pachari.Skills.XpTable.XpForLevel(to) - Pachari.Skills.XpTable.XpForLevel(from);
                xpNeeded += xp;
                ladderSeconds += xp / LadderXp[j];
            }
            int ladder = GatheringXpAt(level);
            if (ladderSeconds <= 0) return ladder;
            double gapRate = xpNeeded / ladderSeconds;
            return Mathf.Max(ladder, Mathf.FloorToInt((float)(ladder + (gapRate - ladder) * share)));
        }

        /// <summary>
        /// Sell value of an uncut gem. A gem vein pays about what the other gathering skills earn at that
        /// level (the first version paid up to 2 times, which left a miner with nothing to buy). Jewellery follows these values.
        /// </summary>
        public static int GemValue(string gemName, int level) => gemName.Replace("Uncut ", "") switch
        {
            "Jade" => 4, "Amethyst" => 14, "Topaz" => 29, "Sapphire" => 31, "Emerald" => 54, "Ruby" => 67, "Diamond" => 86,
            _ => GatheringValueAt(level)
        };

        /// <summary>Sell value of a gathered item unlocked at <paramref name="level"/>: TierValue, eased between tiers.</summary>
        public static int GatheringValueAt(int level)
        {
            int i = System.Array.IndexOf(TierLevels, level);
            if (i >= 0) return TierValue[i];
            int hi = 1;
            while (hi < TierLevels.Length - 1 && TierLevels[hi] < level) hi++;
            int lo = hi - 1;
            double t = (level - TierLevels[lo]) / (double)(TierLevels[hi] - TierLevels[lo]);
            return Mathf.Max(1, Mathf.RoundToInt((float)(TierValue[lo] * System.Math.Pow(TierValue[hi] / (double)TierValue[lo], t))));
        }

        /// <summary>Where <paramref name="level"/> sits among the 14 original tiers, as a fraction (27 -> 5, 31 -> 5.5).</summary>
        public static float TierPosition(int level)
        {
            if (level <= TierLevels[0]) return 0;
            for (int i = 1; i < TierLevels.Length; i++)
                if (level <= TierLevels[i])
                    return i - 1 + (level - TierLevels[i - 1]) / (float)(TierLevels[i] - TierLevels[i - 1]);
            int last = TierLevels.Length - 1;
            return last + (level - TierLevels[last]) / (float)(TierLevels[last] - TierLevels[last - 1]);
        }

        // skill id -> verb for action names, then one item per tier. Item icons are
        // Art/Icons/item_<id>.png, drawn by Art/Icons/build_icons.py in Blender.
        private static readonly (string skillId, string verb, string[] items)[] GatheringTiers =
        {
            // null: a tier whose item was retired (RetiredItems) or, in Herbalism, makes room for a fibre
            // plant (Thyme and Rosemary are in ExtraGathering); the others keep their levels.
            ("mining", "Mine", new[] { "Stone", "Copper Ore", "Coal", null, "Iron Ore", "Quartz", "Silver Ore",
                "Obsidian", null, "Bloodstone", "Cobalt Ore", null, "Starmetal Ore", "Aetherite Ore" }),
            ("woodcutting", "Chop", new[] { "Pine Logs", null, "Birch Logs", null, "Oak Logs", "Yew Logs",
                "Maple Logs", null, "Ash Logs", "Redwood Logs", "Cedar Logs", null,
                "Ironwood Logs", "Elderwood Logs" }),
            ("fishing", "Catch", new[] { "Raw Minnow", "Raw Perch", "Raw Trout", "Raw Carp", "Raw Bass", "Raw Eel",
                "Raw Salmon", "Raw Catfish", "Raw Pike", "Raw Sturgeon", "Raw Tuna", "Raw Marlin", "Raw Swordfish",
                "Raw Gloomfin" }),
            ("herbalism", "Pick", new[] { "Mint", "Nettle", "Sage", "Chamomile", null, null, "Lavender",
                "Wolfsbane", "Moonpetal", "Nightshade", "Bloodroot", "Ghostcap", "Starbloom", "Embervine" }),
        };

        // The actions between (and above) the original tiers: (skill, unlock level from LadderLevels,
        // item, action name). Mining: 19 ores in all plus 7 gem veins that give uncut gems.
        // Woodcutting: trees give logs and can also yield sticks. Hunting's extra animals are in
        // HuntingLeatherworkingGenerator.
        private static readonly (string skillId, int level, string item, string action)[] ExtraGathering =
        {
            ("mining", 8, "Uncut Jade", "Mine Jade Vein"),
            ("mining", 31, "Uncut Amethyst", "Mine Amethyst Vein"),
            ("mining", 46, "Uncut Topaz", "Mine Topaz Vein"),
            ("mining", 53, "Uncut Sapphire", "Mine Sapphire Vein"),
            ("mining", 68, "Uncut Emerald", "Mine Emerald Vein"),
            ("mining", 76, "Uncut Ruby", "Mine Ruby Vein"),
            ("mining", 85, "Uncut Diamond", "Mine Diamond Vein"),
            ("mining", 95, "Worldheart Ore", "Mine Worldheart Ore"),

            ("woodcutting", 8, "Hazel Sticks", "Cut Hazel Bush"),
            ("woodcutting", 24, "Juniper Sticks", "Cut Juniper Bush"),
            ("woodcutting", 31, "Holly Sticks", "Cut Holly Bush"),
            ("woodcutting", 38, "Hawthorn Sticks", "Cut Hawthorn Bush"),
            ("woodcutting", 46, "Briar Sticks", "Cut Briar Bush"),
            ("woodcutting", 53, "Boxwood Sticks", "Cut Boxwood Bush"),
            ("woodcutting", 61, "Sumac Sticks", "Cut Sumac Bush"),
            ("woodcutting", 68, "Duskthorn Sticks", "Cut Duskthorn Bush"),
            ("woodcutting", 76, "Silverleaf Sticks", "Cut Silverleaf Bush"),
            ("woodcutting", 85, "Emberbriar Sticks", "Cut Emberbriar Bush"),
            ("woodcutting", 95, "Starthorn Sticks", "Cut Starthorn Bush"),
            ("woodcutting", 95, "Starwood Logs", "Chop Starwood"),
            ("woodcutting", 95, "Starwood Sticks", "Cut Starwood Bush"),

            ("fishing", 8, "Raw Sardine", "Catch Sardine"),
            ("fishing", 24, "Raw Herring", "Catch Herring"),
            ("fishing", 31, "Raw Mackerel", "Catch Mackerel"),
            ("fishing", 38, "Raw Cod", "Catch Cod"),
            ("fishing", 46, "Raw Snapper", "Catch Snapper"),
            ("fishing", 53, "Raw Halibut", "Catch Halibut"),
            ("fishing", 61, "Raw Grouper", "Catch Grouper"),
            ("fishing", 68, "Raw Anglerfish", "Catch Anglerfish"),
            ("fishing", 76, "Raw Moonray", "Catch Moonray"),
            ("fishing", 85, "Raw Stormfin", "Catch Stormfin"),
            ("fishing", 95, "Raw Starscale", "Catch Starscale"),

            // Ten fibre plants for Weaving (ProgressionContentGenerator.Fibres), everyday ones first.
            ("herbalism", 3, "Cotton", "Pick Cotton"),
            ("herbalism", 8, "Flax", "Pull Flax"),
            ("herbalism", 20, "Hemp", "Cut Hemp"),
            ("herbalism", 24, "Thyme", "Pick Thyme"),
            ("herbalism", 27, "Silk Cocoon", "Gather Silk Cocoon"),
            ("herbalism", 31, "Rosemary", "Pick Rosemary"),
            ("herbalism", 38, "Frostlace", "Gather Frostlace"),
            ("herbalism", 46, "Moonreed", "Cut Moonreed"),
            ("herbalism", 53, "Stormvine", "Cut Stormvine"),
            ("herbalism", 61, "Foxglove", "Pick Foxglove"),
            ("herbalism", 68, "Spidervine", "Strip Spidervine"),
            ("herbalism", 76, "Voidlotus", "Gather Voidlotus"),
            ("herbalism", 85, "Starsilk", "Gather Starsilk"),
            ("herbalism", 95, "Dreamblossom", "Pick Dreamblossom"),
        };

        /// <summary>Every generated gathering action of a skill: the original tiers, then the extras.</summary>
        internal static IEnumerable<(int level, string item, string action)> GatheringEntries(string skillId)
        {
            foreach (var (id, verb, items) in GatheringTiers)
                if (id == skillId)
                    for (int tier = 0; tier < items.Length; tier++)
                        // "Mine Iron Ore" reads well; drop "Raw " and " Logs" for shorter action names.
                        if (items[tier] != null) yield return (TierLevels[tier], items[tier],
                            $"{verb} {items[tier].Replace("Raw ", "").Replace(" Logs", "")}");
            foreach (var (id, level, item, action) in ExtraGathering)
                if (id == skillId) yield return (level, item, action);
        }

        /// <summary>"Mine Jade Vein" -> mining.jade_vein.</summary>
        private static string GatheringActionId(string skillId, string actionName) =>
            $"{skillId}.{Slug(actionName.Substring(actionName.IndexOf(' ') + 1))}";

        [MenuItem("Pachari/Create Gathering Actions")]
        public static void CreateGatheringActions() => CreateGatheringActions(null);

        /// <summary>For one skill, or every gathering skill with a tier table when null.</summary>
        internal static void CreateGatheringActions(string onlySkillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null)
            {
                Debug.LogError("Create the default skills first (Pachari > Create Default Skills).");
                return;
            }

            foreach (var (skillId, _, _) in GatheringTiers)
            {
                var skill = database.Get(skillId);
                if (skill == null || (onlySkillId != null && skillId != onlySkillId)) continue;

                string itemFolder = $"{ItemsFolder}/{skill.DisplayName}";
                string actionFolder = $"{ActionsFolder}/{skill.DisplayName}";
                EnsureFolder(itemFolder);
                EnsureFolder(actionFolder);

                var actions = new List<Pachari.Skills.SkillAction>();
                foreach (var (level, itemName, actionName) in GatheringEntries(skillId))
                {
                    string itemId = Slug(itemName);
                    string itemPath = $"{itemFolder}/{itemName}.asset";
                    var item = AssetDatabase.LoadAssetAtPath<Pachari.Items.ItemDefinition>(itemPath);
                    if (item == null)
                    {
                        // Gems have their own values (see GemValue), so a gem vein stays near the other gathering.
                        int value = itemName.StartsWith("Uncut ") ? GemValue(itemName, level) : GatheringValueAt(level);
                        item = ScriptableObject.CreateInstance<Pachari.Items.ItemDefinition>();
                        item.EditorInit(itemId, itemName, value);
                        AssetDatabase.CreateAsset(item, itemPath);
                    }
                    // item_<id>.png from Art/Icons/build_icons.py, where one has been made.
                    var itemIcon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconFolder}item_{itemId}.png");
                    if (itemIcon != null && item.Icon != itemIcon)
                    {
                        item.EditorSetIcon(itemIcon);
                        EditorUtility.SetDirty(item);
                    }

                    if (skillId == "woodcutting" && itemName.EndsWith(" Sticks")) continue;

                    string actionPath = $"{actionFolder}/{actionName}.asset";
                    int xp = GatheringXpFor(skillId, level);
                    var action = AssetDatabase.LoadAssetAtPath<Pachari.Skills.SkillAction>(actionPath);
                    if (action == null)
                    {
                        action = ScriptableObject.CreateInstance<Pachari.Skills.SkillAction>();
                        action.EditorInit(GatheringActionId(skillId, actionName), actionName, skill, level,
                            ActionSeconds, xp, item);
                        AssetDatabase.CreateAsset(action, actionPath);
                    }
                    else if (action.RequiredLevel != level || action.Xp != xp || !Mathf.Approximately(action.Duration, ActionSeconds))
                    {
                        // Existing actions follow the ladder too, so they keep the 3-second pacing.
                        action.EditorSetBalance(level, ActionSeconds, xp);
                        EditorUtility.SetDirty(action);
                    }
                    actions.Add(action);
                }

                if (skillId == "woodcutting")
                {
                    var treeDrops = new (string tree, string[] sticks)[]
                    {
                        ("Chop Pine", new[] { "Hazel Sticks" }),
                        ("Chop Birch", new[] { "Juniper Sticks" }),
                        ("Chop Oak", new[] { "Holly Sticks" }),
                        ("Chop Yew", new[] { "Hawthorn Sticks" }),
                        ("Chop Maple", new[] { "Briar Sticks" }),
                        ("Chop Ash", new[] { "Boxwood Sticks" }),
                        ("Chop Redwood", new[] { "Sumac Sticks" }),
                        ("Chop Cedar", new[] { "Duskthorn Sticks", "Silverleaf Sticks" }),
                        ("Chop Ironwood", new[] { "Emberbriar Sticks" }),
                        ("Chop Elderwood", new[] { "Starthorn Sticks" }),
                        ("Chop Starwood", new[] { "Starwood Sticks" }),
                    };
                    foreach (var (tree, sticks) in treeDrops)
                    {
                        var action = actions.Single(a => a.Id == GatheringActionId(skillId, tree));
                        var drops = action.ChanceDrops.Where(d => d.item != null && !d.item.Id.EndsWith("_sticks")).ToList();
                        foreach (var stick in sticks)
                        {
                            var material = AssetDatabase.LoadAssetAtPath<Pachari.Items.ItemDefinition>($"{itemFolder}/{stick}.asset");
                            drops.Add(new ChanceDrop(material, 25f / sticks.Length, 2, 4));
                        }
                        action.EditorSetChanceDrops(drops);
                        EditorUtility.SetDirty(action);
                    }
                }

                // Keep hand-made actions too, after the generated tiers.
                var merged = actions.Concat(skill.Actions.Where(a => a != null && !actions.Contains(a) &&
                        !(skillId == "woodcutting" && a.Item != null && a.Item.Id.EndsWith("_sticks")) &&
                        !ProgressionContentGenerator.UsesRetiredItem(a)))
                    .OrderBy(a => a.RequiredLevel).ToList();
                skill.EditorSetActions(merged);
                EditorUtility.SetDirty(skill);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Re-applies the tier table (unlock level, seconds, XP) to the generated gathering actions.
        /// Run after changing LadderLevels or LadderXp. Overwrites hand edits to the unlock level, seconds and XP.
        /// </summary>
        [MenuItem("Pachari/Apply Gathering Tier Balance")]
        public static int ApplyGatheringTierBalance()
        {
            int updated = 0;
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            foreach (var (skillId, _, _) in GatheringTiers)
            {
                var skill = database != null ? database.Get(skillId) : null;
                if (skill == null) continue;
                foreach (var (level, _, actionName) in GatheringEntries(skillId))
                {
                    var action = AssetDatabase.LoadAssetAtPath<Pachari.Skills.SkillAction>(
                        $"{ActionsFolder}/{skill.DisplayName}/{actionName}.asset");
                    if (action == null) continue;
                    action.EditorSetBalance(level, ActionSeconds, GatheringXpFor(skillId, level));
                    EditorUtility.SetDirty(action);
                    updated++;
                }
            }
            AssetDatabase.SaveAssets();
            return updated;
        }

        private static string Slug(string name) => name.ToLowerInvariant().Replace(' ', '_');

        /// <summary>Item id of a gathered item's name: "Hazel Sticks" -> hazel_sticks.</summary>
        internal static string SlugId(string name) => Slug(name);

        private static SkillDefinition EnsureSkill(string skillId)
        {
            var (id, name, group, description) = DefaultSkills.Single(d => d.id == skillId);
            string path = $"{SkillsFolder}/{name}.asset";
            var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
            if (skill == null)
            {
                skill = ScriptableObject.CreateInstance<SkillDefinition>();
                skill.EditorInit(id, name, group, description);
                AssetDatabase.CreateAsset(skill, path);
            }
            // Icon rendered by Art/Icons/build_icons.py, if it exists.
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconFolder}skill_{id}.png");
            if (icon != null && skill.Icon != icon)
            {
                skill.EditorSetIcon(icon);
                EditorUtility.SetDirty(skill);
            }
            return skill;
        }

        /// <summary>Adds one default skill to a database that lacks it, in its usual place in the list.</summary>
        internal static SkillDefinition AddDefaultSkill(SkillDatabase database, string skillId)
        {
            var skill = EnsureSkill(skillId);
            int Order(SkillDefinition s)
            {
                int i = System.Array.FindIndex(DefaultSkills, d => d.id == s.Id);
                return i < 0 ? int.MaxValue : i;
            }
            database.EditorSetSkills(database.Skills.Where(s => s != null).Append(skill).Distinct().OrderBy(Order).ToList());
            EditorUtility.SetDirty(database);
            return skill;
        }

        [MenuItem("Pachari/Create Default Skills")]
        public static SkillDatabase CreateDefaultSkills()
        {
            EnsureFolder(SkillsFolder);
            var skills = DefaultSkills.Select(d => EnsureSkill(d.id)).ToList();

            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<SkillDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }
            // Keep any skills someone added by hand, and add missing defaults in order.
            var merged = skills.Concat(database.Skills.Where(s => s != null && !skills.Contains(s))).ToList();
            database.EditorSetSkills(merged);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            CreateGatheringActions();
            ProgressionContentGenerator.Generate();
            return database;
        }

        [MenuItem("Pachari/Create Main Screen Scene")]
        public static string CreateMainScreenScene()
        {
            var database = CreateDefaultSkills();
            var panelSettings = GetOrCreatePanelSettings();
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MainScreenUxmlPath);

            // Build the scene additively so whatever the user has open is left untouched.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            var cameraGo = new GameObject("Main Camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(24, 26, 31, 255);
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0, 0, -10);
            SceneManager.MoveGameObjectToScene(cameraGo, scene);

            var uiGo = new GameObject("MainScreen");
            var document = uiGo.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = uxml;
            ConfigureGameObject(uiGo, database);
            SceneManager.MoveGameObjectToScene(uiGo, scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettingsFirst(ScenePath);
            return ScenePath;
        }

        /// <summary>
        /// Adds the GameManager and both screen controllers to the MainScreen object in an open
        /// MainScreen scene, wiring their references. Safe to run more than once.
        /// </summary>
        [MenuItem("Pachari/Update Main Screen Scene")]
        public static string UpdateMainScreenScene()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            GameObject uiGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainScreen");
            if (uiGo == null) return "MainScreen object not found";

            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            ConfigureGameObject(uiGo, database);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "updated";
        }

        private static void ConfigureGameObject(GameObject go, SkillDatabase database)
        {
            // Not "??": in the editor GetComponent returns a fake-null object that "??" treats as real.
            var manager = GetOrAdd<Pachari.Game.GameManager>(go);
            var mainScreen = GetOrAdd<MainScreenController>(go);
            var profileScreen = GetOrAdd<ProfileScreenController>(go);

            SetReference(manager, "database", database);
            SetReference(mainScreen, "game", manager);
            SetCampArt(mainScreen);
            SetTownArt(mainScreen);
            SetReference(mainScreen, "campIcon", AssetDatabase.LoadAssetAtPath<Texture2D>(IconFolder + "nav_camp.png"));
            SetReference(mainScreen, "townIcon", AssetDatabase.LoadAssetAtPath<Texture2D>(IconFolder + "nav_town.png"));
            SetReference(mainScreen, "bankIcon", AssetDatabase.LoadAssetAtPath<Texture2D>(IconFolder + "nav_bank.png"));
            SetReference(mainScreen, "questIcon", AssetDatabase.LoadAssetAtPath<Texture2D>(IconFolder + "nav_quests.png"));
            SetReference(mainScreen, "shopIcon", AssetDatabase.LoadAssetAtPath<Texture2D>(IconFolder + "nav_shop.png"));
            SetReference(profileScreen, "game", manager);
        }

        /// <summary>Points the main screen at the rendered camp art in Assets/Pachari/Art/Camp.</summary>
        private static void SetCampArt(MainScreenController mainScreen)
        {
            var so = new SerializedObject(mainScreen);
            void Set(string field, Object value) => so.FindProperty("campArt." + field).objectReferenceValue = value;
            Texture2D Tex(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(CampArtFolder + file);
            Set("background", Tex("camp_large_moon.png"));
            Set("lightCenter", Tex("camp_large_light_center.png"));
            Set("lightLeft", Tex("camp_large_light_left.png"));
            Set("lightRight", Tex("camp_large_light_right.png"));
            Set("fireFront", Tex("camp_large_fire_front.png"));
            Set("fireFrontLit", Tex("camp_large_fire_front_lit.png"));
            Set("figureFront", Tex("camp_figure.png"));
            Set("figureBack", Tex("camp_figure_back.png"));
            Set("layout", AssetDatabase.LoadAssetAtPath<TextAsset>(CampArtFolder + "camp_large_layout.json"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Points the main screen at the layered town art (Art/Town/build_town.py): the backdrop
        /// without buildings, the layout, and every building sprite and outline in
        /// Art/Town/Buildings, which the town view looks up by texture name.
        /// </summary>
        private static void SetTownArt(MainScreenController mainScreen)
        {
            var so = new SerializedObject(mainScreen);
            so.FindProperty("townArt.backdrop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(TownArtFolder + "town_bg.png");
            so.FindProperty("townArt.layout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(TownArtFolder + "town_layout.json");
            var textures = new List<Texture2D>();
            const string buildingsFolder = TownArtFolder + "Buildings";
            if (AssetDatabase.IsValidFolder(buildingsFolder))
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { buildingsFolder }))
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                    if (texture != null) textures.Add(texture);
                }
            textures.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var buildings = so.FindProperty("townArt.buildings");
            buildings.arraySize = textures.Count;
            for (int i = 0; i < textures.Count; i++)
                buildings.GetArrayElementAtIndex(i).objectReferenceValue = textures[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PanelSettings GetOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings != null) return settings;

            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static void AddSceneToBuildSettingsFirst(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
