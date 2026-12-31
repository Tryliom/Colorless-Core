using System.Collections.Generic;
using MyInspector;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
#endif

namespace ColorlessOdyssey
{
    public enum ModTextKind
    {
        Weapon,
        Relic,
        Enemy,
        Stat
    }

    /// <summary>Element of a mod having texts, with its namespaced id.</summary>
    public readonly struct ModTextOwner
    {
        public readonly ModTextKind Kind;
        public readonly string Id;
        /// <summary>Number of levels of a relic, each one can have a description.</summary>
        public readonly int LevelCount;

        public ModTextOwner(ModTextKind kind, string id, int levelCount = 0)
        {
            Kind = kind;
            Id = id;
            LevelCount = levelCount;
        }

        /// <summary>"my_mod:the_orb" becomes "THE_ORB"</summary>
        public string LocalKey => Id.Substring(Id.IndexOf(ProjectileIdRegistry.Separator) + 1).ToUpperInvariant();

        /// <summary>Namespace of the id with its separator, ex: "MY_MOD:"</summary>
        public string KeyNamespace => Id.Substring(0, Id.IndexOf(ProjectileIdRegistry.Separator) + 1).ToUpperInvariant();
    }

    /// <summary>
    /// String tables of a mod, linked to its ModData. Same tables as the game, filled by the modder with the local ids as keys
    /// (ex: THE_ORB_NAME for the weapon my_mod:the_orb): the export adds the namespace and writes a
    /// <see cref="ModLocalizationFile"/>. Only used in the editor, it is never loaded by the game.
    /// </summary>
    [CreateAssetMenu(fileName = "ModLocalizationData", menuName = "ScriptableObjects/ModLocalizationData")]
    public class ModLocalizationData : ScriptableObject
    {
#if UNITY_EDITOR
        private static readonly string[] DefaultLanguages = { "en", "fr", "de" };

        private readonly struct TextKey
        {
            public readonly string Table;
            public readonly string Key;
            public readonly bool IsRequired;

            public TextKey(string table, string key, bool isRequired)
            {
                Table = table;
                Key = key;
                IsRequired = isRequired;
            }
        }

        [InfoBox("The keys are created by the \"Create the missing localization entries\" button of the ModData. They have no namespace, it is added by the export.\n\nWeapons: id in upper case + _NAME, _DESC and _DESC_MIN (short description, optional). Ex: THE_ORB_NAME")]
        [SerializeField] private StringTableCollection _weapons;
        [InfoBox("Relics: id + _NAME, then _LEVEL_0, _LEVEL_1... (a level without text uses the one of the previous level) and _LEVEL_0_MIN (short description, optional).")]
        [SerializeField] private StringTableCollection _relics;
        [InfoBox("Glossary: WEAPON_ and RELIC_ + id (details, optional), ENTITY_ + id + _NAME and _DESC for the enemies. Ex: ENTITY_GHOST_NAME")]
        [SerializeField] private StringTableCollection _glossary;
        [InfoBox("Names of the stats of the mod: their id. Ex: RESONANCE")]
        [SerializeField] private StringTableCollection _stats;
        [InfoBox("Explanations of the stats of the mod, shown next to the descriptions using them: their id.")]
        [SerializeField] private StringTableCollection _explanations;

        /// <summary>Creates the missing tables in <paramref name="folder"/>, empty.</summary>
        public void CreateMissingTables(string folder, string modName)
        {
            _weapons = GetOrCreateTable(_weapons, folder, $"{modName} {ModLocalization.WeaponsTable}");
            _relics = GetOrCreateTable(_relics, folder, $"{modName} {ModLocalization.RelicsTable}");
            _glossary = GetOrCreateTable(_glossary, folder, $"{modName} {ModLocalization.GlossaryTable}");
            _stats = GetOrCreateTable(_stats, folder, $"{modName} {ModLocalization.StatsTable}");
            _explanations = GetOrCreateTable(_explanations, folder, $"{modName} {ModLocalization.ExplanationsTable}");
            UnityEditor.EditorUtility.SetDirty(this);
        }

        private StringTableCollection GetTable(string tableName)
        {
            return tableName switch
            {
                ModLocalization.WeaponsTable => _weapons,
                ModLocalization.RelicsTable => _relics,
                ModLocalization.GlossaryTable => _glossary,
                ModLocalization.StatsTable => _stats,
                ModLocalization.ExplanationsTable => _explanations,
                _ => null
            };
        }

