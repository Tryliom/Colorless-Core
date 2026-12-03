using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Simple text element. With the auto height, its height follows the text (multi-line texts).
/// In a horizontal section, it can be alone on its line (e.g. a description followed by buttons).
/// </summary>
public class UiLabelElement : UiElement, IUiFlowItem
{
    private bool _isFullLine;
    private bool _hasDefaults;
    private bool _defaultAutoSize;
    private float _defaultFontSize;
    private float _defaultPreferredHeight;
    private float _defaultMinHeight;
    private TextWrappingModes _defaultWrapping;
    private bool _hasDefaultAlignment;
    private HorizontalAlignmentOptions _defaultAlignment;

    public bool IsFullLine => _isFullLine;
    public bool FillsLineHeight => false;

    public void SetText(UiText text)
    {
        SetLabel(text);
    }

    /// <summary>
    /// Horizontal section: alone on its line, using the full width.
    /// </summary>
    public UiLabelElement SetFullLine(bool fullLine)
    {
        _isFullLine = fullLine;

        return this;
    }

    /// <summary>
    /// Horizontal alignment of the text, <see cref="UiLabelAlignment.Prefab"/> restores the alignment of the prefab.
    /// </summary>
    public UiLabelElement SetAlignment(UiLabelAlignment alignment)
    {
        if (!_label)
        {
            return this;
        }

        if (!_hasDefaultAlignment)
        {
            _hasDefaultAlignment = true;
            _defaultAlignment = _label.horizontalAlignment;
        }

        _label.horizontalAlignment = alignment switch
        {
            UiLabelAlignment.Left => HorizontalAlignmentOptions.Left,
            UiLabelAlignment.Center => HorizontalAlignmentOptions.Center,
            UiLabelAlignment.Right => HorizontalAlignmentOptions.Right,
            UiLabelAlignment.Justified => HorizontalAlignmentOptions.Justified,
            _ => _defaultAlignment,
        };

        return this;
    }

    /// <summary>
    /// True: the height of the element fits its text (no font auto size). False: prefab height.
    /// </summary>
    public UiLabelElement SetAutoHeight(bool autoHeight)
    {
        if (!_label)
        {
            return this;
        }

        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        if (!_hasDefaults)
        {
            _hasDefaults = true;
            _defaultAutoSize = _label.enableAutoSizing;
            _defaultFontSize = _label.fontSize;
            _defaultPreferredHeight = layoutElement.preferredHeight;
            _defaultMinHeight = layoutElement.minHeight;
            _defaultWrapping = _label.textWrappingMode;
        }

        if (autoHeight)
        {
            // The text gives its preferred height to the layout, wrapped on several lines
            var fontSize = _label.enableAutoSizing ? _label.fontSizeMax : _label.fontSize;

            _label.enableAutoSizing = false;
            _label.fontSize = fontSize;
            _label.textWrappingMode = TextWrappingModes.Normal;
            layoutElement.preferredHeight = -1f;
            layoutElement.minHeight = -1f;
        }
        else
        {
            _label.enableAutoSizing = _defaultAutoSize;
            _label.fontSize = _defaultFontSize;
            _label.textWrappingMode = _defaultWrapping;
            layoutElement.preferredHeight = _defaultPreferredHeight;
            layoutElement.minHeight = _defaultMinHeight;
        }

        return this;
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);

        if (definition is UiLabelDefinition labelDefinition)
        {
            SetAutoHeight(labelDefinition.AutoHeight);
            SetAlignment(labelDefinition.Alignment);
            SetFullLine(labelDefinition.FullLine);

            if (labelDefinition.SpriteAsset && _label)
            {
                _label.spriteAsset = labelDefinition.SpriteAsset;
            }
        }
    }
}
