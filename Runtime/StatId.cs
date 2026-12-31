using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ColorlessOdyssey
{
    /// <summary>
    /// String identifier of a stat added by a mod (the ones of the game are in StatName). Declared with a local id, the registry turns it into
    /// "namespace_in_snake_case:local_id" at startup, so mods can't collide with the base game.
    /// A default (empty) id is equal to <see cref="StatIds.None"/>.
    /// </summary>
    [Serializable]
    public struct StatId : IEquatable<StatId>
    {
        [SerializeField] private string _value;

        public string Value => string.IsNullOrEmpty(_value) ? StatIds.None._value : _value;

        public StatId(string value)
        {
            _value = value;
        }

        public bool IsNone => this == StatIds.None;

        public bool Equals(StatId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is StatId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;

        public static bool operator ==(StatId a, StatId b) => a.Value == b.Value;
        public static bool operator !=(StatId a, StatId b) => a.Value != b.Value;
    }

    public static class StatIdExtensions
    {
        /// <summary>
        /// "my_mod:resonance" becomes "My Mod - Resonance".
        /// </summary>
        public static string ToDisplayName(this StatId id) => ProjectileIdRegistry.ToDisplayName(id.Value);

        /// <summary>
        /// "my_mod:resonance" becomes "MY_MOD:RESONANCE": its localization key, and its name between braces in the descriptions.
        /// </summary>
        /// <param name="id">Id of the stat</param>
        /// <param name="prefix">Start of the key, placed after the namespace of a mod: "MY_MOD:STAT_RESONANCE"</param>
        public static string ToLocalizeKey(this StatId id, string prefix = "")
        {
            var value = id.Value;
            var localIndex = value.IndexOf(ProjectileIdRegistry.Separator) + 1;
            var key = prefix + value.Substring(localIndex).ToUpperInvariant();

            return localIndex == 0 || ProjectileIdRegistry.IsBaseGameId(value) ? key : value.Substring(0, localIndex).ToUpperInvariant() + key;
        }
    }

    /// <summary>
    /// The stats of the game are not listed here but in StatName: only the ones of the mods have an id, declared in their
    /// own ModdedStatId class.
    /// </summary>
    public static class StatIds
    {
        public static StatId None = new("none");
    }

    /// <summary>
    /// Discovers every Stat id declared in <see cref="StatIds"/> and in any type named
    /// <c>ModdedStatId</c> (whatever its namespace), and rewrites them as "namespace:id".
    /// </summary>
    public static class StatIdRegistry
    {
        private const string ModTypeName = "ModdedStatId";

        private static List<Entry> _entries;
        private static HashSet<string> _ids;

        public readonly struct Entry
        {
            public readonly StatId Id;
            public readonly bool IsModded;

            public Entry(StatId id, bool isModded)
            {
                Id = id;
                IsModded = isModded;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Initialize()
        {
            _entries = new List<Entry>();
            _ids = new HashSet<string>();

            Collect(typeof(StatIds), false);

            foreach (var type in IdRegistries.FindModTypes(ModTypeName))
            {
                Collect(type, true);
            }
        }

        public static IReadOnlyList<Entry> GetAll()
        {
            if (_entries == null)
            {
                Initialize();
            }

            return _entries;
        }

        /// <summary>True when the id is declared by the game or a mod.</summary>
        public static bool Exists(StatId id)
        {
            if (_ids == null)
            {
                Initialize();
            }

            return id.Value != null && _ids.Contains(id.Value);
        }

        private static void Collect(Type type, bool isModded)
        {
            var prefix = ProjectileIdRegistry.NamespaceToSnakeCase(type.Namespace) + ProjectileIdRegistry.Separator;
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(StatId) && !f.IsInitOnly);

            foreach (var field in fields)
            {
                var id = (StatId)field.GetValue(null);

                // Already namespaced when initialization ran before (ex: domain reload disabled)
                if (!id.Value.StartsWith(prefix, StringComparison.Ordinal))
                {
                    id = new StatId(prefix + id.Value);
                    field.SetValue(null, id);
                }

                if (!_ids.Add(id.Value))
                {
                    Debug.LogWarning($"Stat id '{id.Value}' is declared twice, the duplicate '{type.FullName}.{field.Name}' is skipped.");
                    continue;
                }

                _entries.Add(new Entry(id, isModded));
            }
        }
    }
}
