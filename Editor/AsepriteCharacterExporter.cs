#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Editor utility that exports a character from Aseprite files into sprite sheets using the Aseprite command line.
/// Files are named "&lt;character&gt;-&lt;action&gt;[-&lt;part&gt;&lt;direction&gt;]", the sheets go in an "export" folder next to them.
/// The REF layer is never exported.
/// - Arms (files with a HANDLE_L_END and/or HANDLE_R_END layer, whatever their name): one sheet per end layer and one for
///   the PLACEHOLDER, "fireman-attack-daggerl1" gives "attack-handl1-end.png" and "attack-handl1-placeholder.png",
///   a file with both hands gives "attack-handl1-end.png", "attack-handr1-end.png" and "attack-weapon1-placeholder.png".
/// - Body (the other files): one sheet per visible layer, named with its order from the bottom and its name, the handles included:
///   "fireman-idle-body1" gives "idle-body1-00-cape.png", "idle-body1-01-body.png", "idle-body1-02-handle_l_start.png"...
/// - Legs (files with a "legs" part): one sheet with the visible layers, "fireman-idle-legs1" gives "idle-legs1.png".
/// All PNGs get the TextureImportPresetApplier settings, in Multiple mode sliced 64x64.
/// </summary>
public static class AsepriteCharacterExporter
{
    private const string AsepritePathKey = "AsepriteCharacterExporter.AsepritePath";
    private const string DefaultAsepritePath = @"C:\Program Files (x86)\Steam\steamapps\common\Aseprite\Aseprite.exe";
    private const int CellSize = 64;
    private const string PlaceholderLayer = "PLACEHOLDER";
    private const string ReferenceLayer = "REF";
    private const string HandleLeftStartLayer = "HANDLE_L_START";
    private const string HandleRightStartLayer = "HANDLE_R_START";
    private const string HandleLeftEndLayer = "HANDLE_L_END";
    private const string HandleRightEndLayer = "HANDLE_R_END";
    private const string ExportFolder = "export";
    private const string BodyPart = "body";
    private const string LegsPart = "legs";

    // -------------------------------------------------------------------------
    // Menu items
    // -------------------------------------------------------------------------

    [MenuItem("Assets/Aseprite/Set Aseprite Executable Path")]
    private static void SetAsepritePath()
    {
        var current = EditorPrefs.GetString(AsepritePathKey, DefaultAsepritePath);
        var selected = EditorUtility.OpenFilePanel("Select Aseprite executable", Path.GetDirectoryName(current), "exe");

        if (!string.IsNullOrEmpty(selected))
        {
            EditorPrefs.SetString(AsepritePathKey, selected);
        }
    }

    [MenuItem("Assets/Aseprite/Export Character Sprite Sheets", true)]
    private static bool ValidateExport()
    {
        foreach (var guid in Selection.assetGUIDs)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);

            if (IsAsepriteFile(path) || AssetDatabase.IsValidFolder(path))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Exports the selected Aseprite files and every Aseprite file found in the selected folders (recursively).
    /// </summary>
    [MenuItem("Assets/Aseprite/Export Character Sprite Sheets")]
    private static void ExportSelection()
    {
        var assetPaths = GetSelectedAsepriteFiles();

        if (assetPaths.Count == 0)
        {
            Debug.LogWarning("No Aseprite file found in the selection.");

            return;
        }

        try
        {
            for (var i = 0; i < assetPaths.Count; i++)
            {
                var assetPath = assetPaths[i];

                if (EditorUtility.DisplayCancelableProgressBar("Exporting Aseprite character...", assetPath, (float)i / assetPaths.Count))
                {
                    break;
                }

                ExportCharacter(assetPath);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.Refresh();
    }

    // -------------------------------------------------------------------------
    // Core logic
    // -------------------------------------------------------------------------

    /// <summary>
    /// Selected Aseprite files plus the ones inside the selected folders, without duplicates and sorted.
    /// </summary>
    private static List<string> GetSelectedAsepriteFiles()
    {
        var result = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var guid in Selection.assetGUIDs)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);

            if (IsAsepriteFile(path))
            {
                result.Add(path);
            }
            else if (AssetDatabase.IsValidFolder(path))
            {
                foreach (var file in Directory.GetFiles(path, "*.*", SearchOption.AllDirectories))
                {
                    if (IsAsepriteFile(file))
                    {
                        result.Add(file.Replace('\\', '/'));
                    }
                }
            }
        }

