using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Links a mod project to the Steam app of the game, for the Workshop publication: installs Steamworks.NET with the
    /// Package Manager when it is missing, and writes the steam_appid.txt of the game at the root of the project.
    /// Nothing is done in the game project, which has its own Steam setup.
    /// </summary>
    [InitializeOnLoad]
    public static class ModSteamworksSetup
    {
        private const string PackageName = "com.rlabrecque.steamworks.net";
        private const string PackageUrl = "https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net";
        private const string GameMarkerFile = "Assets/Scripts/Core/Projectile.cs";
        private const string AppIdFileName = "steam_appid.txt";
        private const string ManifestPath = "Packages/manifest.json";
        // Only one install request per editor session, so a failing install (no git...) does not loop
        private const string RequestedKey = "ModSteamworksSetup.Requested";

        static ModSteamworksSetup()
        {
            EditorApplication.delayCall += Run;
        }

        [MenuItem("Tools/Colorless Odyssey/Install Steamworks.NET")]
        private static void InstallFromMenu()
        {
            SessionState.SetBool(RequestedKey, false);
            Run();
        }

        private static void Run()
        {
            var projectRoot = Directory.GetParent(Application.dataPath)!.FullName;

            if (File.Exists(Path.Combine(projectRoot, GameMarkerFile)))
            {
                return;
            }

            WriteAppId(projectRoot);

            if (IsSteamworksInstalled(projectRoot) || SessionState.GetBool(RequestedKey, false))
            {
                return;
            }

            SessionState.SetBool(RequestedKey, true);
            Debug.Log($"[ModSteamworks] Installing Steamworks.NET ({PackageUrl}) to publish mods on the Steam Workshop. " +
                      "Git must be installed.");
            Client.Add(PackageUrl);
        }

        private static bool IsSteamworksInstalled(string projectRoot)
        {
            var manifest = Path.Combine(projectRoot, ManifestPath);

            return File.Exists(manifest) && File.ReadAllText(manifest).Contains(PackageName);
        }

        /// <summary>Steam starts for the app of this file when the editor initializes it.</summary>
        private static void WriteAppId(string projectRoot)
        {
            var path = Path.Combine(projectRoot, AppIdFileName);
            var appId = ModPaths.WorkshopAppId.ToString();

            try
            {
                if (!File.Exists(path) || File.ReadAllText(path).Trim() != appId)
                {
                    File.WriteAllText(path, appId);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ModSteamworks] {path} cannot be written: {exception.Message}");
            }
        }
    }
}
