using MyInspector.Editor;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(Tag))]
public class TagEnumDrawer : PropertyDrawer
{
    private static GUIStyle _descriptionStyle;

    private static GUIStyle DescriptionStyle => _descriptionStyle ??= new GUIStyle(EditorStyles.miniLabel)
    {
        wordWrap = false,
        normal = { textColor = new Color(0.6f, 0.6f, 0.6f) }
    };

    private static bool TryGetTag(SerializedProperty property, out Tag tag)
    {
        tag = default;

        if (property.propertyType != SerializedPropertyType.Enum || property.hasMultipleDifferentValues)
        {
            return false;
        }

        var index = property.enumValueIndex;

        return index >= 0 && index < property.enumNames.Length && System.Enum.TryParse(property.enumNames[index], out tag);
    }

    // The data is missing from a mod project whose SDK is not up to date
    private static TagData TagData => RunData.Asset ? RunData.Asset.TagData : null;

    private static string GetDescription(SerializedProperty property)
    {
        return TagData && TryGetTag(property, out var tag) ? TagData.GetDescription(tag) : null;
    }

    private static string GetTooltip(SerializedProperty property)
    {
        return TagData && TryGetTag(property, out var tag) ? TagData.GetTooltip(tag) : null;
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        var height = EditorGUIUtility.singleLineHeight;

        if (!string.IsNullOrEmpty(GetDescription(property)))
        {
            height += EditorGUIUtility.standardVerticalSpacing + EditorGUIUtility.singleLineHeight;
        }

        return height;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var description = GetDescription(property);
        var content = new GUIContent(label);
        var tooltip = GetTooltip(property);

        if (!string.IsNullOrEmpty(tooltip))
        {
            content.tooltip = string.IsNullOrEmpty(content.tooltip) ? tooltip : $"{content.tooltip}\n{tooltip}";
        }

        var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);

        SearchablePopup.EnumField(line, property, content, typeof(Tag));

        if (string.IsNullOrEmpty(description)) return;

        line.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
        EditorGUI.LabelField(line, description, DescriptionStyle);
    }
}