        return new List<string>(result);
    }

    private static bool IsAsepriteFile(string path)
    {
        return path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".ase", StringComparison.OrdinalIgnoreCase);
    }

    private static void ExportCharacter(string assetPath)
    {
        var asepriteExe = EditorPrefs.GetString(AsepritePathKey, DefaultAsepritePath);

        if (!File.Exists(asepriteExe))
        {
            Debug.LogError("Aseprite executable not found. Use 'Assets/Aseprite/Set Aseprite Executable Path'.");

            return;
        }

        var fullSource = Path.GetFullPath(assetPath);
        var directory = Path.GetDirectoryName(assetPath);
        var baseName = Path.GetFileNameWithoutExtension(assetPath);
        var layers = ListLayers(asepriteExe, fullSource);

        if (layers.Count == 0)
        {
            Debug.LogError($"No layers found in {assetPath}.");

            return;
        }

        var parts = baseName.Split('-');

        if (parts.Length < 2)
        {
            Debug.LogError($"Unexpected name '{baseName}', expected '<character>-<action>[-<part><direction>]'.");

            return;
        }

        var action = parts[1].ToLowerInvariant();

        // Everything after the action is the part, "light-1" is read as "light1"
        var part = parts.Length > 2 ? string.Join(string.Empty, parts, 2, parts.Length - 2).ToLowerInvariant() : string.Empty;
        var directionMatch = Regex.Match(part, @"(?<direction>\d+)$");
        var direction = directionMatch.Success ? directionMatch.Groups["direction"].Value : string.Empty;
        var outputDirectory = CreateOutputDirectory(directory, ExportFolder);
        var leftEndLayer = FindLayer(layers, HandleLeftEndLayer);
        var rightEndLayer = FindLayer(layers, HandleRightEndLayer);
        var exportedPaths = new List<string>();

        // The arms files are recognized by their layers, their names do not tell which hands they contain ("hammer1", "daggerl1")
        if (leftEndLayer != null || rightEndLayer != null)
        {
            ExportArms(asepriteExe, fullSource, layers, $"{outputDirectory}/{action}", direction, leftEndLayer, rightEndLayer, exportedPaths);
        }
        else if (part.StartsWith(LegsPart))
        {
            ExportSheet(asepriteExe, $"-b{GetIgnoredLayers(layers, ReferenceLayer, PlaceholderLayer, HandleLeftStartLayer, HandleRightStartLayer)} \"{fullSource}\"",
                $"{outputDirectory}/{action}-{LegsPart}{direction}.png", exportedPaths);
        }
        else
        {
            ExportBodyLayers(asepriteExe, fullSource, assetPath, layers, outputDirectory, $"{action}-{BodyPart}{direction}", exportedPaths);
        }

        foreach (var path in exportedPaths)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        foreach (var path in exportedPaths)
        {
            ApplyMultipleSlicedPreset(path);
        }
    }

    /// <summary>
    /// Exports one sheet per visible layer of a body file (except REF and PLACEHOLDER), named with its order from the bottom
    /// and its name: "idle-body1-03-poncho.png". The HANDLE_L_START / HANDLE_R_START layers are exported the same way, their order
    /// tells where the arms are drawn among the layers. The sheets of a previous export of the file are removed first.
    /// </summary>
    private static void ExportBodyLayers(string exe, string source, string assetPath, List<string> layers, string outputDirectory, string prefix,
        List<string> exportedPaths)
    {
        var exportedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sheets = new List<(string Layer, string Path)>();

        for (var order = 0; order < layers.Count; order++)
        {
            var layer = layers[order];

            if (string.Equals(layer, ReferenceLayer, StringComparison.OrdinalIgnoreCase) || string.Equals(layer, PlaceholderLayer, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Aseprite selects layers by name: two layers with the same name would be merged in one sheet
            if (!exportedNames.Add(layer))
            {
                Debug.LogError($"Two layers are named '{layer}' in {assetPath}: rename one of them, only the first one is exported (merged with the other).");

                continue;
            }

            sheets.Add((layer, $"{outputDirectory}/{prefix}-{order:00}-{SanitizeLayerName(layer)}.png"));
        }

        DeletePreviousBodySheets(outputDirectory, prefix, sheets);

        foreach (var (layer, path) in sheets)
        {
            ExportLayer(exe, source, layer, path, exportedPaths);
        }
    }

    /// <summary>
    /// Removes the sheets exported before for a body file: the layers ("idle-body1-03-poncho.png"), but also the sheets of the
    /// previous format ("idle-body1.png", "idle-handl1-start.png"), so that a renamed or moved layer leaves nothing behind.
    /// The sheets exported again are kept, so their references stay valid.
    /// </summary>
    private static void DeletePreviousBodySheets(string outputDirectory, string prefix, List<(string Layer, string Path)> sheets)
    {
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sheet in sheets)
        {
            kept.Add(Path.GetFileName(sheet.Path));
        }

        var separator = prefix.LastIndexOf('-');
        var action = prefix.Substring(0, separator);
        var direction = Regex.Match(prefix, @"\d+$").Value;
        var pattern = new Regex($@"^({Regex.Escape(prefix)}(-\d+-.+)?|{Regex.Escape(action)}-hand[lr]{direction}-start)\.png$", RegexOptions.IgnoreCase);

        foreach (var file in Directory.GetFiles(outputDirectory, "*.png"))
        {
            var fileName = Path.GetFileName(file);

            if (pattern.IsMatch(fileName) && !kept.Contains(fileName))
            {
                AssetDatabase.DeleteAsset(file.Replace('\\', '/'));
            }
        }
    }

    /// <summary>
    /// Layer name usable in a file name and as a renderer name: lower case, spaces and other symbols replaced by underscores.
    /// </summary>
    private static string SanitizeLayerName(string layer)
    {
        return Regex.Replace(layer.Trim().ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
    }

    /// <summary>
    /// Exports one end sheet per hand found in the file, and the weapon placeholder:
    /// named after the hand when the file has a single hand, "weapon" when it has both.
    /// </summary>
    private static void ExportArms(string exe, string source, List<string> layers, string outputName, string direction,
        string leftEndLayer, string rightEndLayer, List<string> exportedPaths)
    {
        ExportLayer(exe, source, leftEndLayer, $"{outputName}-handl{direction}-end.png", exportedPaths);
        ExportLayer(exe, source, rightEndLayer, $"{outputName}-handr{direction}-end.png", exportedPaths);

        string placeholderOwner;

        if (leftEndLayer != null && rightEndLayer != null)
        {
            placeholderOwner = "weapon";
        }
        else
        {
            placeholderOwner = leftEndLayer != null ? "handl" : "handr";
        }

        // Optional: hands without weapon have no placeholder
        ExportLayer(exe, source, FindLayer(layers, PlaceholderLayer), $"{outputName}-{placeholderOwner}{direction}-placeholder.png", exportedPaths);
    }

    /// <summary>
    /// Exports a single layer, nothing is done when the layer is missing.
    /// </summary>
    private static void ExportLayer(string exe, string source, string layer, string sheetPath, List<string> exportedPaths)
    {
        if (layer == null)
        {
            return;
        }

        ExportSheet(exe, $"-b --layer \"{layer}\" \"{source}\"", sheetPath, exportedPaths);
    }

    /// <summary>
    /// Builds the "--ignore-layer" arguments of the given layers present in the file.
    /// </summary>
    private static string GetIgnoredLayers(List<string> layers, params string[] layerNames)
    {
        var ignoredLayers = new StringBuilder();

        foreach (var layerName in layerNames)
        {
            var layer = FindLayer(layers, layerName);

            if (layer != null)
            {
                ignoredLayers.Append($" --ignore-layer \"{layer}\"");
            }
        }

        return ignoredLayers.ToString();
    }

    private static string CreateOutputDirectory(string sourceDirectory, string folderName)
    {
        var outputDirectory = $"{sourceDirectory}/{folderName}".Replace('\\', '/');

        Directory.CreateDirectory(outputDirectory);

        return outputDirectory;
    }

    private static void ExportSheet(string exe, string arguments, string sheetPath, List<string> exportedPaths)
    {
        RunAseprite(exe, $"{arguments} --sheet \"{Path.GetFullPath(sheetPath)}\" --sheet-type horizontal");
        exportedPaths.Add(sheetPath);
    }

    /// <summary>
    /// Returns the layer as named in the file (the case is ignored), or null when missing.
    /// </summary>
    private static string FindLayer(List<string> layers, string layerName)
    {
        foreach (var layer in layers)
        {
            if (string.Equals(layer, layerName, StringComparison.OrdinalIgnoreCase))
            {
                return layer;
            }
        }

        return null;
    }

    private static List<string> ListLayers(string exe, string source)
    {
        var output = RunAseprite(exe, $"-b --list-layers \"{source}\"");
        var result = new List<string>();

        foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            result.Add(line.Trim());
        }

        return result;
    }

    private static string RunAseprite(string exe, string arguments)
    {
        var startInfo = new ProcessStartInfo(exe, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(startInfo);

        if (process == null)
        {
            return string.Empty;
        }

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();

        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            Debug.LogError($"Aseprite failed ({arguments}): {error}");
        }

        return output;
    }

    /// <summary>
    /// Applies the shared preset in Multiple mode, then slices the texture in 64x64 cells.
    /// </summary>
    private static void ApplyMultipleSlicedPreset(string path)
    {
        TextureImportPresetApplier.ApplyPreset(path, SpriteImportMode.Multiple);

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (!importer)
        {
            return;
        }

        // The size of the PNG itself: the imported texture can still be the one of a previous export, or be scaled (NPOT)
        importer.GetSourceTextureWidthAndHeight(out var width, out var height);

        var factory = new SpriteDataProviderFactories();

        factory.Init();

        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);

        provider.InitSpriteEditorDataProvider();

        var name = Path.GetFileNameWithoutExtension(path);
        var columns = width / CellSize;
        var rows = height / CellSize;
        var rects = new List<SpriteRect>();
        var index = 0;

        // Slice from the top-left corner, row by row.
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                rects.Add(new SpriteRect
                {
                    name = $"{name}_{index++}",
                    spriteID = GUID.Generate(),
                    rect = new Rect(column * CellSize, height - (row + 1) * CellSize, CellSize, CellSize),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                });
            }
        }

        provider.SetSpriteRects(rects.ToArray());
        provider.Apply();

        importer.SaveAndReimport();

        CheckSlicing(path, rects.Count);
    }

    /// <summary>
    /// Logs an error when the imported sprites are not the expected grid of cells (a shifted layer in game otherwise).
    /// </summary>
    private static void CheckSlicing(string path, int expectedCount)
    {
        var count = 0;

        foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
        {
            if (asset is not Sprite sprite)
            {
                continue;
            }

            count++;

            if (!Mathf.Approximately(sprite.rect.width, CellSize) || !Mathf.Approximately(sprite.rect.height, CellSize))
            {
                Debug.LogError($"'{path}' is not sliced in {CellSize}x{CellSize} cells ('{sprite.name}' is {sprite.rect.size}), export it again.");

                return;
            }
        }

        if (count != expectedCount)
        {
            Debug.LogError($"'{path}' has {count} sprite(s) instead of {expectedCount}, export it again.");
        }
    }
}
#endif

