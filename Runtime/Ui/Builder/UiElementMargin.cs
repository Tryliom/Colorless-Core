using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Parent of an element with a margin. Transparent for the layout: it reports the min, preferred and flexible sizes
/// of the element increased by the margin, and places the element inside the margin.
/// Created by <see cref="UiElement.SetMargin"/>, ignored by the layout while the element is hidden.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UiElementMargin : LayoutGroup, IUiFlowItem, ILayoutIgnorer
{
    private UiElement _element;

    public UiElement Element => _element;
    public RectTransform RectTransform => (RectTransform) transform;
    public int Horizontal => padding.horizontal;
    public bool IsFullLine => _element is IUiFlowItem item && item.IsFullLine;
    public bool FillsLineHeight => _element is IUiFlowItem item && item.FillsLineHeight;

    // A hidden element does not leave an empty margin
    public bool ignoreLayout => !_element || !_element.gameObject.activeSelf;

    /// <summary>
    /// Inserts a margin parent at the place of <paramref name="element"/> in its layout.
    /// </summary>
    public static UiElementMargin Wrap(UiElement element)
    {
        var elementTransform = element.transform;
        var marginObject = new GameObject($"{element.name} Margin", typeof(RectTransform));
        var marginTransform = (RectTransform) marginObject.transform;

        marginTransform.SetParent(elementTransform.parent, false);
        marginTransform.SetSiblingIndex(elementTransform.GetSiblingIndex());
        elementTransform.SetParent(marginTransform, false);

        var margin = marginObject.AddComponent<UiElementMargin>();

        margin._element = element;

        return margin;
    }

    public void SetMargin(UiOffset margin)
    {
        padding = margin.ToRectOffset();
        SetDirty();
    }

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();

        var child = GetChild();

        if (!child)
        {
            SetLayoutInputForAxis(0f, 0f, 0f, 0);

            return;
        }

        SetLayoutInputForAxis(LayoutUtility.GetMinWidth(child) + padding.horizontal,
            LayoutUtility.GetPreferredWidth(child) + padding.horizontal, LayoutUtility.GetFlexibleWidth(child), 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        var child = GetChild();

        if (!child)
        {
            SetLayoutInputForAxis(0f, 0f, 0f, 1);

            return;
        }

        SetLayoutInputForAxis(LayoutUtility.GetMinHeight(child) + padding.vertical,
            LayoutUtility.GetPreferredHeight(child) + padding.vertical, LayoutUtility.GetFlexibleHeight(child), 1);
    }

    public override void SetLayoutHorizontal()
    {
        var child = GetChild();

        if (child)
        {
            SetChildAlongAxis(child, 0, padding.left, Mathf.Max(0f, rectTransform.rect.width - padding.horizontal));
        }
    }

    public override void SetLayoutVertical()
    {
        var child = GetChild();

        if (child)
        {
            SetChildAlongAxis(child, 1, padding.top, Mathf.Max(0f, rectTransform.rect.height - padding.vertical));
        }
    }

    private RectTransform GetChild()
    {
        return rectChildren.Count > 0 ? rectChildren[0] : null;
    }
}
