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

        [InfoBox("Keys of a weapon: its id in upper case + _NAME, _DESC and _DESC_MIN (short description, optional). Ex: THE_ORB_NAME. The namespace of the mod is added by the export.")]
        [SerializeField] private StringTableCollection _weapons;
        [InfoBox("Details of the weapons in the glossary (optional). Ex: WEAPON_THE_ORB")]
        [SerializeField] private StringTableCollection _glossary;

        /// <summary>Creates the missing tables in <paramref name="folder"/>, empty.</summary>
        public void CreateMissingTables(string folder, string modName)
        {
            _weapons = GetOrCreateTable(_weapons, folder, $"{modName} {ModLocalization.WeaponsTable}");
            _glossary = GetOrCreateTable(_glossary, folder, $"{modName} {ModLocalization.GlossaryTable}");
            UnityEditor.EditorUtility.SetDirty(this);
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

        /// <summary>Adds the keys of the weapons which are not in the tables yet, returns how many were added.</summary>
        public int AddMissingKeys(IReadOnlyList<WeaponId> weapons)
        {
            var count = 0;

            foreach (var weapon in weapons)
            {
                var key = ModLocalization.ToLocalKey(weapon.ToLocalizeKey());

                count += AddKey(_weapons, key + ModLocalization.NameSuffix);
                count += AddKey(_weapons, key + ModLocalization.DescriptionSuffix);
                count += AddKey(_weapons, key + ModLocalization.MinifiedDescriptionSuffix);
                count += AddKey(_glossary, ModLocalization.WeaponGlossaryPrefix + key);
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
        public ModLocalizationFile BuildFile(IReadOnlyList<WeaponId> weapons)
        {
            var file = new ModLocalizationFile();

            AddTables(file, _weapons, ModLocalization.WeaponsTable, weapons);
            AddTables(file, _glossary, ModLocalization.GlossaryTable, weapons);

            return file;
        }

        private static void AddTables(ModLocalizationFile file, StringTableCollection collection, string tableName,
            IReadOnlyList<WeaponId> weapons)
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
                        entry.Key = AddNamespace(entry.Key, weapons);
                        table.Entries.Add(entry);
                    }
                }

                if (table.Entries.Count > 0)
                {
                    file.Tables.Add(table);
                }
            }
        }

        /// <summary>
        /// "THE_ORB_NAME" becomes "MY_MOD:THE_ORB_NAME", with the namespace of the weapon it belongs to (the longest matching
        /// id), or the one of the first weapon. A key already holding a namespace is kept.
        /// </summary>
        private static string AddNamespace(string key, IReadOnlyList<WeaponId> weapons)
        {
            if (ModLocalization.IsModKey(key) || weapons.Count == 0)
            {
                return key;
            }

            var weaponKey = key.StartsWith(ModLocalization.WeaponGlossaryPrefix, System.StringComparison.Ordinal)
                ? key.Substring(ModLocalization.WeaponGlossaryPrefix.Length)
                : key;
            var prefix = GetNamespace(weapons[0]);
            var length = 0;

            foreach (var weapon in weapons)
            {
                var localKey = ModLocalization.ToLocalKey(weapon.ToLocalizeKey());
                var isMatch = weaponKey == localKey || weaponKey.StartsWith(localKey + "_", System.StringComparison.Ordinal);

                if (isMatch && localKey.Length > length)
                {
                    length = localKey.Length;
                    prefix = GetNamespace(weapon);
                }
            }

            return prefix + key;
        }

        /// <summary>Namespace of the id with its separator, ex: "MY_MOD:"</summary>
        private static string GetNamespace(WeaponId weapon)
        {
            var id = weapon.Value;

            return id.Substring(0, id.IndexOf(ProjectileIdRegistry.Separator) + 1).ToUpperInvariant();
        }

        /// <summary>Lists the names and descriptions of the weapons without text in the default language.</summary>
        public void FindMissingTexts(IReadOnlyList<WeaponId> weapons, List<string> missingKeys)
        {
            foreach (var weapon in weapons)
            {
                var key = ModLocalization.ToLocalKey(weapon.ToLocalizeKey());

                AddIfMissing(key + ModLocalization.NameSuffix, missingKeys);
                AddIfMissing(key + ModLocalization.DescriptionSuffix, missingKeys);
            }
        }

        private void AddIfMissing(string key, List<string> missingKeys)
        {
            if (!_weapons || ToFileEntry(GetTable(_weapons, ModLocalization.DefaultLanguage), key) == null)
            {
                missingKeys.Add(key);
            }
        }

        /// <summary>Entry of a key without namespace: in the given language, else in English, else in any language.</summary>
        internal ModLocalizationFile.Entry FindEntry(string tableName, string localKey, string language)
        {
            var collection = tableName switch
            {
                ModLocalization.WeaponsTable => _weapons,
                ModLocalization.GlossaryTable => _glossary,
                _ => null
            };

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
