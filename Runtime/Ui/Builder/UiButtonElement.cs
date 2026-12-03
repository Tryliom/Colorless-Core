using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Button element invoking a callback (code) and/or a UnityEvent (editor) when clicked.
/// Can have a fixed size (e.g. square) and an icon displayed instead of or with the text.
/// </summary>
public class UiButtonElement : UiElement
{
    private const float IconPadding = 8f;
    private const float TextRatio = 0.3f;
    private const float TextHorizontalPadding = 20f;

    [SerializeField] private Button _button;
    [Tooltip("Optional image displayed instead of or with the text")]
    [SerializeField] private Image _icon;

    private Action _onClick;
    private UnityEvent _definitionEvent;
    private bool _isListening;
    private UiButtonTextPosition _textPosition;
    private float _iconPadding = IconPadding;
    private UiHoldRepeat _holdRepeat;

    public Button Button => _button;
    public Image Icon => _icon;

    /// <summary>
    /// Id of the section displayed by this button (tab), empty if none. See <see cref="UiWindow.SelectLink"/>.
    /// </summary>
    public string LinkedSection { get; set; }

    private void Awake()
    {
        Listen();
    }

    /// <summary>
    /// Registers the UI listeners once (also called before Awake when bound early).
    /// </summary>
    private void Listen()
    {
        if (_isListening)
        {
            return;
        }

        _isListening = true;
        _button.onClick.AddListener(HandleClick);
    }

    /// <summary>
    /// Adds a callback invoked when the button is clicked.
    /// </summary>
    public UiButtonElement OnClick(Action callback)
    {
        Listen();

        _onClick += callback;

        return this;
    }

    /// <summary>
    /// Sets the size of the button in pixels. 0 on an axis = automatic
    /// (full width in a vertical section, shared line in a horizontal section).
    /// </summary>
    public UiButtonElement SetSize(Vector2 size)
    {
        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.preferredWidth = size.x > 0f ? size.x : -1f;

        if (size.y > 0f)
        {
            SetHeight(size.y);
        }

        // The root keeps the full width in a vertical section, the button itself is centered with its size
        var buttonRect = (RectTransform) _button.transform;

        if (size.x > 0f)
        {
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 1f);
            buttonRect.sizeDelta = new Vector2(size.x, 0f);
        }
        else
        {
            buttonRect.anchorMin = Vector2.zero;
            buttonRect.anchorMax = Vector2.one;
            buttonRect.sizeDelta = Vector2.zero;
        }

        buttonRect.anchoredPosition = Vector2.zero;

        return this;
    }

    /// <summary>
    /// Keeps invoking the click callbacks while the button is held: after <paramref name="delay"/> seconds,
    /// every <paramref name="interval"/> seconds. A simple click still invokes them once.
    /// </summary>
    public UiButtonElement EnableHoldRepeat(float delay = 0.2f, float interval = 0.05f)
    {
        if (!_holdRepeat)
        {
            _holdRepeat = _button.gameObject.AddComponent<UiHoldRepeat>();
            _holdRepeat.OnRepeat = InvokeClick;
        }

        _holdRepeat.Delay = delay;
        _holdRepeat.Interval = interval;

        return this;
    }

    public UiButtonElement SetSquare(float size)
    {
        return SetSize(new Vector2(size, size));
    }

    /// <summary>
    /// Displays an icon instead of the text (empty label) or with it, the text being placed at <paramref name="textPosition"/>.
    /// Null removes the icon.
    /// </summary>
    public UiButtonElement SetIcon(Sprite sprite, UiButtonTextPosition textPosition = UiButtonTextPosition.Bottom)
    {
        _textPosition = textPosition;

        if (_icon)
        {
            _icon.sprite = sprite;
            _icon.gameObject.SetActive(sprite);
        }
        else if (sprite)
        {
            Debug.LogWarning("[UiButtonElement] The button prefab has no icon image", this);
        }

        UpdateContentLayout();

        return this;
    }

    /// <summary>
    /// Space between the icon and the edges of its area, a larger value making the icon smaller.
    /// </summary>
    public UiButtonElement SetIconPadding(float padding)
    {
        _iconPadding = padding;
        UpdateContentLayout();

        return this;
    }

    protected override void OnLabelChanged()
    {
        UpdateContentLayout();
    }

    /// <summary>
    /// Places the icon and the text inside the button depending on which ones are displayed.
    /// </summary>
    private void UpdateContentLayout()
    {
        var hasIcon = _icon && _icon.gameObject.activeSelf && _icon.sprite;
        var hasText = _label && _label.gameObject.activeSelf;

        if (hasText)
        {
            var textRect = _label.rectTransform;

            if (!hasIcon)
            {
                SetAnchors(textRect, 0f, 1f);
            }
            else if (_textPosition == UiButtonTextPosition.Top)
            {
                SetAnchors(textRect, 1f - TextRatio, 1f);
            }
            else
            {
                SetAnchors(textRect, 0f, TextRatio);
            }

            textRect.offsetMin = new Vector2(TextHorizontalPadding * 0.5f, 0f);
            textRect.offsetMax = new Vector2(-TextHorizontalPadding * 0.5f, 0f);
        }

        if (!hasIcon)
        {
            return;
        }

        var iconRect = _icon.rectTransform;

        if (!hasText)
        {
            SetAnchors(iconRect, 0f, 1f);
        }
        else if (_textPosition == UiButtonTextPosition.Top)
        {
            SetAnchors(iconRect, 0f, 1f - TextRatio);
        }
        else
        {
            SetAnchors(iconRect, TextRatio, 1f);
        }

        iconRect.offsetMin = new Vector2(_iconPadding, _iconPadding);
        iconRect.offsetMax = new Vector2(-_iconPadding, -_iconPadding);
    }

    private static void SetAnchors(RectTransform rect, float minY, float maxY)
    {
        rect.anchorMin = new Vector2(0f, minY);
        rect.anchorMax = new Vector2(1f, maxY);
    }

    /// <summary>
    /// Fixed width keeping the current height, the button being centered in its element.
    /// </summary>
    public override void SetWidth(float width)
    {
        if (width > 0f)
        {
            SetSize(new Vector2(width, 0f));
        }
    }

    public override void SetInteractable(bool interactable)
    {
        _button.interactable = interactable;
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);
        Listen();

        if (definition is UiButtonDefinition buttonDefinition)
        {
            _definitionEvent = buttonDefinition.OnClick;
            LinkedSection = buttonDefinition.LinkedSection;
            SetSize(buttonDefinition.GetSize());
            SetIcon(buttonDefinition.Icon, buttonDefinition.TextPosition);
        }
    }

    private void HandleClick()
    {
        // The release after a held press already invoked the callbacks
        if (_holdRepeat && _holdRepeat.HasRepeated)
        {
            return;
        }

        InvokeClick();
    }

    private void InvokeClick()
    {
        if (!_button.interactable)
        {
            return;
        }

        _onClick?.Invoke();
        _definitionEvent?.Invoke();
    }
}
