using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Dropdown element based on the settings menu dropdown. Options can be localized and have an image (image only or image + text).
/// The selected index can be bound to a getter/setter (code) or to a member (editor, int or enum).
/// </summary>
public class UiDropdownElement : UiElement
{
    [SerializeField] private TMP_Dropdown _dropdown;

    private readonly List<UiText> _options = new ();
    private readonly List<Sprite> _optionImages = new ();
    private readonly List<string> _resolvedOptions = new ();
    private readonly List<TMP_Dropdown.OptionData> _imageOptions = new ();

    // Space in pixels between an option image and its text
    private const float ImageSpacing = 6f;
    // Minimum height in pixels of the options of a dropdown with images, so the images stay readable
    private const float ImageItemHeight = 48f;
    // Name given by TMP_Dropdown to the list it creates when it opens
    private const string OpenedListName = "Dropdown List";

    private Func<int> _getter;
    private Action<int> _setter;
    private Action<int> _onValueChanged;
    private UiMemberBinding _binding;
    private bool _isListening;
    private bool _isListeningLocale;
    private bool _wasExpanded;
    private bool _hasDefaultFieldStart;
    private float _defaultFieldStart;

    public TMP_Dropdown Dropdown => _dropdown;

    /// <summary>
    /// Selected index. Setting it notifies the bindings and callbacks.
    /// </summary>
    public int Value
    {
        get => _dropdown.value;
        set => _dropdown.value = value;
    }

    private void Awake()
    {
        Listen();
    }

    /// <summary>
    /// The list of options is created when it opens: it is scrolled to center the selected option instead of starting at the top.
    /// </summary>
    private void LateUpdate()
    {
        var isExpanded = _dropdown.IsExpanded;

        if (isExpanded && !_wasExpanded)
        {
            ScrollListToSelected();
        }

        _wasExpanded = isExpanded;
    }

    private void ScrollListToSelected()
    {
        var list = FindOpenedList();
        var scroll = list ? list.GetComponent<ScrollRect>() : null;

        if (!scroll || !scroll.content || !scroll.viewport)
        {
            return;
        }

        var content = scroll.content;
        var hidden = content.rect.height - scroll.viewport.rect.height;

        if (hidden <= 0f)
        {
            return;
        }

        // Selected option: the only toggle turned on (the items are created from the template, which is inactive)
        RectTransform selected = null;

        for (var i = 0; i < content.childCount; i++)
        {
            var child = content.GetChild(i);

            if (child.gameObject.activeSelf && child.TryGetComponent<Toggle>(out var toggle) && toggle.isOn)
            {
                selected = (RectTransform) child;
                break;
            }
        }

        if (!selected)
        {
            return;
        }

        var center = content.InverseTransformPoint(selected.TransformPoint(selected.rect.center)).y;
        var fromTop = content.rect.yMax - center;
        var offset = Mathf.Clamp(fromTop - scroll.viewport.rect.height * 0.5f, 0f, hidden);

        scroll.verticalNormalizedPosition = 1f - offset / hidden;
    }

    private Transform FindOpenedList()
    {
        var parent = _dropdown.template ? _dropdown.template.parent : _dropdown.transform;

        for (var i = 0; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i);

            if (child != _dropdown.template && child.gameObject.activeSelf && child.name == OpenedListName)
            {
                return child;
            }
        }

