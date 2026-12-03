using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a theme name as a popup of the themes of <see cref="InterfaceData"/> defining a prefab for the field.
/// Window: default theme (empty), None and the themes with a window frame.
/// Section background: None (empty), the default theme and the themes with a window frame.
/// Section and element: inherited (empty) and the themes defining a prefab, hidden when there is none.
/// </summary>
[CustomPropertyDrawer(typeof(UiThemeAttribute))]
public class UiThemeDrawer : PropertyDrawer
{
    private const string InheritOption = "Inherited";
    private const string MissingSuffix = " (missing)";

    // Options cached until the theme names change, to avoid allocations while drawing
    private readonly List<string> _names = new ();
    private readonly List<string> _values = new ();
    private readonly List<string> _labels = new ();
    private readonly Dictionary<string, string> _parentPaths = new ();
    private GUIContent[] _options = Array.Empty<GUIContent>();

    private UiThemeTarget Target => ((UiThemeAttribute) attribute).Target;

    private bool IsAlwaysVisible => Target is UiThemeTarget.Window or UiThemeTarget.SectionBackground;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        UpdateNames(property);

        // Negative height removes the spacing of the hidden field
        return IsHidden(property) ? -EditorGUIUtility.standardVerticalSpacing : EditorGUIUtility.singleLineHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var data = InterfaceData.Asset;

        UpdateNames(property);

        if (!data || IsHidden(property))
        {
            return;
        }

        var current = property.stringValue;

        UpdateOptions(data, current);

        var index = Mathf.Max(0, _values.IndexOf(current ?? string.Empty));

        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.BeginChangeCheck();

        var newIndex = EditorGUI.Popup(position, label, index, _options);

        if (EditorGUI.EndChangeCheck())
        {
            property.stringValue = _values[newIndex];
        }

        EditorGUI.EndProperty();
    }

    private bool IsHidden(SerializedProperty property)
    {
        return !IsAlwaysVisible && _names.Count == 0 && string.IsNullOrEmpty(property.stringValue);
    }

    private void UpdateNames(SerializedProperty property)
    {
        var data = InterfaceData.Asset;

        if (!data)
        {
            _names.Clear();

            return;
        }

        var target = Target;

        data.GetThemeNames(target, target == UiThemeTarget.Element ? GetElementType(property, data) : null, _names);
    }

    /// <summary>
    /// Type of the default prefab of the element definition holding the field.
    /// </summary>
    private Type GetElementType(SerializedProperty property, InterfaceData data)
    {
        var path = property.propertyPath;

        if (!_parentPaths.TryGetValue(path, out var parentPath))
        {
            var separator = path.LastIndexOf('.');

            parentPath = separator > 0 ? path.Substring(0, separator) : string.Empty;
            _parentPaths.Add(path, parentPath);
        }

        var parent = string.IsNullOrEmpty(parentPath) ? null : property.serializedObject.FindProperty(parentPath);

        if (parent == null || parent.propertyType != SerializedPropertyType.ManagedReference)
        {
            return null;
        }

        var prefab = parent.managedReferenceValue is UiElementDefinition definition ? definition.GetPrefab(data) : null;

        return prefab ? prefab.GetType() : null;
    }

    /// <summary>
    /// Values and labels of the popup: the fixed options of the target, the theme names, then the current value when missing.
    /// </summary>
    private void UpdateOptions(InterfaceData data, string current)
    {
        var expectedCount = GetFixedCount() + _names.Count;
        var changed = _values.Count < expectedCount || _values.Count > expectedCount + 1;

        for (var i = 0; !changed && i < _names.Count; i++)
        {
            changed = _values[GetFixedCount() + i] != _names[i];
        }

        var isMissing = !string.IsNullOrEmpty(current) && !_values.Contains(current);
        var hasMissing = _values.Count == expectedCount + 1;

        // Rebuilt only when the themes change, or when the missing value is not the displayed one
        if (!changed && !isMissing && (!hasMissing || _values[expectedCount] == current))
        {
            return;
        }

        _values.Clear();
        _labels.Clear();

        switch (Target)
        {
            case UiThemeTarget.Window:
                Add(string.Empty, data.DefaultThemeName);
                Add(UiTheme.NoneName, UiTheme.NoneName);
                break;
            case UiThemeTarget.SectionBackground:
                Add(string.Empty, UiTheme.NoneName);
                Add(data.DefaultThemeName, data.DefaultThemeName);
                break;
            default:
                Add(string.Empty, InheritOption);
                break;
        }

        foreach (var name in _names)
        {
            Add(name, name);
        }

        if (!string.IsNullOrEmpty(current) && !_values.Contains(current))
        {
            Add(current, current + MissingSuffix);
        }

        _options = new GUIContent[_labels.Count];

        for (var i = 0; i < _labels.Count; i++)
        {
            _options[i] = new GUIContent(_labels[i]);
        }
    }

    private int GetFixedCount()
    {
        return IsAlwaysVisible ? 2 : 1;
    }

    private void Add(string value, string label)
    {
        _values.Add(value);
        _labels.Add(label);
    }
}
