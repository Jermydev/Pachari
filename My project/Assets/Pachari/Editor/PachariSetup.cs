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

        private static readonly (string id, string name, SkillGroup group, string description)[] DefaultSkills =
        {
            ("woodcutting", "Woodcutting", SkillGroup.Gathering, "Fell trees for logs used in woodworking and camp buildings."),
            ("mining", "Mining", SkillGroup.Gathering, "Dig ore and stone for smithing and camp buildings."),
            ("fishing", "Fishing", SkillGroup.Gathering, "Catch fish to cook into food for combat and raids."),
            ("herbalism", "Herbalism", SkillGroup.Gathering, "Gather herbs and plants used to brew potions."),
            ("smithing", "Smithing", SkillGroup.Crafting, "Forge ore into bars, weapons, armour and tools."),
            ("woodworking", "Woodworking", SkillGroup.Crafting, "Shape logs into bows, staves, shields and furniture."),
            ("cooking", "Cooking", SkillGroup.Crafting, "Turn raw fish and ingredients into healing food."),
            ("alchemy", "Alchemy", SkillGroup.Crafting, "Brew potions that boost skills and keep raids going."),
            ("melee", "Melee", SkillGroup.Combat, "Fight up close with swords, axes and maces. Strong against Ranged."),
            ("ranged", "Ranged", SkillGroup.Combat, "Attack from a distance with bows and thrown weapons. Strong against Magic."),
            ("magic", "Magic", SkillGroup.Combat, "Cast spells with staves and tomes. Strong against Melee."),
            ("defence", "Defence", SkillGroup.Combat, "Take less damage and wear heavier armour."),
        };

        [MenuItem("Pachari/Create Default Skills")]
        public static SkillDatabase CreateDefaultSkills()
        {
            EnsureFolder(SkillsFolder);
            var skills = new List<SkillDefinition>();
            foreach (var (id, name, group, description) in DefaultSkills)
            {
                string path = $"{SkillsFolder}/{name}.asset";
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
                if (skill == null)
                {
                    skill = ScriptableObject.CreateInstance<SkillDefinition>();
                    skill.EditorInit(id, name, group, description);
                    AssetDatabase.CreateAsset(skill, path);
                }
                skills.Add(skill);
            }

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
            var controller = uiGo.AddComponent<MainScreenController>();
            var so = new SerializedObject(controller);
            so.FindProperty("database").objectReferenceValue = database;
            so.ApplyModifiedPropertiesWithoutUndo();
            SceneManager.MoveGameObjectToScene(uiGo, scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettingsFirst(ScenePath);
            return ScenePath;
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
