using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Texts of the loaded mods. Their keys start with the namespace of the mod (ex: MY_MOD:THE_ORB_NAME), which is added by
    /// the export: a mod cannot replace a text of the game.
    /// In a mod project, the texts are read from the <see cref="ModLocalizationData"/> assets to preview the descriptions.
    /// </summary>
    public static class ModLocalization
    {
        /// <summary>Texts of a table: key, then language code.</summary>
        private sealed class Table : Dictionary<string, Dictionary<string, ModLocalizationFile.Entry>> {}

        public const string WeaponsTable = "Weapons";
        public const string GlossaryTable = "Glossary";
        public const string StatsTable = "Stats";

        public const string NameSuffix = "_NAME";
        public const string DescriptionSuffix = "_DESC";
        public const string MinifiedDescriptionSuffix = "_DESC_MIN";
        /// <summary>Start of the glossary keys of the weapons, after the namespace.</summary>
        public const string WeaponGlossaryPrefix = "WEAPON_";

        public const string DefaultLanguage = "en";

        private static readonly Dictionary<string, Table> Tables = new();

        /// <summary>True for a key holding the namespace of a mod.</summary>
        public static bool IsModKey(string key) => key != null && key.IndexOf(ProjectileIdRegistry.Separator) >= 0;

        /// <summary>Key as written by the modder, without the namespace.</summary>
        public static string ToLocalKey(string key) => key.Substring(key.IndexOf(ProjectileIdRegistry.Separator) + 1);

        /// <summary>Adds the texts of a mod. Keys without namespace are ignored, the first text of a key is kept.</summary>
        public static void Add(ModLocalizationFile file)
        {
            AddTo(Tables, file, true);
        }

        public static void Clear()
        {
            Tables.Clear();
        }

        /// <summary>
        /// Gets the text of a mod key: in the selected language, else in English, else in any language. Without text, a name
        /// is made from the id and the other texts are empty. False when the key is not a mod one.
        /// </summary>
        public static bool TryGetText(string tableName, string key, out string text)
        {
            var entry = Find(tableName, key);

            if (entry != null)
            {
                text = Format(entry);

                return true;
            }

            if (IsModKey(key))
            {
                text = GetFallback(key);

                return true;
            }

            text = null;

            return false;
        }

        public static bool HasText(string tableName, string key) => Find(tableName, key) != null;

        private static ModLocalizationFile.Entry Find(string tableName, string key)
        {
            if (IsModKey(key))
            {
                var entry = FindIn(Tables, tableName, key);

#if UNITY_EDITOR
                if (entry == null && !Application.isPlaying)
                {
                    entry = FindInProject(tableName, ToLocalKey(key));
                }
#endif

                return entry;
            }

#if UNITY_EDITOR
            return key == null ? null : FindIn(GetPreviewTables(), tableName, key);
#else
            return null;
#endif
        }

        private static ModLocalizationFile.Entry FindIn(Dictionary<string, Table> tables, string tableName, string key)
        {
            if (!tables.TryGetValue(tableName, out var table) || !table.TryGetValue(key, out var languages))
            {
                return null;
            }

            if (languages.TryGetValue(GetLanguage(), out var entry) || languages.TryGetValue(DefaultLanguage, out entry))
            {
                return entry;
            }

            foreach (var other in languages.Values)
            {
                return other;
            }

            return null;
        }

        private static void AddTo(Dictionary<string, Table> tables, ModLocalizationFile file, bool onlyModKeys)
        {
            if (file?.Tables == null)
            {
                return;
            }

            foreach (var source in file.Tables)
            {
                if (source?.Entries == null || string.IsNullOrEmpty(source.Name) || string.IsNullOrEmpty(source.Language))
                {
                    continue;
                }

                if (!tables.TryGetValue(source.Name, out var table))
                {
                    table = new Table();
                    tables.Add(source.Name, table);
                }

                foreach (var entry in source.Entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.Key) || string.IsNullOrWhiteSpace(entry.Text)
                        || (onlyModKeys && !IsModKey(entry.Key)))
                    {
                        continue;
                    }

                    if (!table.TryGetValue(entry.Key, out var languages))
                    {
                        languages = new Dictionary<string, ModLocalizationFile.Entry>();
                        table.Add(entry.Key, languages);
                    }

                    languages.TryAdd(source.Language, entry);
                }
            }
        }

        /// <summary>"MY_MOD:THE_ORB_NAME" becomes "The Orb", the other keys have no readable fallback.</summary>
        private static string GetFallback(string key)
        {
            var localKey = ToLocalKey(key);

            return localKey.EndsWith(NameSuffix, StringComparison.Ordinal)
                ? ProjectileIdRegistry.ToDisplayName(localKey.Substring(0, localKey.Length - NameSuffix.Length).ToLowerInvariant())
                : string.Empty;
        }

        private static string GetLanguage()
        {
            // A mod project may have no localization settings, reading the locale would create some
            var locale = LocalizationSettings.HasSettings ? LocalizationSettings.SelectedLocale : null;

            return locale ? locale.Identifier.Code : DefaultLanguage;
        }

        private static string Format(ModLocalizationFile.Entry entry)
        {
            if (!entry.IsSmart || !LocalizationSettings.HasSettings)
            {
                return entry.Text;
            }

            try
            {
                return LocalizationSettings.StringDatabase.SmartFormatter.Format(entry.Text);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ModLocalization] The smart text {entry.Key} is invalid: {exception.Message}");

                return entry.Text;
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Texts of the game needed by the previews of a mod project (names of the stats and icons), in the Resources of the
        /// mod SDK. This file does not exist in the game project.
        /// </summary>
        public const string PreviewResource = "Datas/ModPreviewTexts";

        private static Dictionary<string, Table> _previewTables;

        private static Dictionary<string, Table> GetPreviewTables()
        {
            if (_previewTables == null)
            {
                _previewTables = new Dictionary<string, Table>();

                var asset = Resources.Load<TextAsset>(PreviewResource);

                if (asset)
                {
                    AddTo(_previewTables, JsonUtility.FromJson<ModLocalizationFile>(asset.text), false);
                }
            }

            return _previewTables;
        }

        /// <summary>Searches the tables of the mods of the project, whose keys have no namespace.</summary>
        private static ModLocalizationFile.Entry FindInProject(string tableName, string localKey)
        {
            var language = GetLanguage();

            foreach (var guid in UnityEditor.AssetDatabase.FindAssets($"t:{nameof(ModLocalizationData)}"))
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var data = UnityEditor.AssetDatabase.LoadAssetAtPath<ModLocalizationData>(path);
                var entry = data ? data.FindEntry(tableName, localKey, language) : null;

                if (entry != null)
                {
                    return entry;
                }
            }

            return null;
        }
#endif
    }
}
