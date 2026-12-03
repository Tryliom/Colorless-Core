using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws an element id as a full width text field (placeholder "Id") with a copy button on the right.
/// </summary>
[CustomPropertyDrawer(typeof(UiElementIdAttribute))]
public class UiElementIdDrawer : PropertyDrawer
{
    private const float ButtonWidth = 20f;
    private const float IconSize = 14f;
    private const float Spacing = 2f;
    private const string Placeholder = "Id";

    private static readonly GUIContent FieldTooltipContent = new ();
    private static readonly GUIContent ButtonContent = new ();
    private static readonly Color HoverColor = new (1f, 1f, 1f, 0.1f);
    private static readonly Color DisabledColor = new (1f, 1f, 1f, 0.4f);

    private static Texture _copyIcon;
    private static GUIStyle _placeholderStyle;
    private static string _lastTooltip;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUIUtility.singleLineHeight;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        _copyIcon ??= EditorGUIUtility.IconContent("Clipboard").image;
        _placeholderStyle ??= new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(0.5f, 0.5f, 0.5f) } };

        EditorGUI.BeginProperty(position, label, property);

        var fieldRect = EditorGUI.IndentedRect(new Rect(position.x, position.y, position.width - ButtonWidth - Spacing, position.height));
        var buttonRect = new Rect(position.xMax - ButtonWidth, position.y, ButtonWidth, position.height);
        var indent = EditorGUI.indentLevel;
        var tooltip = label.tooltip;

        // The button explains the field, as the label column is not drawn
        if (_lastTooltip != tooltip)
        {
            _lastTooltip = tooltip;
            ButtonContent.tooltip = string.IsNullOrEmpty(tooltip) ? "Copy the id" : tooltip + "\n\nClick to copy the id.";
        }

        EditorGUI.indentLevel = 0;
        property.stringValue = EditorGUI.TextField(fieldRect, property.stringValue);

        // Placeholder and tooltip on the field (the label column is not drawn)
        if (string.IsNullOrEmpty(property.stringValue))
        {
            EditorGUI.LabelField(new Rect(fieldRect.x + 3f, fieldRect.y, fieldRect.width - 3f, fieldRect.height), Placeholder, _placeholderStyle);
        }

        FieldTooltipContent.tooltip = tooltip;
        GUI.Label(fieldRect, FieldTooltipContent);

        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(property.stringValue)))
        {
            if (GUI.Button(buttonRect, ButtonContent, GUIStyle.none))
            {
                EditorGUIUtility.systemCopyBuffer = property.stringValue;
            }

            // Icon drawn manually to be centered in the button
            if (Event.current.type == EventType.Repaint)
            {
                var iconRect = new Rect(buttonRect.center.x - IconSize * 0.5f, buttonRect.center.y - IconSize * 0.5f, IconSize, IconSize);

                if (buttonRect.Contains(Event.current.mousePosition) && GUI.enabled)
                {
                    EditorGUI.DrawRect(buttonRect, HoverColor);
                }

                GUI.DrawTexture(iconRect, _copyIcon, ScaleMode.ScaleToFit, true, 0f, GUI.enabled ? Color.white : DisabledColor, 0f, 0f);
            }
        }

        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }
}