        /// <summary>Adds to <paramref name="keys"/> the ones of <paramref name="owner"/>, without namespace.</summary>
        private static void AddKeys(ModTextOwner owner, List<TextKey> keys)
        {
            var key = owner.LocalKey;

            switch (owner.Kind)
            {
                case ModTextKind.Weapon:
                {
                    keys.Add(new TextKey(ModLocalization.WeaponsTable, key + ModLocalization.NameSuffix, true));
                    keys.Add(new TextKey(ModLocalization.WeaponsTable, key + ModLocalization.DescriptionSuffix, true));
                    keys.Add(new TextKey(ModLocalization.WeaponsTable, key + ModLocalization.MinifiedDescriptionSuffix, false));
                    keys.Add(new TextKey(ModLocalization.GlossaryTable, ModLocalization.WeaponGlossaryPrefix + key, false));
                    break;
                }
                case ModTextKind.Relic:
                {
                    keys.Add(new TextKey(ModLocalization.RelicsTable, key + ModLocalization.NameSuffix, true));

                    for (var i = 0; i < owner.LevelCount; i++)
                    {
                        // The other levels can keep the text of the first one
                        keys.Add(new TextKey(ModLocalization.RelicsTable, key + ModLocalization.LevelSuffix + i, i == 0));
                        keys.Add(new TextKey(ModLocalization.RelicsTable, key + ModLocalization.LevelSuffix + i + ModLocalization.MinifiedSuffix, false));
                    }

                    keys.Add(new TextKey(ModLocalization.GlossaryTable, ModLocalization.RelicGlossaryPrefix + key, false));
                    break;
                }
                case ModTextKind.Enemy:
                {
                    keys.Add(new TextKey(ModLocalization.GlossaryTable, ModLocalization.EntityGlossaryPrefix + key + ModLocalization.NameSuffix, true));
                    keys.Add(new TextKey(ModLocalization.GlossaryTable, ModLocalization.EntityGlossaryPrefix + key + ModLocalization.DescriptionSuffix, false));
                    break;
                }
                case ModTextKind.Stat:
                {
                    keys.Add(new TextKey(ModLocalization.StatsTable, key, true));
                    keys.Add(new TextKey(ModLocalization.ExplanationsTable, key, true));
                    break;
                }
            }
        }

        private static StringTableCollection GetOrCreateTable(StringTableCollection current, string folder, string tableName)
        {
            if (current)
            {
                return current;
            }

            var existing = LocalizationEditorSettings.GetStringTableCollection(tableName);

            if (existing)
            {
                return existing;
            }

            // Unity fails to create the first table of a project without Addressables settings
            UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.GetSettings(true);

            // Only their identifiers are used: a mod project does not need locale assets
            var locales = new List<Locale>();

            foreach (var language in DefaultLanguages)
            {
                locales.Add(Locale.CreateLocale(new LocaleIdentifier(language)));
            }

            var collection = LocalizationEditorSettings.CreateStringTableCollection(tableName, folder, locales);

            foreach (var locale in locales)
            {
                DestroyImmediate(locale);
            }

            return collection;
        }

        /// <summary>Adds the keys of the elements which are not in the tables yet, returns how many were added.</summary>
        public int AddMissingKeys(IReadOnlyList<ModTextOwner> owners)
        {
            var count = 0;
            var keys = new List<TextKey>();

            foreach (var owner in owners)
            {
                AddKeys(owner, keys);
            }

            foreach (var key in keys)
            {
                count += AddKey(GetTable(key.Table), key.Key);
            }

            return count;
        }

        private static int AddKey(StringTableCollection collection, string key)
        {
            if (!collection || collection.SharedData.Contains(key))
            {
                return 0;
            }

            collection.SharedData.AddKey(key);
            UnityEditor.EditorUtility.SetDirty(collection.SharedData);

            return 1;
        }

        /// <summary>Content of the tables with the namespace of the mod in the keys, ready to be written in the mod folder.</summary>
        public ModLocalizationFile BuildFile(IReadOnlyList<ModTextOwner> owners)
        {
            var file = new ModLocalizationFile();

            AddTables(file, _weapons, ModLocalization.WeaponsTable, owners);
            AddTables(file, _relics, ModLocalization.RelicsTable, owners);
            AddTables(file, _glossary, ModLocalization.GlossaryTable, owners);
            AddTables(file, _stats, ModLocalization.StatsTable, owners);
            AddTables(file, _explanations, ModLocalization.ExplanationsTable, owners);

            return file;
        }

