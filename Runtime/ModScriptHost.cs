using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Attaches the scripts of a mod to a prefab. A bundle cannot reference a script compiled at runtime,
    /// so the prefab only stores type names and the components are added when it is instantiated.
    /// The export creates it for the mod scripts put on the prefabs, with their serialized values.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ModScriptHost : MonoBehaviour
    {
        [Serializable]
        public class BakedScript
        {
            public string TypeName;
            public bool Enabled;
            public byte[] Data;
        }

        // How a reference of the data is written
        private const byte NullReference = 0;
        private const byte ObjectReference = 1;
        private const byte ScriptReference = 2;

        [SerializeField, Tooltip("Full names (namespace included) of MonoBehaviour classes of the mod, added with their default values")]
        private List<string> _scriptTypeNames = new();

        // Filled by the export
        [SerializeField, HideInInspector] private List<BakedScript> _bakedScripts = new();
        [SerializeField, HideInInspector] private List<Object> _references = new();
        // Serialized to be known by the copies: their scripts are already there
        [SerializeField, HideInInspector] private bool _isPrefabBuilt;

        /// <summary>
        /// Set by the game. Must only return types of the loaded mod, otherwise a prefab could add any component.
        /// </summary>
        public static Func<string, Type> TypeResolver;

        private readonly List<MonoBehaviour> _addedScripts = new();
        private bool _isBuilt;

        private void Awake()
        {
            Build();
        }

        /// <summary>
        /// Adds the scripts now, without waiting for the GameObject to be awoken: on an inactive one, they are never awoken either.
        /// </summary>
        public void Build()
        {
            if (_isBuilt)
            {
                return;
            }

            // The scripts may reference each other from one GameObject to another: their hosts are built together
            var hosts = new List<ModScriptHost> { this };

            for (var i = 0; i < hosts.Count; i++)
            {
                foreach (var reference in hosts[i]._references)
                {
                    if (reference is ModScriptHost host && !host._isBuilt && !hosts.Contains(host))
                    {
                        hosts.Add(host);
                    }
                }
            }

            var deactivated = new List<GameObject>();

            // A script added to an active GameObject is awoken immediately, before its values are restored
            foreach (var host in hosts)
            {
                host._isBuilt = true;

                // The scripts of a copy are already there, this one is awoken before them
                if (host.gameObject.activeSelf && !host._isPrefabBuilt)
                {
                    deactivated.Add(host.gameObject);
                    host.gameObject.SetActive(false);
                }
            }

            try
            {
                foreach (var host in hosts)
                {
                    host.AddScripts();
                }

                foreach (var host in hosts)
                {
                    host.RestoreValues();
                }
            }
            finally
            {
                for (var i = deactivated.Count - 1; i >= 0; i--)
                {
                    deactivated[i].SetActive(true);
                }
            }
        }

        /// <summary>
        /// Adds the scripts to an inactive object which is then used as a prefab: Unity copies them with the instances, except the
        /// values of the classes declared by the mod, restored when the instance is awoken.
        /// </summary>
        public void BuildPrefab()
        {
            Build();
            _isPrefabBuilt = true;
        }

        /// <summary>The baked scripts come first, so their index in <see cref="_addedScripts"/> is the one in the data.</summary>
        private void AddScripts()
        {
            foreach (var script in _bakedScripts)
            {
                _addedScripts.Add(AddScript(script.TypeName));
            }

            foreach (var typeName in _scriptTypeNames)
            {
                _addedScripts.Add(AddScript(typeName));
            }
        }

        private MonoBehaviour AddScript(string typeName)
        {
            var type = TypeResolver?.Invoke(typeName);

            if (type == null || type.IsAbstract || !typeof(MonoBehaviour).IsAssignableFrom(type))
            {
                Debug.LogWarning($"[ModScriptHost] No mod MonoBehaviour named '{typeName}' for {name}.", this);

                return null;
            }

            // A RequireComponent of a previous script may have added it already
            foreach (var component in gameObject.GetComponents(type))
            {
                if (component.GetType() == type && component is MonoBehaviour behaviour && !IsClaimed(behaviour))
                {
                    return behaviour;
                }
            }

            return (MonoBehaviour)gameObject.AddComponent(type);
        }

        private bool IsClaimed(MonoBehaviour behaviour)
        {
            foreach (var host in GetComponents<ModScriptHost>())
            {
                if (host._addedScripts.Contains(behaviour))
                {
                    return true;
                }
            }

            return false;
        }

        private void RestoreValues()
        {
            for (var i = 0; i < _bakedScripts.Count; i++)
            {
                var script = _addedScripts[i];

                if (!script)
                {
                    continue;
                }

                ModValueSerializer.Read(script, _bakedScripts[i].Data, ReadReference, TypeResolver, _isPrefabBuilt);

                if (!_isPrefabBuilt)
                {
                    script.enabled = _bakedScripts[i].Enabled;
                }
            }
        }

        private Object ReadReference(BinaryReader reader)
        {
            return ReadReference(reader, _references);
        }

        /// <summary>Reads a reference written by WriteReference, an index of <paramref name="references"/>.</summary>
        public static Object ReadReference(BinaryReader reader, List<Object> references)
        {
            var kind = reader.ReadByte();

            if (kind == NullReference)
            {
                return null;
            }

            var reference = references[reader.ReadInt32()];

            if (kind == ObjectReference)
            {
                return reference;
            }

            var scriptIndex = reader.ReadInt32();

            return reference is ModScriptHost host && scriptIndex < host._addedScripts.Count ? host._addedScripts[scriptIndex] : null;
        }

#if UNITY_EDITOR
        /// <summary>Stores the scripts replaced by this host. Used by the export.</summary>
        public void SetBakedScripts(List<BakedScript> scripts, List<Object> references)
        {
            _scriptTypeNames.Clear();
            _bakedScripts = scripts;
            _references = references;
        }

        /// <summary>Writes a reference as <see cref="ReadReference"/> expects it, adding it to the references if needed.</summary>
        public static void WriteReference(BinaryWriter writer, List<Object> references, Object value, ModScriptHost scriptHost = null,
            int scriptIndex = 0)
        {
            var target = scriptHost ? scriptHost : value;

            if (!target)
            {
                writer.Write(NullReference);

                return;
            }

            var index = references.IndexOf(target);

            if (index < 0)
            {
                index = references.Count;
                references.Add(target);
            }

            writer.Write(scriptHost ? ScriptReference : ObjectReference);
            writer.Write(index);

            if (scriptHost)
            {
                writer.Write(scriptIndex);
            }
        }
#endif
    }
}