        return null;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (_isListeningLocale)
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }
    }

    /// <summary>
    /// Registers the dropdown listener once (also called before Awake when bound early).
    /// </summary>
    private void Listen()
    {
        if (_isListening)
        {
            return;
        }

        _isListening = true;
        _dropdown.onValueChanged.AddListener(HandleValueChanged);
    }

    /// <summary>
    /// Replaces the options (localized or plain).
    /// </summary>
    public UiDropdownElement SetOptions(IList<UiText> options)
    {
        return SetOptions(options, null);
    }

    /// <summary>
    /// Replaces the options with an image per option (same index, null = no image). An option with an image and an empty text
    /// only displays its image.
    /// </summary>
    public UiDropdownElement SetOptions(IList<UiText> options, IList<Sprite> images)
    {
        _options.Clear();
        _optionImages.Clear();

        if (options != null)
        {
            _options.AddRange(options);
        }

        if (images != null)
        {
            _optionImages.AddRange(images);
        }

        // Image only options: one empty text per image
        while (_options.Count < _optionImages.Count)
        {
            _options.Add(null);
        }

        RefreshOptions();

        if (Application.isPlaying && !_isListeningLocale)
        {
            _isListeningLocale = true;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        }

        return this;
    }

    /// <summary>
    /// Uses the names of an enum as options.
    /// </summary>
    public UiDropdownElement SetOptions(Type enumType)
    {
        var names = Enum.GetNames(enumType);
        var options = new List<UiText>(names.Length);

        foreach (var name in names)
        {
            options.Add(name);
        }

        return SetOptions(options);
    }

    /// <summary>
    /// Binds the dropdown to a variable through a getter and a setter, then displays the current value.
    /// </summary>
    public UiDropdownElement Bind(Func<int> getter, Action<int> setter)
    {
        Listen();

        _getter = getter;
        _setter = setter;

        Refresh();

        return this;
    }

    /// <summary>
    /// Adds a callback invoked when the selection is changed by the user.
    /// </summary>
    public UiDropdownElement OnValueChanged(Action<int> callback)
    {
        Listen();

        _onValueChanged += callback;

        return this;
    }

    public void SetValueWithoutNotify(int value)
    {
        _dropdown.SetValueWithoutNotify(value);
    }

    public override void Refresh()
    {
        if (_getter != null)
        {
            SetValueWithoutNotify(_getter());
        }
        else if (_binding != null && _binding.TryGet<int>(out var value))
        {
            SetValueWithoutNotify(value);
        }
    }

    public override void SetInteractable(bool interactable)
    {
        _dropdown.interactable = interactable;
    }

    protected override void OnLabelChanged()
    {
        if (!_dropdown || !_label)
        {
            return;
        }

        var rect = (RectTransform) _dropdown.transform;

        if (!_hasDefaultFieldStart)
        {
            _hasDefaultFieldStart = true;
            _defaultFieldStart = rect.anchorMin.x;
        }

        // The label object is hidden by SetLabel when the text is empty: the dropdown uses the whole width
        rect.anchorMin = new Vector2(_label.gameObject.activeSelf ? _defaultFieldStart : 0f, rect.anchorMin.y);
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);
        Listen();

        if (definition is UiDropdownDefinition dropdownDefinition)
        {
            _binding = dropdownDefinition.Binding;

            var enumType = _binding.ValueType;

            if (dropdownDefinition.Options.Count == 0 && enumType != null && enumType.IsEnum)
            {
                SetOptions(enumType);
            }
            else
            {
                SetOptions(dropdownDefinition.Options, dropdownDefinition.OptionImages);
            }

            SetValueWithoutNotify(dropdownDefinition.DefaultValue);
        }

        Refresh();
    }

    private void RefreshOptions()
    {
        var value = _dropdown.value;

        _resolvedOptions.Clear();

        foreach (var option in _options)
        {
            _resolvedOptions.Add(option != null ? option.Resolve() : string.Empty);
        }

        _dropdown.ClearOptions();

        if (HasImages())
        {
            EnsureImageSlots();
            _imageOptions.Clear();

            for (var i = 0; i < _resolvedOptions.Count; i++)
            {
                _imageOptions.Add(new TMP_Dropdown.OptionData(_resolvedOptions[i], i < _optionImages.Count ? _optionImages[i] : null, Color.white));
            }

            _dropdown.AddOptions(_imageOptions);
        }
        else
        {
            _dropdown.AddOptions(_resolvedOptions);
        }

        _dropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, Mathf.Max(0, _resolvedOptions.Count - 1)));
    }

    private bool HasImages()
    {
        foreach (var image in _optionImages)
        {
            if (image)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Adds the caption and item images to the dropdown when its prefab has none: a square on the left of the text,
    /// the text being moved on its right. The list of options is created from the template, so it gets the item image.
    /// </summary>
    private void EnsureImageSlots()
    {
        if (!_dropdown.captionImage)
        {
            _dropdown.captionImage = CreateImageSlot((RectTransform) _dropdown.transform, "Caption Image", _dropdown.captionText, 0f);
        }

        if (!_dropdown.itemImage && _dropdown.template)
        {
            var item = _dropdown.itemText ? (RectTransform) _dropdown.itemText.transform.parent : null;

            if (item)
            {
                if (item.rect.height < ImageItemHeight)
                {
                    item.sizeDelta = new Vector2(item.sizeDelta.x, item.sizeDelta.y + ImageItemHeight - item.rect.height);
                }

                _dropdown.itemImage = CreateImageSlot(item, "Item Image", _dropdown.itemText, ImageItemHeight - ImageSpacing);
            }
        }
    }

    /// <summary>
    /// Square image on the left of <paramref name="text"/>. A <paramref name="size"/> &lt;= 0 uses the height of the text area.
    /// </summary>
    private static Image CreateImageSlot(RectTransform parent, string name, TMP_Text text, float size)
    {
        var imageObject = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform) imageObject.transform;
        var image = imageObject.AddComponent<Image>();

        if (size <= 0f)
        {
            size = text ? text.rectTransform.rect.height : parent.rect.height;
        }

        if (size <= 0f)
        {
            size = parent.rect.height;
        }

        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;

        if (text)
        {
            var textRect = text.rectTransform;

            rect.anchoredPosition = new Vector2(textRect.offsetMin.x, 0f);
            textRect.offsetMin = new Vector2(textRect.offsetMin.x + size + ImageSpacing, textRect.offsetMin.y);
        }

        return image;
    }

    private void OnLocaleChanged(Locale locale)
    {
        RefreshOptions();
    }

    private void HandleValueChanged(int value)
    {
        if (_setter != null)
        {
            _setter(value);
        }
        else
        {
            _binding?.Set(value);
        }

        _onValueChanged?.Invoke(value);
    }
}
