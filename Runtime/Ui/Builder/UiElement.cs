using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Base class of every modular element created by the UI builder (label, button, toggle, slider...).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public abstract class UiElement : MonoBehaviour
{
    [SerializeField] protected TextMeshProUGUI _label;

    private UiTextTarget _labelTarget;
    private UiElementMargin _margin;
    private bool _hasDefaultLabelMargin;
    private Vector4 _defaultLabelMargin;

    /// <summary>
    /// Identifier used by <see cref="UiWindow.Get{T}"/>. Can be empty.
    /// </summary>
    public string Id { get; private set; }

    public RectTransform RectTransform => (RectTransform) transform;

    /// <summary>
    /// Text of the label, null when the element has none (e.g. to change its sprite asset).
    /// </summary>
    public TextMeshProUGUI Label => _label;

    /// <summary>
    /// Object placed in the layout of the section: the margin parent when the element has a margin, else the element.
    /// </summary>
    public RectTransform LayoutRoot => _margin ? _margin.RectTransform : RectTransform;

    protected virtual void OnDestroy()
    {
        _labelTarget?.Release();
    }

    public void SetId(string id)
    {
        Id = id;
    }

    /// <summary>
    /// Sets the label of the element: a <see cref="UnityEngine.Localization.LocalizedString"/> or a plain string.
    /// </summary>
    public void SetLabel(UiText text)
    {
        if (!_label)
        {
            return;
        }

        _labelTarget ??= new UiTextTarget(_label);

        var hasText = _labelTarget.Set(text);

        // Never deactivate the element itself when the label is on its root
        if (_label.gameObject != gameObject)
        {
            _label.gameObject.SetActive(hasText);
        }

        OnLabelChanged();
    }

    /// <summary>
    /// Object whose hover displays the tooltip.
    /// </summary>
    protected virtual GameObject TooltipTarget => _label.gameObject;

    /// <summary>
    /// Called after the label is set (shown or hidden).
    /// </summary>
    protected virtual void OnLabelChanged() {}

    /// <summary>
    /// Re-applies the label.
    /// </summary>
    public void RefreshLabel()
    {
        _labelTarget?.Refresh();
    }

    /// <summary>
    /// Overrides the preferred height of the element. A value &lt;= 0 keeps the prefab height.
    /// </summary>
    public void SetHeight(float height)
    {
        if (height <= 0f)
        {
            return;
        }

        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.preferredHeight = height;
        layoutElement.minHeight = height;
    }

    /// <summary>
    /// Overrides the preferred width of the element. A value &lt;= 0 keeps the prefab width.
    /// </summary>
    public virtual void SetWidth(float width)
    {
        if (width <= 0f)
        {
            return;
        }

        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.preferredWidth = width;
        layoutElement.minWidth = width;
    }

    /// <summary>
    /// Displays <paramref name="description"/> in the game tooltip when hovering the label. Null or empty = no tooltip.
    /// </summary>
    public void SetTooltip(UiText description)
    {
        if (!_label)
        {
            return;
        }

        var hasTooltip = description != null && !description.IsEmpty;
        var target = TooltipTarget;
        var trigger = target.GetComponent<UiTooltipTrigger>();

        if (!hasTooltip)
        {
            if (trigger)
            {
                trigger.enabled = false;
            }

            return;
        }

        if (!trigger)
        {
            trigger = target.AddComponent<UiTooltipTrigger>();
        }

        // The label must receive the pointer events
        _label.raycastTarget = true;
        trigger.enabled = true;
        trigger.Setup(_label, description);
    }

    /// <summary>
    /// Space in pixels added around the element, in the layout of its section.
    /// </summary>
    public void SetMargin(UiOffset margin)
    {
        if (!_margin)
        {
            if (margin.IsZero)
            {
                return;
            }

            _margin = UiElementMargin.Wrap(this);
        }

        _margin.SetMargin(margin);
    }

    /// <summary>
    /// Space in pixels added between the edges of the element and its text (prefab text margins + <paramref name="padding"/>).
    /// </summary>
    public void SetPadding(UiOffset padding)
    {
        if (!_label)
        {
            return;
        }

        if (!_hasDefaultLabelMargin)
        {
            _hasDefaultLabelMargin = true;
            _defaultLabelMargin = _label.margin;
        }

        _label.margin = _defaultLabelMargin + new Vector4(padding.Left, padding.Top, padding.Right, padding.Bottom);
    }

    public virtual void SetInteractable(bool interactable) {}

    /// <summary>
    /// Reads the bound value again and displays it without notifying.
    /// </summary>
    public virtual void Refresh() {}

    /// <summary>
    /// Applies a serialized definition created in the editor.
    /// </summary>
    public virtual void ApplyDefinition(UiElementDefinition definition)
    {
        SetId(definition.Id);
        SetLabel(definition.Text);
        SetTooltip(definition.Tooltip);
        SetHeight(definition.Height);
        SetInteractable(!definition.Disabled);
        SetPadding(definition.Padding);
        SetMargin(definition.Margin);
    }
}
