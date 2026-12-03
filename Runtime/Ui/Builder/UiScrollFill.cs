using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// On the content of a scroll view: its min height is the height of the viewport, so that its layout group can align
/// the elements in the visible height (e.g. centered) while still scrolling when they overflow.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UiScrollFill : UIBehaviour, ILayoutElement
{
    private RectTransform _viewport;
    private float _viewportHeight;

    public float minWidth => -1f;
    public float preferredWidth => -1f;
    public float flexibleWidth => -1f;
    public float minHeight => _viewport ? _viewport.rect.height : -1f;
    public float preferredHeight => -1f;
    public float flexibleHeight => -1f;

    // Above the layout group of the content, which gives the other values
    public int layoutPriority => 2;

    public void Setup(RectTransform viewport)
    {
        _viewport = viewport;
        SetDirty();
    }

    public void CalculateLayoutInputHorizontal() {}

    public void CalculateLayoutInputVertical() {}

    private void Update()
    {
        // The viewport does not notify its children when it is resized
        var height = _viewport ? _viewport.rect.height : 0f;

        if (!Mathf.Approximately(height, _viewportHeight))
        {
            _viewportHeight = height;
            SetDirty();
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SetDirty();
    }

    private void SetDirty()
    {
        if (IsActive())
        {
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform) transform);
        }
    }
}
