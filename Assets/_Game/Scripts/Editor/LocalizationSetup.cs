using System.IO;
using System.Linq;
using System.Text;
using Game.UI;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Android;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.AddressableAssets.Android;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Game.Editor
{
    /// <summary>
    /// Sets up the Localization package (Phase 2 plan, M1: text in string tables from here on): the settings
    /// asset, English as the project language, and the "UI" string table filled from <see cref="UiStrings"/>.
    /// The English in the code is the source: running this again updates the English entries and takes out the ones
    /// the code no longer has; other languages are added in the table and are never overwritten here.
    /// </summary>
    public static class LocalizationSetup
    {
        const string Dir = "Assets/_Game/Localization";
        const string SettingsPath = Dir + "/LocalizationSettings.asset";
        const string LocalesDir = Dir + "/Locales";
        const string TablesDir = Dir + "/Tables";

        [MenuItem("Game/Localization/Sync UI String Table")]
        static void Menu() => Debug.Log(Sync());

        public static string Sync()
        {
            var log = new StringBuilder("[localization] ");
            Directory.CreateDirectory(LocalesDir);
            Directory.CreateDirectory(TablesDir);

            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (!settings)
            {
                settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsPath);
                if (!settings)
                {
                    settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                    AssetDatabase.CreateAsset(settings, SettingsPath);
                    log.Append("settings created; ");
                }
                LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            }

            var en = LocalizationEditorSettings.GetLocale(new LocaleIdentifier("en"));
            if (!en)
            {
                en = Locale.CreateLocale(new LocaleIdentifier("en"));
                AssetDatabase.CreateAsset(en, $"{LocalesDir}/English (en).asset");
                LocalizationEditorSettings.AddLocale(en);
                log.Append("English added; ");
            }

            // English is the language the game starts in when the phone's language has no table yet
            var so = new SerializedObject(settings);
            var project = so.FindProperty("m_ProjectLocaleIdentifier.m_Code");
            if (project != null && project.stringValue != "en") { project.stringValue = "en"; so.ApplyModifiedPropertiesWithoutUndo(); }

            var collection = LocalizationEditorSettings.GetStringTableCollection(UiText.Table)
                             ?? LocalizationEditorSettings.CreateStringTableCollection(UiText.Table, TablesDir);
            var table = collection.GetTable(en.Identifier) as StringTable ?? collection.AddNewTable(en.Identifier) as StringTable;

            int added = 0, changed = 0;
            foreach (var s in UiStrings.All())
            {
                var entry = table.GetEntry(s.key);
                if (entry == null) { table.AddEntry(s.key, s.english); added++; }
                else if (entry.Value != s.english) { entry.Value = s.english; changed++; }
            }
            // nobody should translate a text that is no longer in the game
            var keys = UiStrings.All().Select(s => s.key).ToHashSet();
            var unused = collection.SharedData.Entries.Where(e => !keys.Contains(e.Key)).Select(e => (e.Id, e.Key)).ToList();
            foreach (var (id, _) in unused) collection.RemoveEntry(id);
            if (unused.Count > 0) log.Append("no longer used, taken out: " + string.Join(", ", unused.Select(u => u.Key)) + "; ");
            EditorUtility.SetDirty(table);
            EditorUtility.SetDirty(collection.SharedData);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            // the tables ship in the base download (plan section 5): install time, never a pack to wait for
            var groups = AddressableAssetSettingsDefaultObject.Settings.groups.Where(g => g && g.Name.StartsWith("Localization")).ToList();
            foreach (var g in groups)
            {
                var pad = g.GetSchema<PlayAssetDeliverySchema>() ?? g.AddSchema<PlayAssetDeliverySchema>();
                if (pad.AssetPackDeliveryType != DeliveryType.InstallTime) { pad.AssetPackDeliveryType = DeliveryType.InstallTime; EditorUtility.SetDirty(pad); }
            }
            AssetDatabase.SaveAssets();

            log.Append($"table '{UiText.Table}': {table.Count} entries ({added} added, {changed} updated)");
            log.Append("; install-time groups: " + string.Join(", ", groups.Select(g => g.Name)));
            return log.ToString();
        }
    }
}