        private static void AddTables(ModLocalizationFile file, StringTableCollection collection, string tableName,
            IReadOnlyList<ModTextOwner> owners)
        {
            if (!collection)
            {
                return;
            }

            foreach (var stringTable in collection.StringTables)
            {
                var table = new ModLocalizationFile.Table { Name = tableName, Language = stringTable.LocaleIdentifier.Code };

                foreach (var sharedEntry in collection.SharedData.Entries)
                {
                    var entry = ToFileEntry(stringTable, sharedEntry.Key);

                    if (entry != null)
                    {
                        entry.Key = AddNamespace(entry.Key, owners);
                        table.Entries.Add(entry);
                    }
                }

                if (table.Entries.Count > 0)
                {
                    file.Tables.Add(table);
                }
            }
        }

        private static readonly string[] GlossaryPrefixes =
        {
            ModLocalization.WeaponGlossaryPrefix, ModLocalization.RelicGlossaryPrefix, ModLocalization.EntityGlossaryPrefix
        };

        /// <summary>
        /// "THE_ORB_NAME" becomes "MY_MOD:THE_ORB_NAME", with the namespace of the element it belongs to (the longest matching
        /// id), or the one of the first element. A key already holding a namespace is kept.
        /// </summary>
        private static string AddNamespace(string key, IReadOnlyList<ModTextOwner> owners)
        {
            if (ModLocalization.IsModKey(key) || owners.Count == 0)
            {
                return key;
            }

            var ownerKey = key;

            foreach (var glossaryPrefix in GlossaryPrefixes)
            {
                if (key.StartsWith(glossaryPrefix, System.StringComparison.Ordinal))
                {
                    ownerKey = key.Substring(glossaryPrefix.Length);

                    break;
                }
            }

            var prefix = owners[0].KeyNamespace;
            var length = 0;

            foreach (var owner in owners)
            {
                var localKey = owner.LocalKey;
                var isMatch = ownerKey == localKey || ownerKey.StartsWith(localKey + "_", System.StringComparison.Ordinal);

                if (isMatch && localKey.Length > length)
                {
                    length = localKey.Length;
                    prefix = owner.KeyNamespace;
                }
            }

            return prefix + key;
        }

        /// <summary>Lists the names and descriptions of the elements without text in the default language.</summary>
        public void FindMissingTexts(IReadOnlyList<ModTextOwner> owners, List<string> missingKeys)
        {
            var keys = new List<TextKey>();

            foreach (var owner in owners)
            {
                AddKeys(owner, keys);
            }

            foreach (var key in keys)
            {
                var collection = GetTable(key.Table);

                if (key.IsRequired && (!collection || ToFileEntry(GetTable(collection, ModLocalization.DefaultLanguage), key.Key) == null))
                {
                    missingKeys.Add($"{key.Key} ({key.Table})");
                }
            }
        }

        /// <summary>Entry of a key without namespace: in the given language, else in English, else in any language.</summary>
        internal ModLocalizationFile.Entry FindEntry(string tableName, string localKey, string language)
        {
            var collection = GetTable(tableName);

            if (!collection)
            {
                return null;
            }

            var entry = ToFileEntry(GetTable(collection, language), localKey)
                        ?? ToFileEntry(GetTable(collection, ModLocalization.DefaultLanguage), localKey);

            if (entry != null)
            {
                return entry;
            }

            foreach (var table in collection.StringTables)
            {
                entry = ToFileEntry(table, localKey);

                if (entry != null)
                {
                    return entry;
                }
            }

            return null;
        }

        private static StringTable GetTable(StringTableCollection collection, string language)
        {
            return collection.GetTable(new LocaleIdentifier(language)) as StringTable;
        }

        /// <summary>Null when the key has no text in the table.</summary>
        private static ModLocalizationFile.Entry ToFileEntry(StringTable table, string key)
        {
            var entry = table ? table.GetEntry(key) : null;

            if (entry == null || string.IsNullOrWhiteSpace(entry.Value))
            {
                return null;
            }

            return new ModLocalizationFile.Entry { Key = key, Text = entry.Value, IsSmart = entry.IsSmart };
        }
#endif
    }
}
