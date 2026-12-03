using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Placement of a child in a <see cref="UiFlowLayoutGroup"/>.
/// </summary>
public interface IUiFlowItem
{
    /// <summary>
    /// Alone on its line, using its full width.
    /// </summary>
    bool IsFullLine { get; }

    /// <summary>
    /// Takes the height of its line instead of its preferred height.
    /// </summary>
    bool FillsLineHeight { get; }
}

/// <summary>
/// Line separator, like the titles of MyInspector:
/// horizontal with an optional title above it (always takes a full line, also in a horizontal section),
/// or vertical (e.g. between the buttons of a horizontal section, or between the columns of a window).
/// </summary>
public class UiSeparatorElement : UiElement, IUiFlowItem
{
    private const float TitleHeight = 30f;
    private const float TitleSpacing = 4f;
    private const float LinePadding = 6f;

    [SerializeField] private Image _line;
    [SerializeField] private float _thickness = 2f;
    [SerializeField] private bool _vertical;

    private bool _hasFixedHeight;

    public Image Line => _line;
    public bool IsFullLine => !_vertical;
    public bool FillsLineHeight => _vertical;

    public UiSeparatorElement SetThickness(float thickness)
    {
        _thickness = Mathf.Max(1f, thickness);
        UpdateLayout();

        return this;
    }

    public UiSeparatorElement SetColor(Color color)
    {
        if (_line)
        {
            _line.color = color;
        }

        return this;
    }

    /// <summary>
    /// Vertical: the line is drawn along the height and the title is not displayed.
    /// </summary>
    public UiSeparatorElement SetVertical(bool vertical)
    {
        _vertical = vertical;
        UpdateLayout();

        return this;
    }

    protected override void OnLabelChanged()
    {
        UpdateLayout();
    }

    /// <summary>
    /// Horizontal: title at the top, line at the bottom (centered with a small padding without title).
    /// Vertical: line centered along the height, with a small padding on each side.
    /// </summary>
    private void UpdateLayout()
    {
        if (_vertical && _label && _label.gameObject != gameObject)
        {
            _label.gameObject.SetActive(false);
        }

        var hasTitle = !_vertical && _label && _label.gameObject.activeSelf;

        if (_line)
        {
            var lineRect = _line.rectTransform;

            if (_vertical)
            {
                lineRect.anchorMin = new Vector2(0.5f, 0f);
                lineRect.anchorMax = new Vector2(0.5f, 1f);
                lineRect.pivot = new Vector2(0.5f, 0.5f);
                lineRect.sizeDelta = new Vector2(_thickness, -LinePadding * 2f);
                lineRect.anchoredPosition = Vector2.zero;
            }
            else
            {
                lineRect.anchorMin = Vector2.zero;
                lineRect.anchorMax = new Vector2(1f, 0f);
                lineRect.pivot = new Vector2(0.5f, 0f);
                lineRect.sizeDelta = new Vector2(0f, _thickness);
                lineRect.anchoredPosition = new Vector2(0f, hasTitle ? 0f : LinePadding);
            }
        }

        if (hasTitle)
        {
            var titleRect = _label.rectTransform;

            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = Vector2.one;
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.sizeDelta = new Vector2(0f, TitleHeight);
            titleRect.anchoredPosition = Vector2.zero;
        }

        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        if (_vertical)
        {
            // The height is given by the line or the column holding it
            var width = _thickness + LinePadding * 2f;

            layoutElement.preferredWidth = width;
            layoutElement.minWidth = width;
            layoutElement.flexibleWidth = 0f;

            if (!_hasFixedHeight)
            {
                layoutElement.preferredHeight = -1f;
                layoutElement.minHeight = -1f;
            }

            return;
        }

        layoutElement.preferredWidth = -1f;
        layoutElement.minWidth = -1f;

        if (_hasFixedHeight)
        {
            return;
        }

        var height = hasTitle ? TitleHeight + TitleSpacing + _thickness : _thickness + LinePadding * 2f;

        layoutElement.preferredHeight = height;
        layoutElement.minHeight = height;
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        _hasFixedHeight = definition.Height > 0f;

        if (definition is UiSeparatorDefinition separatorDefinition)
        {
            _vertical = separatorDefinition.Vertical;
        }

        base.ApplyDefinition(definition);

        if (definition is UiSeparatorDefinition separator)
        {
            SetColor(separator.Color);
            SetThickness(separator.Thickness);
        }
    }
}
