using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Texts of an exported mod (<see cref="ModPaths.LocalizationFileName"/>). The string tables of the mod project cannot be
    /// loaded by the game (they need Addressables), so the export writes their content as plain data.
    /// </summary>
    [Serializable]
    public class ModLocalizationFile
    {
        [Serializable]
        public class Entry
        {
            public string Key;
            public string Text;
            public bool IsSmart;
        }

        /// <summary>Texts of one table in one language.</summary>
        [Serializable]
        public class Table
        {
            public string Name;
            /// <summary>Code of the language, ex: en</summary>
            public string Language;
            public List<Entry> Entries = new();
        }

        public List<Table> Tables = new();

        /// <summary>Reads the texts of the mod of <paramref name="modFolder"/>, null when they are missing or invalid.</summary>
        public static ModLocalizationFile Read(string modFolder)
        {
            var path = Path.Combine(modFolder, ModPaths.LocalizationFileName);

            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<ModLocalizationFile>(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ModLocalization] {path} is invalid: {exception.Message}");

                return null;
            }
        }

        public void Write(string modFolder)
        {
            File.WriteAllText(Path.Combine(modFolder, ModPaths.LocalizationFileName), JsonUtility.ToJson(this, true));
        }
    }
}
