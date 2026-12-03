using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Places the children side by side and wraps to the next line when the width is full.
/// Children with a preferred width keep it (e.g. square buttons); children without one use
/// <see cref="MinItemWidth"/> and share the remaining space of their line.
/// Children implementing <see cref="IUiFlowItem"/> can be alone on their line (e.g. horizontal separators)
/// or take the height of their line (e.g. vertical separators).
/// The lines without flexible child are aligned together as a block with <see cref="LayoutGroup.childAlignment"/>
/// (e.g. centered grid, the last line staying aligned with the columns).
/// </summary>
[AddComponentMenu("Layout/Ui Flow Layout Group")]
public class UiFlowLayoutGroup : LayoutGroup
{
    [SerializeField] private Vector2 _spacing = new (10f, 10f);
    [Tooltip("Width of the children without preferred width, before they expand to fill their line")]
    [SerializeField] private float _minItemWidth = 160f;
    [Tooltip("Maximum number of children per line before wrapping. 0 = unlimited")]
    [SerializeField, Min(0)] private int _maxItemsPerLine;
    [Tooltip("Honeycomb: odd lines are shifted by half an item and overlap the previous line by half its height")]
    [SerializeField] private bool _staggered;

    private float _blockWidth;

    public Vector2 Spacing
    {
        get => _spacing;
        set => SetProperty(ref _spacing, value);
    }

    public int MaxItemsPerLine
    {
        get => _maxItemsPerLine;
        set => SetProperty(ref _maxItemsPerLine, Mathf.Max(0, value));
    }

    public bool Staggered
    {
        get => _staggered;
        set => SetProperty(ref _staggered, value);
    }

    public float MinItemWidth
    {
        get => _minItemWidth;
        set => SetProperty(ref _minItemWidth, value);
    }

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();

        // The width is given by the parent: only the widest child is required
        var min = 0f;

        for (var i = 0; i < rectChildren.Count; i++)
        {
            min = Mathf.Max(min, GetItemWidth(rectChildren[i], out _));
        }

        min += padding.horizontal;
        SetLayoutInputForAxis(min, min, -1f, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        var height = Arrange(false);

        SetLayoutInputForAxis(height, height, -1f, 1);
    }

    public override void SetLayoutHorizontal()
    {
        Apply();
    }

    public override void SetLayoutVertical()
    {
        Apply();
    }

    private void Apply()
    {
        // First pass to know the width of the widest line, used to align all the lines as a block
        Arrange(false);
        Arrange(true);
    }

    /// <summary>
    /// Computes the lines and, when <paramref name="apply"/> is true, positions the children. Returns the total height.
    /// </summary>
    private float Arrange(bool apply)
    {
        var innerWidth = rectTransform.rect.width - padding.horizontal;
        var alignmentX = (int) childAlignment % 3 * 0.5f;
        var y = (float) padding.top;
        var start = 0;
        var count = rectChildren.Count;
        var blockWidth = _blockWidth;
        // Staggered: lines since the last full line child, and the half height still to add after the last staggered line
        var staggerIndex = 0;
        var pendingHalf = 0f;

        _blockWidth = 0f;

        while (start < count)
        {
            var lineWidth = 0f;
            var lineHeight = 0f;
            var flexibleCount = 0;
            var end = start;
            var startsFullLine = IsFullLine(rectChildren[start]);
            var shift = 0f;

            if (startsFullLine)
            {
                y += pendingHalf;
                pendingHalf = 0f;
                staggerIndex = 0;
            }
            else if (_staggered && staggerIndex % 2 == 1)
            {
                // Odd lines are shifted by half an item, the honeycomb continues in the gaps of the previous line
                shift = (GetItemWidth(rectChildren[start], out _) + _spacing.x) * 0.5f;
            }

            var availableWidth = innerWidth - shift;

            // Fill the line until the next child does not fit (a line always has at least one child)
            for (var i = start; i < count; i++)
            {
                var fullLine = IsFullLine(rectChildren[i]);

                // A full line child ends the current line
                if (fullLine && i > start)
                {
                    break;
                }

                var flexible = fullLine;
                var width = fullLine ? 0f : GetItemWidth(rectChildren[i], out flexible);
                var next = lineWidth + (i > start ? _spacing.x : 0f) + width;

                if (i > start && (next > availableWidth || _maxItemsPerLine > 0 && i - start >= _maxItemsPerLine))
                {
                    break;
                }

                lineWidth = next;
                lineHeight = Mathf.Max(lineHeight, LayoutUtility.GetPreferredHeight(rectChildren[i]));
                flexibleCount += flexible ? 1 : 0;
                end = i + 1;

                if (fullLine)
                {
                    break;
                }
            }

            if (flexibleCount == 0)
            {
                _blockWidth = Mathf.Max(_blockWidth, lineWidth + shift);
            }

            if (apply)
            {
                var remaining = Mathf.Max(0f, innerWidth - lineWidth);
                var extra = flexibleCount > 0 ? remaining / flexibleCount : 0f;
                var blockOffset = Mathf.Max(0f, innerWidth - Mathf.Max(blockWidth, lineWidth + shift)) * alignmentX;
                var x = padding.left + (flexibleCount > 0 ? 0f : blockOffset + shift);

                for (var i = start; i < end; i++)
                {
                    var child = rectChildren[i];
                    var fullLine = IsFullLine(child);
                    var width = fullLine ? innerWidth : GetItemWidth(child, out var flexible) + (flexible ? extra : 0f);
                    var height = FillsLineHeight(child) ? lineHeight : LayoutUtility.GetPreferredHeight(child);

                    SetChildAlongAxis(child, 0, x, width);
                    SetChildAlongAxis(child, 1, y + (lineHeight - height) * 0.5f, height);
                    x += width + _spacing.x;
                }
            }

            if (_staggered && !startsFullLine)
            {
                // The next line overlaps the bottom half of this one
                pendingHalf = (lineHeight + _spacing.y) * 0.5f;
                y += pendingHalf;
                staggerIndex++;
            }
            else
            {
                y += lineHeight + _spacing.y;
            }

            start = end;
        }

        y += pendingHalf;

        if (count > 0)
        {
            y -= _spacing.y;
        }

        return y + padding.bottom;
    }

    private static bool IsFullLine(RectTransform child)
    {
        return child.TryGetComponent<IUiFlowItem>(out var item) && item.IsFullLine;
    }

    private static bool FillsLineHeight(RectTransform child)
    {
        return child.TryGetComponent<IUiFlowItem>(out var item) && item.FillsLineHeight;
    }

    private float GetItemWidth(RectTransform child, out bool flexible)
    {
        // An element with a margin is measured itself, its margin is added
        var target = child;
        var margin = 0f;

        if (child.TryGetComponent<UiElementMargin>(out var marginParent) && marginParent.Element)
        {
            target = marginParent.Element.RectTransform;
            margin = marginParent.Horizontal;
        }

        var preferred = LayoutUtility.GetPreferredWidth(target);

        flexible = preferred <= 0f || LayoutUtility.GetFlexibleWidth(target) > 0f;

        return (preferred > 0f ? preferred : _minItemWidth) + margin;
    }
}
