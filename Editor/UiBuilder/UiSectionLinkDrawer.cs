using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a section id as a popup listing the ids of the sections of the edited window ("None" = no link).
/// Falls back to a text field when the window cannot be found.
/// </summary>
[CustomPropertyDrawer(typeof(UiSectionLinkAttribute))]
public class UiSectionLinkDrawer : PropertyDrawer
{
    private const string NoneOption = "None";
    private const string MissingSuffix = " (missing)";

    // Options cached until the section ids change, to avoid allocations while drawing
    private readonly List<string> _ids = new ();
    private GUIContent[] _options = new GUIContent[0];
    private string _missingId;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var window = property.serializedObject.targetObject as UiWindow;

        if (!window || property.serializedObject.isEditingMultipleObjects)
        {
            EditorGUI.PropertyField(position, property, label);

            return;
        }

        var current = property.stringValue;

        UpdateOptions(window.Layout.Sections, current);

        var index = 0;

        if (!string.IsNullOrEmpty(current))
        {
            index = _ids.IndexOf(current) + 1;
        }

        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.BeginChangeCheck();

        var newIndex = EditorGUI.Popup(position, label, index, _options);

        if (EditorGUI.EndChangeCheck())
        {
            property.stringValue = newIndex <= 0 ? string.Empty : _ids[newIndex - 1];
        }

        EditorGUI.EndProperty();
    }

    private void UpdateOptions(List<UiSectionDefinition> sections, string current)
    {
        // A missing id (renamed or removed section) is kept and displayed as such
        var missing = string.IsNullOrEmpty(current) ? null : current;

        for (var i = 0; i < sections.Count; i++)
        {
            if (sections[i] != null && sections[i].Id == current)
            {
                missing = null;
                break;
            }
        }

        var count = missing != null ? 1 : 0;

        for (var i = 0; i < sections.Count; i++)
        {
            if (sections[i] != null && !string.IsNullOrEmpty(sections[i].Id))
            {
                count++;
            }
        }

        if (!IsUpToDate(sections, missing, count))
        {
            Rebuild(sections, missing);
        }
    }

    private bool IsUpToDate(List<UiSectionDefinition> sections, string missing, int count)
    {
        if (count != _ids.Count || missing != _missingId)
        {
            return false;
        }

        var index = 0;

        for (var i = 0; i < sections.Count; i++)
        {
            if (sections[i] == null || string.IsNullOrEmpty(sections[i].Id))
            {
                continue;
            }

            if (_ids[index] != sections[i].Id)
            {
                return false;
            }

            index++;
        }

        return true;
    }

    private void Rebuild(List<UiSectionDefinition> sections, string missing)
    {
        _ids.Clear();
        _missingId = missing;

        foreach (var section in sections)
        {
            if (section != null && !string.IsNullOrEmpty(section.Id))
            {
                _ids.Add(section.Id);
            }
        }

        if (missing != null)
        {
            _ids.Add(missing);
        }

        _options = new GUIContent[_ids.Count + 1];
        _options[0] = new GUIContent(NoneOption);

        for (var i = 0; i < _ids.Count; i++)
        {
            var isMissing = missing != null && i == _ids.Count - 1;

            _options[i + 1] = new GUIContent(isMissing ? _ids[i] + MissingSuffix : _ids[i]);
        }
    }
}
