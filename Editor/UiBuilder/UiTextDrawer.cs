using MyInspector.Editor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a <see cref="UiText"/> on one line: a mode popup (Localized / Plain), then the entry selection button or the plain text field.
/// </summary>
[CustomPropertyDrawer(typeof(UiText))]
public class UiTextDrawer : PropertyDrawer
{
    private const float Spacing = 2f;
    private const float ModeWidth = 80f;

    private static readonly string[] Modes = { "Localized", "Plain" };

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        var useLocalization = property.FindPropertyRelative("UseLocalization");
        var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        var fieldRect = EditorGUI.PrefixLabel(line, label);
        var indent = EditorGUI.indentLevel;
        var modeRect = new Rect(fieldRect.x, fieldRect.y, ModeWidth, fieldRect.height);
        var plainRect = new Rect(modeRect.xMax + Spacing, fieldRect.y, fieldRect.width - ModeWidth - Spacing, fieldRect.height);

        EditorGUI.indentLevel = 0;

        var mode = EditorGUI.Popup(modeRect, useLocalization.boolValue ? 0 : 1, Modes);

        useLocalization.boolValue = mode == 0;

        if (useLocalization.boolValue)
        {
            // Only the entry selection button, on the same line (the details of the entry stay folded)
            var localized = property.FindPropertyRelative("Localized");
            var labelWidth = EditorGUIUtility.labelWidth;

            // The localized string drawer keeps the label width even without label: reduced so the button follows the mode
            EditorGUIUtility.labelWidth = InspectorStyle.CollapsedLabelWidth;
            localized.isExpanded = false;
            EditorGUI.PropertyField(plainRect, localized, GUIContent.none, false);
            EditorGUIUtility.labelWidth = labelWidth;
        }
        else
        {
            EditorGUI.PropertyField(plainRect, property.FindPropertyRelative("Plain"), GUIContent.none);
        }

        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }
}
