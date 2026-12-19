using System;
using System.IO;
using UnityEngine;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Description of an exported mod (<see cref="ModPaths.ManifestFileName"/>), written by the export and read by the mods
    /// menu of the game without loading the bundle.
    /// </summary>
    [Serializable]
    public class ModManifest
    {
        public string Name;
        public string Description;
        public string Version;
        /// <summary>Id of the Workshop item, 0 when the mod is not published.</summary>
        public ulong WorkshopId;

        /// <summary>Reads the manifest of <paramref name="modFolder"/>, null when it is missing or invalid.</summary>
        public static ModManifest Read(string modFolder)
        {
            var path = Path.Combine(modFolder, ModPaths.ManifestFileName);

            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<ModManifest>(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ModManifest] {path} is invalid: {exception.Message}");

                return null;
            }
        }

        public void Write(string modFolder)
        {
            File.WriteAllText(Path.Combine(modFolder, ModPaths.ManifestFileName), JsonUtility.ToJson(this, true));
        }
    }
}
