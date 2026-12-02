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
/// Two kinds of files are supported, named "&lt;character&gt;-&lt;action&gt;-&lt;part&gt;&lt;direction&gt;":
/// - Body and legs (part "body" or "legs"): one sheet with every visible layer,
///   "fireman-idle-body1" gives "body/idle-body1.png".
/// - Hands (any other part, which is the attack type followed by "l" or "r"): one sheet per layer HANDLE_START,
///   HANDLE_END and PLACEHOLDER, "fireman-attack-daggerl1" gives "dagger/attack-handl1-start.png", "-end" and "-placeholder".
/// All PNGs get the TextureImportPresetApplier settings, in Multiple mode sliced 64x64.
/// </summary>
public static class AsepriteCharacterExporter
{
    private const string AsepritePathKey = "AsepriteCharacterExporter.AsepritePath";
    private const string DefaultAsepritePath = @"C:\Program Files (x86)\Steam\steamapps\common\Aseprite\Aseprite.exe";
    private const int CellSize = 64;
    private const string PlaceholderLayer = "PLACEHOLDER";
    private const string HandleStartLayer = "HANDLE_START";
    private const string HandleEndLayer = "HANDLE_END";
    private const string BodyFolder = "body";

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
            if (IsAsepriteFile(AssetDatabase.GUIDToAssetPath(guid)))
            {
                return true;
            }
        }

        return false;
    }

    [MenuItem("Assets/Aseprite/Export Character Sprite Sheets")]
    private static void ExportSelection()
    {
        var guids = Selection.assetGUIDs;

        try
        {
            for (var i = 0; i < guids.Length; i++)
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);

                if (!IsAsepriteFile(assetPath))
                {
                    continue;
                }

                EditorUtility.DisplayProgressBar("Exporting Aseprite character...", assetPath, (float)i / guids.Length);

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

        if (parts.Length < 3)
        {
            Debug.LogError($"Unexpected name '{baseName}', expected '<character>-<action>-<part><direction>'.");

            return;
        }

        var action = parts[1].ToLowerInvariant();
        var part = parts[2].ToLowerInvariant();
        var bodyMatch = Regex.Match(part, @"^(?<part>body|legs)(?<direction>\d*)$");
        var exportedPaths = new List<string>();

        if (bodyMatch.Success)
        {
            var outputDirectory = CreateOutputDirectory(directory, BodyFolder);
            var sheetPath = $"{outputDirectory}/{action}-{bodyMatch.Groups["part"].Value}{bodyMatch.Groups["direction"].Value}.png";

            // Hidden layers (references) are not exported by Aseprite, the hands layers are excluded in case there are some.
            var ignoredLayers = new StringBuilder();

            foreach (var layerName in new[] { PlaceholderLayer, HandleStartLayer, HandleEndLayer })
            {
                var layer = FindLayer(layers, layerName);

                if (layer != null)
                {
                    ignoredLayers.Append($" --ignore-layer \"{layer}\"");
                }
            }

            ExportSheet(asepriteExe, $"-b{ignoredLayers} \"{fullSource}\"", sheetPath, exportedPaths);
        }
        else
        {
            var handMatch = Regex.Match(part, @"^(?<type>.+?)(?<hand>[lr])(?<direction>\d*)$");

            if (!handMatch.Success)
            {
                Debug.LogError($"Unexpected part '{part}' in {assetPath}: expected 'body', 'legs' or '<attackType><l|r>'.");

                return;
            }

            var startLayer = FindLayer(layers, HandleStartLayer);
            var endLayer = FindLayer(layers, HandleEndLayer);

            if (startLayer == null || endLayer == null)
            {
                Debug.LogError($"Layers '{HandleStartLayer}' and '{HandleEndLayer}' are both required in {assetPath}, nothing was exported.");

                return;
            }

            var outputDirectory = CreateOutputDirectory(directory, handMatch.Groups["type"].Value);
            var outputName = $"{outputDirectory}/{action}-hand{handMatch.Groups["hand"].Value}{handMatch.Groups["direction"].Value}";

            ExportSheet(asepriteExe, $"-b --layer \"{startLayer}\" \"{fullSource}\"", $"{outputName}-start.png", exportedPaths);
            ExportSheet(asepriteExe, $"-b --layer \"{endLayer}\" \"{fullSource}\"", $"{outputName}-end.png", exportedPaths);

            // Optional: a hand without weapon has no placeholder.
            var placeholderLayer = FindLayer(layers, PlaceholderLayer);

            if (placeholderLayer != null)
            {
                ExportSheet(asepriteExe, $"-b --layer \"{placeholderLayer}\" \"{fullSource}\"", $"{outputName}-placeholder.png", exportedPaths);
            }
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

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        if (!texture)
        {
            return;
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (!importer)
        {
            return;
        }

        var factory = new SpriteDataProviderFactories();

        factory.Init();

        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);

        provider.InitSpriteEditorDataProvider();

        var name = Path.GetFileNameWithoutExtension(path);
        var columns = texture.width / CellSize;
        var rows = texture.height / CellSize;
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
                    rect = new Rect(column * CellSize, texture.height - (row + 1) * CellSize, CellSize, CellSize),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                });
            }
        }

        provider.SetSpriteRects(rects.ToArray());
        provider.Apply();

        importer.SaveAndReimport();
    }
}
#endif

