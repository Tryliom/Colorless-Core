using System.Linq;
using System.Text.RegularExpressions;
using ColorlessOdyssey;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds "Copy as Description Variable" entries to the context menu of every property in the Inspector.
/// </summary>
[InitializeOnLoad]
public static class PropertyPathContextMenu
{
	private static readonly Regex ModStatEntry = new (@"^(.*)\.(?:keyData|valueData)\.Array\.data\[(\d+)\]", RegexOptions.Compiled);

	static PropertyPathContextMenu()
	{
		EditorApplication.contextualPropertyMenu -= OnPropertyContextMenu;
		EditorApplication.contextualPropertyMenu += OnPropertyContextMenu;
		MyInspector.Editor.MyInspectorExtensions.CollectionContextMenu -= OnCollectionContextMenu;
		MyInspector.Editor.MyInspectorExtensions.CollectionContextMenu += OnCollectionContextMenu;
	}

	private static void OnPropertyContextMenu(GenericMenu menu, SerializedProperty property)
	{
		if (!TryAddModStat(menu, property.serializedObject, property.propertyPath))
		{
			AddItems(menu, property.propertyPath);
		}
	}

	private static void OnCollectionContextMenu(GenericMenu menu, string path)
	{
		// Only the path is given: the object is one of the inspected ones
		foreach (var editor in ActiveEditorTracker.sharedTracker.activeEditors)
		{
			if (editor && TryAddModStat(menu, editor.serializedObject, path))
			{
				return;
			}
		}

		AddItems(menu, path);
	}

	/// <summary>
	/// A stat of a mod is written by its id in the descriptions: false when <paramref name="path"/> is not an entry of a
	/// dictionary of these stats.
	/// </summary>
	private static bool TryAddModStat(GenericMenu menu, SerializedObject serializedObject, string path)
	{
		var key = GetModStatKey(serializedObject, path);

		if (key == null)
		{
			return false;
		}

		menu.AddSeparator("");
		menu.AddItem(new GUIContent("Copy as Description Variable"), false, () => EditorGUIUtility.systemCopyBuffer = $"<{key}>");
		menu.AddItem(new GUIContent("Copy as Description Name and Icon"), false, () => EditorGUIUtility.systemCopyBuffer = $"{{{key}}}");

		return true;
	}

	/// <summary>Name in the descriptions of the stat of a mod whose key or value is at this path, null for any other property.</summary>
	public static string GetModStatKey(SerializedObject serializedObject, string path)
	{
		var match = ModStatEntry.Match(path);

		if (!match.Success)
		{
			return null;
		}

		var keys = serializedObject.FindProperty(match.Groups[1].Value + ".keyData");
		var index = int.Parse(match.Groups[2].Value);

		if (keys == null || index >= keys.arraySize || keys.GetArrayElementAtIndex(index).type != nameof(StatId))
		{
			return null;
		}

		var id = new StatId(keys.GetArrayElementAtIndex(index).FindPropertyRelative("_value").stringValue);

		return id.IsNone ? null : id.ToLocalizeKey();
	}

	/// <summary>
	/// Adds the "Copy as Description Variable" entries for the given property path.
	/// Used by custom list/dictionary drawers that build their own context menu.
	/// </summary>
	public static void AddItems(GenericMenu menu, string path)
	{
		menu.AddSeparator("");
		menu.AddItem(new GUIContent("Copy as Description Variable"), false, () =>
		{
			EditorGUIUtility.systemCopyBuffer = $"<{InspectorPathConverter.FromPropertyPath(path, false).Split('.').Last()}>";
		});
		menu.AddItem(new GUIContent("Copy as Description Variable Deep"), false, () =>
		{
			EditorGUIUtility.systemCopyBuffer = $"<{InspectorPathConverter.FromPropertyPath(path, false)}>";
		});
		menu.AddItem(new GUIContent("Copy as Description Variable With Index"), false, () =>
		{
			EditorGUIUtility.systemCopyBuffer = $"<{InspectorPathConverter.FromPropertyPath(path, true)}>";
		});
	}
}

/// <summary>
/// Converts a Unity SerializedProperty path into the dot-notation format expected by
/// StringUtility.InsertVariablesFromClass,
/// e.g. "_shootSettings.Array.data[0].Speed" -> "_shootSettings[0].Speed".
/// </summary>
public static class InspectorPathConverter
{
	private static readonly Regex ArrayData = new (@"\.Array\.data\[(\d+)\]", RegexOptions.Compiled);

	public static string FromPropertyPath(string propertyPath, bool includeArrayIndices)
	{
		return ArrayData.Replace(propertyPath, includeArrayIndices ? "[$1]" : string.Empty);
	}
}
