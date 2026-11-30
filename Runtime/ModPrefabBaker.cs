#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Temporarily replaces the mod scripts of the prefabs by a <see cref="ModScriptHost"/> during an export. The original
    /// files are saved first and restored by <see cref="Dispose"/>, or when the Editor restarts if it was interrupted.
    /// Editor only, but in the runtime assembly so the export code of the game can use it.
    /// </summary>
    public sealed class ModPrefabBaker : IDisposable
    {
        // Not in Temp, which is deleted when the Editor closes
        private const string BackupFolder = "Library/ModExportBackup";
        private const string BackupList = BackupFolder + "/paths.txt";

        private readonly Predicate<MonoBehaviour> _isModScript;
        private readonly HashSet<string> _typeNames;
        private readonly HashSet<string> _managedTypeNames;
        private readonly List<string> _errors;

        private ModPrefabBaker(Predicate<MonoBehaviour> isModScript, HashSet<string> typeNames, HashSet<string> managedTypeNames,
            List<string> errors)
        {
            _isModScript = isModScript;
            _typeNames = typeNames;
            _managedTypeNames = managedTypeNames;
            _errors = errors;
        }

        /// <summary>
        /// Returns null and fills the errors if a prefab cannot be converted, in which case nothing is modified.
        /// </summary>
        /// <param name="prefabPaths">Prefabs that have mod scripts.</param>
        /// <param name="isModScript">Whether a component is a script of the mod.</param>
        /// <param name="typeNames">Filled with the classes of the converted scripts.</param>
        /// <param name="managedTypeNames">Filled with the classes of their [SerializeReference] values, from the mod or not.</param>
        /// <param name="errors">Filled with what cannot be converted.</param>
        public static ModPrefabBaker Bake(IReadOnlyList<string> prefabPaths, Predicate<MonoBehaviour> isModScript,
            HashSet<string> typeNames, HashSet<string> managedTypeNames, List<string> errors)
        {
            var baker = new ModPrefabBaker(isModScript, typeNames, managedTypeNames, errors);
            var contents = new List<(string Path, GameObject Root)>();

            try
            {
                // Everything is converted in memory before saving, as saving a prefab changes the ones that nest it
                foreach (var path in prefabPaths)
                {
                    var root = PrefabUtility.LoadPrefabContents(path);

                    contents.Add((path, root));
                }

                foreach (var (path, root) in contents)
                {
                    baker.Convert(path, root);
                }

                if (errors.Count > 0)
                {
                    return null;
                }

                Backup(prefabPaths);

                try
                {
                    foreach (var (path, root) in contents)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path, out var isSaved);

                        if (!isSaved)
                        {
                            errors.Add($"{path} cannot be saved.");
                        }
                    }
                }
                catch
                {
                    Restore();

                    throw;
                }

                if (errors.Count == 0)
                {
                    return baker;
                }

                Restore();

                return null;
            }
            finally
            {
                foreach (var (_, root) in contents)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        public void Dispose()
        {
            Restore();
        }

        private void Convert(string path, GameObject root)
        {
            var scripts = new List<MonoBehaviour>();
            var hosts = new Dictionary<GameObject, ModScriptHost>();
            var locations = new Dictionary<Object, (ModScriptHost Host, int Index)>();
            var counts = new Dictionary<ModScriptHost, int>();

            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!_isModScript(behaviour))
                {
                    continue;
                }

                // A script inherited from a nested prefab or a variant base is converted in that prefab
                if (PrefabUtility.GetCorrespondingObjectFromSource(behaviour))
                {
                    if (HasOverrides(behaviour))
                    {
                        _errors.Add($"{path} overrides values of {behaviour.GetType().Name}, which comes from another prefab. " +
                                    "This is not supported: apply or revert the overrides.");
                    }

                    continue;
                }

                if (!hosts.TryGetValue(behaviour.gameObject, out var host))
                {
                    host = behaviour.gameObject.AddComponent<ModScriptHost>();
                    hosts.Add(behaviour.gameObject, host);
                    counts.Add(host, 0);
                }

                scripts.Add(behaviour);
                locations.Add(behaviour, (host, counts[host]++));
            }

            var bakedScripts = new Dictionary<ModScriptHost, List<ModScriptHost.BakedScript>>();
            var references = new Dictionary<ModScriptHost, List<Object>>();

            foreach (var host in hosts.Values)
            {
                bakedScripts.Add(host, new List<ModScriptHost.BakedScript>());
                references.Add(host, new List<Object>());
            }

            foreach (var script in scripts)
            {
                var host = locations[script].Host;
                var typeName = script.GetType().FullName;

                _typeNames.Add(typeName);
                bakedScripts[host].Add(new ModScriptHost.BakedScript
                {
                    TypeName = typeName,
                    Enabled = script.enabled,
                    Data = ModValueSerializer.Write(script, (writer, value) =>
                    {
                        if (value && value is MonoBehaviour behaviour && _isModScript(behaviour))
                        {
                            if (locations.TryGetValue(behaviour, out var location))
                            {
                                ModScriptHost.WriteReference(writer, references[host], value, location.Host, location.Index);

                                return;
                            }

                            _errors.Add($"{path}: {script.GetType().Name} references the {behaviour.GetType().Name} of another " +
                                        "prefab, this is not supported. Reference its GameObject and use GetComponent instead.");
                        }

                        ModScriptHost.WriteReference(writer, references[host], value);
                    }, type => _managedTypeNames.Add(type.FullName))
                });
            }

            foreach (var host in hosts.Values)
            {
                host.SetBakedScripts(bakedScripts[host], references[host]);
            }

            DestroyScripts(path, scripts);
        }

        private static bool HasOverrides(MonoBehaviour behaviour)
        {
            var property = new SerializedObject(behaviour).GetIterator();

            while (property.Next(true))
            {
                if (property.prefabOverride)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A script required by another one cannot be destroyed first.</summary>
        private void DestroyScripts(string path, List<MonoBehaviour> scripts)
        {
            var remaining = new List<MonoBehaviour>(scripts);
            var hasProgressed = true;

            while (remaining.Count > 0 && hasProgressed)
            {
                hasProgressed = false;

                for (var i = remaining.Count - 1; i >= 0; i--)
                {
                    if (IsRequired(remaining[i], remaining))
                    {
                        continue;
                    }

                    Object.DestroyImmediate(remaining[i]);
                    remaining.RemoveAt(i);
                    hasProgressed = true;
                }
            }

            if (remaining.Count > 0)
            {
                _errors.Add($"{path}: the scripts that require each other with RequireComponent cannot be converted.");
            }
        }

        private static bool IsRequired(MonoBehaviour script, List<MonoBehaviour> others)
        {
            var type = script.GetType();

            foreach (var other in others)
            {
                if (other == script || other.gameObject != script.gameObject)
                {
                    continue;
                }

                foreach (RequireComponent requirement in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                {
                    if (IsOfType(type, requirement.m_Type0) || IsOfType(type, requirement.m_Type1) || IsOfType(type, requirement.m_Type2))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsOfType(Type type, Type required)
        {
            return required != null && required.IsAssignableFrom(type);
        }

        private static void Backup(IReadOnlyList<string> paths)
        {
            Directory.CreateDirectory(BackupFolder);

            for (var i = 0; i < paths.Count; i++)
            {
                File.Copy(paths[i], $"{BackupFolder}/{i}.bak", true);
            }

            // Written last: the backup is only used once complete
            File.WriteAllLines(BackupList, paths);
        }

        private static void Restore()
        {
            if (!File.Exists(BackupList))
            {
                return;
            }

            var paths = File.ReadAllLines(BackupList);

            for (var i = 0; i < paths.Length; i++)
            {
                File.Copy($"{BackupFolder}/{i}.bak", paths[i], true);
                AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceUpdate);
            }

            Directory.Delete(BackupFolder, true);
        }

        /// <summary>Restores the prefabs of an export interrupted by a crash.</summary>
        [InitializeOnLoadMethod]
        private static void RestoreInterruptedExport()
        {
            if (!File.Exists(BackupList))
            {
                return;
            }

            EditorApplication.delayCall += () =>
            {
                Restore();
                Debug.LogWarning("[ModExport] The previous export was interrupted, the prefabs have been restored.");
            };
        }
    }
}
#endif
