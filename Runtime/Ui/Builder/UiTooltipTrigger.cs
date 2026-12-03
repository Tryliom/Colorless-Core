using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Displays the tooltip of <see cref="Provider"/> when hovering a label: the label text as title and a description.
/// Added on the label of a <see cref="UiElement"/> by <see cref="UiElement.SetTooltip"/>.
/// </summary>
public class UiTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    // Space between the element and the tooltip, in canvas pixels
    private const float Gap = 8f;

    private static readonly Vector3[] Corners = new Vector3[4];

    /// <summary>
    /// Returns the tooltip to display, or null when there is none (set by the game at startup).
    /// Must return a real null (not a destroyed object) when the tooltip is unavailable.
    /// </summary>
    public static Func<IUiTooltip> Provider;

    private TMP_Text _title;
    private UiText _description;
    private bool _isDisplayed;

    public void Setup(TMP_Text title, UiText description)
    {
        _title = title;
        _description = description;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        var tooltip = Provider?.Invoke();

        if (tooltip == null || _description == null || _description.IsEmpty)
        {
            return;
        }

        tooltip.Display(_title ? _title.text : string.Empty, _description.Resolve());
        PlaceNear(tooltip.RectTransform);
        _isDisplayed = true;
    }

    /// <summary>
    /// Places <paramref name="tooltip"/> horizontally centered on the element, above it when there is enough room
    /// on screen, below otherwise, and kept inside the screen.
    /// </summary>
    private void PlaceNear(RectTransform tooltip)
    {
        var element = GetComponentInParent<UiElement>();
        var anchor = element ? (RectTransform) element.transform : (RectTransform) transform;
        var anchorRect = GetScreenRect(anchor);

        LayoutRebuilder.ForceRebuildLayoutImmediate(tooltip);

        var tooltipRect = GetScreenRect(tooltip);
        var canvas = anchor.GetComponentInParent<Canvas>();
        var gap = Gap * (canvas ? canvas.rootCanvas.scaleFactor : 1f);
        var halfSize = tooltipRect.size / 2f;
        var center = new Vector2(anchorRect.center.x, anchorRect.yMax + gap + halfSize.y);

        if (center.y + halfSize.y > Screen.height)
        {
            center.y = anchorRect.yMin - gap - halfSize.y;
        }

        center.x = Mathf.Clamp(center.x, halfSize.x, Mathf.Max(halfSize.x, Screen.width - halfSize.x));
        center.y = Mathf.Clamp(center.y, halfSize.y, Mathf.Max(halfSize.y, Screen.height - halfSize.y));

        // Moved by the difference between the wanted and the current center, whatever the pivot of the tooltip
        var tooltipCanvas = tooltip.GetComponentInParent<Canvas>();
        var camera = GetEventCamera(tooltipCanvas);
        var plane = tooltip.parent ? (RectTransform) tooltip.parent : tooltip;

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(plane, center, camera, out var wanted) &&
            RectTransformUtility.ScreenPointToWorldPointInRectangle(plane, tooltipRect.center, camera, out var current))
        {
            tooltip.position += wanted - current;
        }
    }

    private static Rect GetScreenRect(RectTransform rectTransform)
    {
        var camera = GetEventCamera(rectTransform.GetComponentInParent<Canvas>());

        rectTransform.GetWorldCorners(Corners);

        var min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static Camera GetEventCamera(Canvas canvas)
    {
        if (!canvas)
        {
            return null;
        }

        var root = canvas.rootCanvas;

        return root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Close();
    }

    private void OnDisable()
    {
        Close();
    }

    private void Close()
    {
        if (!_isDisplayed)
        {
            return;
        }

        _isDisplayed = false;

        var tooltip = Provider?.Invoke();

        if (tooltip != null)
        {
            tooltip.Close();
        }
    }
}
