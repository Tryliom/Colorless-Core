using System;
using System.Collections.Generic;
using System.Reflection;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Common part of the id registries: finds the classes of the mods declaring ids (ModdedWeaponId, ModdedRelicId...), with a
    /// single scan of the assemblies.
    /// </summary>
    public static class IdRegistries
    {
        private const string ModTypePrefix = "Modded";
        private const string ModTypeSuffix = "Id";

        private static readonly HashSet<Assembly> IgnoredAssemblies = new();
        private static Dictionary<string, List<Type>> _modTypes;

        /// <summary>
        /// Initializes every registry again. To call once the scripts of the mods are loaded: their ids get their namespace, and
        /// are listed with the ones of the game.
        /// </summary>
        /// <param name="ignoredAssemblies">Scripts of the mods no longer loaded, as an assembly cannot be unloaded</param>
        public static void Refresh(IEnumerable<Assembly> ignoredAssemblies = null)
        {
            _modTypes = null;
            IgnoredAssemblies.Clear();

            if (ignoredAssemblies != null)
            {
                IgnoredAssemblies.UnionWith(ignoredAssemblies);
            }

            WeaponIdRegistry.Initialize();
            RayIdRegistry.Initialize();
            ProjectileIdRegistry.Initialize();
            AoeIdRegistry.Initialize();
            EnemyIdRegistry.Initialize();
            RelicIdRegistry.Initialize();
            StatIdRegistry.Initialize();
        }

        /// <summary>Classes of the mods named <paramref name="typeName"/>, whatever their namespace.</summary>
        internal static IReadOnlyList<Type> FindModTypes(string typeName)
        {
            _modTypes ??= ScanAssemblies();

            return _modTypes.TryGetValue(typeName, out var types) ? types : Type.EmptyTypes;
        }

        private static Dictionary<string, List<Type>> ScanAssemblies()
        {
            var modTypes = new Dictionary<string, List<Type>>();

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (IgnoredAssemblies.Contains(assembly))
                {
                    continue;
                }

                Type[] types;

                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    types = exception.Types;
                }

                foreach (var type in types)
                {
                    if (type == null || !type.IsClass || !type.Name.StartsWith(ModTypePrefix, StringComparison.Ordinal)
                        || !type.Name.EndsWith(ModTypeSuffix, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!modTypes.TryGetValue(type.Name, out var sameName))
                    {
                        sameName = new List<Type>();
                        modTypes.Add(type.Name, sameName);
                    }

                    sameName.Add(type);
                }
            }

            return modTypes;
        }
    }
}
