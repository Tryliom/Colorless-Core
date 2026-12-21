using System;
using System.IO;

namespace ColorlessOdyssey
{
    /// <summary>Layout of an exported mod, shared by the mod export and the game loading.</summary>
    public static class ModPaths
    {
        public const string BundleFileName = "mod.bundle";
        public const string ScriptsFolderName = "Scripts";
        /// <summary>Name, description and version of the mod, read by the mods menu without loading the bundle.</summary>
        public const string ManifestFileName = "mod.json";
        /// <summary>Square icon of the mod, shown in the mods menu and used as the Workshop preview.</summary>
        public const string IconFileName = "icon.png";
        /// <summary>Texts of the mod (<see cref="ModLocalizationFile"/>), missing when it has none.</summary>
        public const string LocalizationFileName = "localization.json";
        /// <summary>Steam app of the game, owner of the Workshop.</summary>
        public const uint WorkshopAppId = 2898850;

        /// <summary>
        /// Persistent data folder of the game. Built explicitly because Application.persistentDataPath differs in a mod project.
        /// </summary>
        public static string GameDataFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "LocalLow", "Tryliom", "Colorless Odyssey");

        /// <summary>Folder of the mod being tested, in the persistent data of the game.</summary>
        public static string TestModFolder => Path.Combine(GameDataFolder, "TestMod");

        /// <summary>Folder of the mods installed by hand (one sub folder per mod), in the persistent data of the game.</summary>
        public static string LocalModsFolder => Path.Combine(GameDataFolder, "Mods");
    }
}
