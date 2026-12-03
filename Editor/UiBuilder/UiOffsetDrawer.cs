using MyInspector.Editor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a <see cref="UiOffset"/> on one line: left, right, top and bottom.
/// </summary>
[CustomPropertyDrawer(typeof(UiOffset))]
public class UiOffsetDrawer : PropertyDrawer
{
    private static readonly string[] FieldNames = { nameof(UiOffset.Left), nameof(UiOffset.Right), nameof(UiOffset.Top), nameof(UiOffset.Bottom) };

    private static readonly GUIContent[] FieldLabels =
    {
        new ("L", "Left"),
        new ("R", "Right"),
        new ("T", "Top"),
        new ("B", "Bottom"),
    };

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        var fieldsRect = EditorGUI.PrefixLabel(position, label);
        var indent = EditorGUI.indentLevel;
        var labelWidth = EditorGUIUtility.labelWidth;
        var count = FieldNames.Length;
        var width = (fieldsRect.width - InspectorStyle.OffsetFieldSpacing * (count - 1)) / count;

        EditorGUI.indentLevel = 0;
        EditorGUIUtility.labelWidth = InspectorStyle.OffsetFieldLabelWidth;

        for (var i = 0; i < count; i++)
        {
            var fieldRect = new Rect(fieldsRect.x + i * (width + InspectorStyle.OffsetFieldSpacing), fieldsRect.y, width, fieldsRect.height);

            EditorGUI.PropertyField(fieldRect, property.FindPropertyRelative(FieldNames[i]), FieldLabels[i]);
        }

        EditorGUIUtility.labelWidth = labelWidth;
        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }
}
