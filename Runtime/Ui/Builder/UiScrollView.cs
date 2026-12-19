using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Vertical scroll view used by windows and sections when their elements overflow.
/// Referenced in <see cref="InterfaceData"/>, styled like the settings menu scroll views.
/// </summary>
public class UiScrollView : MonoBehaviour
{
    [SerializeField] private ScrollRect _scrollRect;

    public ScrollRect ScrollRect => _scrollRect;
    public RectTransform Content => _scrollRect.content;

    /// <summary>
    /// Replaces the scrolled content by <paramref name="content"/> (moved into the viewport, layout group kept).
    /// </summary>
    public void SetContent(RectTransform content)
    {
        var previous = _scrollRect.content;

        content.SetParent(_scrollRect.viewport, false);
        ConfigureContent(content);
        _scrollRect.content = content;

        if (previous && previous != content)
        {
            if (Application.isPlaying)
            {
                Destroy(previous.gameObject);
            }
            else
            {
                DestroyImmediate(previous.gameObject);
            }
        }

        ScrollToTop();
    }

    public void ScrollToTop()
    {
        _scrollRect.verticalNormalizedPosition = 1f;
    }

    /// <summary>
    /// The first layout of a window measures the content before its elements are sized: the scroll rect believes it
    /// overflows and shrinks the viewport for the scrollbar. It hides the scrollbar later but keeps the viewport shrunk until
    /// another layout, so the elements suddenly get wider at the next change (e.g. a toggle). The layout is redone then.
    /// </summary>
    private void LateUpdate()
    {
        var scrollbar = _scrollRect.verticalScrollbar;
        var viewport = _scrollRect.viewport;

        if (_scrollRect.verticalScrollbarVisibility != ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport
            || !scrollbar || scrollbar.gameObject.activeSelf || !viewport || viewport.sizeDelta.x >= 0f)
        {
            return;
        }

        LayoutRebuilder.MarkLayoutForRebuild((RectTransform) _scrollRect.transform);
    }

    /// <summary>
    /// Anchors the content at the top of the viewport and makes it grow with its preferred height.
    /// </summary>
    public static void ConfigureContent(RectTransform content)
    {
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, content.sizeDelta.y);

        var fitter = content.GetComponent<ContentSizeFitter>();

        if (!fitter)
        {
            fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        }

        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }
}
