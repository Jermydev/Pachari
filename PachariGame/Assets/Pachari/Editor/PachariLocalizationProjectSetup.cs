using System.Linq;
using Pachari.Localization;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Pachari.Editor
{
    /// <summary>Creates the editable Unity Localization locales and UI string tables once per project.</summary>
    [InitializeOnLoad]
    public static class PachariLocalizationProjectSetup
    {
        private const string LocaleFolder = "Assets/Pachari/Localization/Locales";
        private const string TableFolder = "Assets/Pachari/Localization/Tables";
        private const string SettingsPath = "Assets/Pachari/Localization/LocalizationSettings.asset";

        static PachariLocalizationProjectSetup()
        {
            EditorApplication.delayCall += EnsureProjectAssets;
        }

        [MenuItem("Pachari/Localization/Build or Refresh Starter Tables")]
        public static void EnsureProjectAssets()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EnsureFolder("Assets/Pachari", "Localization");
            EnsureFolder("Assets/Pachari/Localization", "Locales");
            EnsureFolder("Assets/Pachari/Localization", "Tables");

            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings == null) settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "Pachari Localization Settings";
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;

            foreach (var language in PachariLocalizationContent.Languages)
            {
                var locale = LocalizationEditorSettings.GetLocale(new LocaleIdentifier(language.Code));
                string path = $"{LocaleFolder}/{language.Code}.asset";
                if (locale == null) locale = AssetDatabase.LoadAssetAtPath<Locale>(path);
                if (locale == null)
                {
                    locale = Locale.CreateLocale(new LocaleIdentifier(language.Code));
                    if (locale == null) continue;
                    locale.LocaleName = language.NativeName;
                    locale.name = language.Code;
                    AssetDatabase.CreateAsset(locale, path);
                }
                else if (locale.LocaleName != language.NativeName)
                {
                    locale.LocaleName = language.NativeName;
                    EditorUtility.SetDirty(locale);
                }
                if (!LocalizationEditorSettings.GetLocales().Contains(locale))
                    LocalizationEditorSettings.AddLocale(locale);
            }

            var english = LocalizationEditorSettings.GetLocale(new LocaleIdentifier("en"));
            if (english != null) LocalizationSettings.ProjectLocale = english;

            var collection = LocalizationEditorSettings.GetStringTableCollection(PachariLocalization.TableName);
            if (collection == null)
                collection = LocalizationEditorSettings.CreateStringTableCollection(PachariLocalization.TableName, TableFolder);
            if (collection == null)
            {
                AssetDatabase.SaveAssets();
                Debug.LogError("Pachari localization table could not be created. Check the Localization package and Addressables settings.");
                return;
            }

            foreach (var table in collection.StringTables)
            {
                int localeIndex = System.Array.FindIndex(PachariLocalizationContent.Languages,
                    language => language.Code == table.LocaleIdentifier.Code);
                if (localeIndex < 0) continue;
                foreach (var row in PachariLocalizationContent.Rows)
                {
                    string value = row.Values.Length > localeIndex && !string.IsNullOrWhiteSpace(row.Values[localeIndex])
                        ? row.Values[localeIndex] : row.Values[0];
                    var entry = table.GetEntry(row.Key) ?? table.AddEntry(row.Key, value);
                    entry.Value = value;
                }
                EditorUtility.SetDirty(table);
            }
            EditorUtility.SetDirty(collection.SharedData); // holds the keys of rows added above
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
