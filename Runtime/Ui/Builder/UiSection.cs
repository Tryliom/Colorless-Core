using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Titled group of modular elements inside a <see cref="UiWindow"/>.
/// </summary>
public class UiSection : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _title;
    [Tooltip("Parent of the elements, must have a layout group")]
    [SerializeField] private RectTransform _content;

    private readonly List<UiElement> _elements = new ();
    private readonly List<UiSection> _followers = new ();
    private readonly List<GameObject> _attachedObjects = new ();
    private RectTransform _footer;
    private RectTransform _header;
    private float _spacing = 10f;
    private Vector2 _elementSize;
    private RectOffset _defaultPadding;
    private RectOffset _defaultMargin;
    private UiOffset _margin;
    private Image _background;

    /// <summary>
    /// Container of the elements sticking to the bottom of the section (null when there is none).
    /// </summary>
    public RectTransform Footer => _footer;

    /// <summary>
    /// Container of the elements sticking to the top of the section (null when there is none).
    /// </summary>
    public RectTransform Header => _header;

    private UiTextTarget _titleTarget;
    private UiScrollView _scrollView;

    /// <summary>
    /// Identifier used by <see cref="UiWindow.GetSection"/>. Can be empty.
    /// </summary>
    public string Id { get; set; }

    /// <summary>
    /// Id of the section this one is displayed with (see <see cref="AddFollower"/>), empty if none.
    /// </summary>
    public string VisibleWith { get; set; }

    /// <summary>
    /// Theme of the elements added to this section (empty = default theme).
    /// </summary>
    public string Theme { get; set; }

    public bool IsActive => gameObject.activeSelf;

    public RectTransform Content => _content;
    public UiScrollView ScrollView => _scrollView;
    public IReadOnlyList<UiElement> Elements => _elements;

    /// <summary>
    /// Sections shown and hidden with this one (see <see cref="AddFollower"/>).
    /// </summary>
    public IReadOnlyList<UiSection> Followers => _followers;

    private void OnDestroy()
    {
        _titleTarget?.Release();
    }

    /// <summary>
    /// Shows or hides the section, the other sections take the freed space.
    /// </summary>
    public void SetActive(bool active)
    {
        gameObject.SetActive(active);

        foreach (var attachedObject in _attachedObjects)
        {
            if (attachedObject)
            {
                attachedObject.SetActive(active);
            }
        }

        foreach (var follower in _followers)
        {
            follower.SetActive(active);
        }
    }

    /// <summary>
    /// <paramref name="attachedObject"/> (outside of the section, e.g. a separator) is shown and hidden with this section.
    /// </summary>
    public void Attach(GameObject attachedObject)
    {
        if (!_attachedObjects.Contains(attachedObject))
        {
            _attachedObjects.Add(attachedObject);
            attachedObject.SetActive(IsActive);
        }
    }

    /// <summary>
    /// Moves <paramref name="element"/> to the bottom of the section, outside of the scrolled elements.
    /// </summary>
    public void StickToBottom(UiElement element)
    {
        element.LayoutRoot.SetParent(GetFooter(), false);
    }

    private RectTransform GetFooter()
    {
        if (_footer)
        {
            return _footer;
        }

        var footerObject = new GameObject("Footer", typeof(RectTransform));
        var group = footerObject.AddComponent<VerticalLayoutGroup>();

        _footer = (RectTransform) footerObject.transform;
        _footer.SetParent(transform, false);
        _footer.SetAsLastSibling();
        group.spacing = _spacing;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;

        return _footer;
    }

    /// <summary>
    /// Moves <paramref name="element"/> to the top of the section, outside of the scrolled elements (e.g. tabs).
    /// The elements stuck to the top are placed side by side on one line, aligned on the left.
    /// </summary>
    public void StickToTop(UiElement element)
    {
        element.LayoutRoot.SetParent(GetHeader(), false);
    }

    /// <summary>
    /// Space in pixels between the elements stuck to the top and the scrolled elements.
    /// </summary>
    public void SetHeaderGap(float gap)
    {
        var group = GetHeader().GetComponent<HorizontalLayoutGroup>();

        group.padding.bottom = Mathf.RoundToInt(gap);
        LayoutRebuilder.MarkLayoutForRebuild(_header);
    }

    private RectTransform GetHeader()
    {
        if (_header)
        {
            return _header;
        }

        var headerObject = new GameObject("Header", typeof(RectTransform));
        var group = headerObject.AddComponent<HorizontalLayoutGroup>();
        // Above the scrolled elements (the scroll view takes the place of the content when enabled)
        var scrolled = _scrollView ? _scrollView.transform : _content;

        _header = (RectTransform) headerObject.transform;
        _header.SetParent(transform, false);
        _header.SetSiblingIndex(scrolled ? scrolled.GetSiblingIndex() : transform.childCount - 1);
        group.spacing = _spacing;
        group.childAlignment = TextAnchor.UpperLeft;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = false;
        group.childForceExpandHeight = false;

        return _header;
    }

    /// <summary>
    /// <paramref name="section"/> is shown and hidden with this section.
    /// </summary>
    public void AddFollower(UiSection section)
    {
        if (section == this || _followers.Contains(section))
        {
            return;
        }

        _followers.Add(section);
        section.SetActive(IsActive);
    }

    public void SetTitle(UiText title)
    {
        if (!_title)
        {
            return;
        }

        _titleTarget ??= new UiTextTarget(_title);
        _title.gameObject.SetActive(_titleTarget.Set(title));
    }

    /// <summary>
    /// Sets the preferred size along the window direction. 0 = automatic (flexible).
    /// The elements become scrollable when the section height is constrained:
    /// in a horizontal window (columns) or with a fixed height in a vertical window.
    /// </summary>
    public void SetPreferredSize(float size, UiSectionsDirection direction)
    {
        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        var preferred = size > 0f ? size : -1f;
        var flexible = size > 0f ? 0f : 1f;

        if (direction == UiSectionsDirection.Horizontal)
        {
            layoutElement.preferredWidth = preferred;
            layoutElement.flexibleWidth = flexible;
        }
        else
        {
            layoutElement.preferredHeight = preferred;
            layoutElement.minHeight = preferred;
        }

        if (direction == UiSectionsDirection.Horizontal || size > 0f)
        {
            EnableScroll();
        }
    }

    /// <summary>
    /// Vertical: one element per line. Horizontal: elements side by side, wrapping to the next line
    /// when the width is full or after <paramref name="maxPerLine"/> elements (0 = unlimited).
    /// </summary>
    public void SetLayout(UiSectionLayout layout, float spacing, int maxPerLine = 0, bool staggered = false)
    {
        if (!_content)
        {
            return;
        }

        var group = _content.GetComponent<LayoutGroup>();

        _spacing = spacing;

        if (_footer)
        {
            _footer.GetComponent<VerticalLayoutGroup>().spacing = spacing;
        }

        if (layout == UiSectionLayout.Horizontal)
        {
            if (group is not UiFlowLayoutGroup flow)
            {
                // Only one layout group is allowed per object
                var padding = group ? group.padding : new RectOffset();

                DestroyImmediate(group);
                flow = _content.gameObject.AddComponent<UiFlowLayoutGroup>();
                flow.padding = padding;
                flow.childAlignment = TextAnchor.UpperCenter;
            }

            flow.Spacing = new Vector2(spacing, spacing);
            flow.MaxItemsPerLine = maxPerLine;
            flow.Staggered = staggered;

            return;
        }

        if (group is not VerticalLayoutGroup vertical)
        {
            var padding = group ? group.padding : new RectOffset();

            DestroyImmediate(group);
            vertical = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.padding = padding;
            vertical.childControlWidth = true;
            vertical.childControlHeight = true;
            vertical.childForceExpandWidth = true;
            vertical.childForceExpandHeight = false;
        }

        vertical.spacing = spacing;
    }

    /// <summary>
    /// Wraps the elements in a scroll view filling the remaining height of the section.
    /// The scrollbar only appears when the elements overflow.
    /// </summary>
    public void EnableScroll()
    {
        var prefab = InterfaceData.Asset ? InterfaceData.Asset.ScrollViewPrefab : null;

        if (_scrollView || !prefab || !_content)
        {
            return;
        }

        _scrollView = Instantiate(prefab, transform, false);
        _scrollView.name = "Scroll";
        _scrollView.transform.SetSiblingIndex(_content.GetSiblingIndex());

        var layoutElement = _scrollView.GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = _scrollView.gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.minHeight = 0f;
        layoutElement.preferredHeight = 0f;
        layoutElement.flexibleHeight = 1f;

        _scrollView.SetContent(_content);
    }

    /// <summary>
    /// Vertical layout: position of the elements in the section. Below the top, the scrolled elements fill at least
    /// the visible height so they can be aligned in it (e.g. MiddleCenter to center them in a column).
    /// </summary>
    /// <summary>
    /// Horizontal layout: position of the block of lines in the section (UpperCenter by default, UpperLeft to start
    /// the lines on the left even when they do not fill the width).
    /// </summary>
    public void SetFlowAlignment(TextAnchor alignment)
    {
        if (_content && _content.TryGetComponent<UiFlowLayoutGroup>(out var flow))
        {
            flow.childAlignment = alignment;
        }
    }

    public void SetAlignment(TextAnchor alignment)
    {
        if (!_content || !_content.TryGetComponent<VerticalLayoutGroup>(out var group))
        {
            return;
        }

        group.childAlignment = alignment;

        var fillsViewport = (int) alignment > (int) TextAnchor.UpperRight && _scrollView;
        var fill = _content.GetComponent<UiScrollFill>();

        if (fillsViewport && !fill)
        {
            fill = _content.gameObject.AddComponent<UiScrollFill>();
        }

        if (fill)
        {
            fill.enabled = fillsViewport;
            fill.Setup(fillsViewport ? _scrollView.ScrollRect.viewport : null);
        }
    }

    /// <summary>
    /// Space in pixels added around the elements (prefab padding of the content + <paramref name="padding"/>).
    /// </summary>
    public void SetPadding(UiOffset padding)
    {
        var group = _content ? _content.GetComponent<LayoutGroup>() : null;

        if (!group)
        {
            return;
        }

        _defaultPadding ??= new RectOffset(group.padding.left, group.padding.right, group.padding.top, group.padding.bottom);
        group.padding = padding.AddTo(_defaultPadding);
    }

    /// <summary>
    /// Space in pixels added around the section, title included (prefab padding of the section + <paramref name="margin"/>).
    /// </summary>
    public void SetMargin(UiOffset margin)
    {
        _margin = margin;
        UpdateBackgroundRect();

        var group = GetComponent<LayoutGroup>();

        if (!group)
        {
            return;
        }

        _defaultMargin ??= new RectOffset(group.padding.left, group.padding.right, group.padding.top, group.padding.bottom);
        group.padding = margin.AddTo(_defaultMargin);
    }

    /// <summary>
    /// Displays a copy of <paramref name="panel"/> (background of a window style) behind the section, inside its margin.
    /// Null = no background.
    /// </summary>
    public void SetBackground(Image panel)
    {
        if (!panel)
        {
            if (_background)
            {
                _background.gameObject.SetActive(false);
            }

            return;
        }

        if (!_background)
        {
            var backgroundObject = new GameObject("Background", typeof(RectTransform));

            backgroundObject.AddComponent<LayoutElement>().ignoreLayout = true;
            _background = backgroundObject.AddComponent<Image>();
            _background.raycastTarget = false;
            _background.rectTransform.SetParent(transform, false);
            _background.rectTransform.SetAsFirstSibling();
            _background.rectTransform.anchorMin = Vector2.zero;
            _background.rectTransform.anchorMax = Vector2.one;
        }

        _background.gameObject.SetActive(true);
        _background.sprite = panel.sprite;
        _background.type = panel.type;
        _background.fillCenter = panel.fillCenter;
        _background.pixelsPerUnitMultiplier = panel.pixelsPerUnitMultiplier;
        _background.color = panel.color;
        _background.material = panel.material;
        UpdateBackgroundRect();
    }

    private void UpdateBackgroundRect()
    {
        if (!_background)
        {
            return;
        }

        _background.rectTransform.offsetMin = new Vector2(_margin.Left, _margin.Bottom);
        _background.rectTransform.offsetMax = new Vector2(-_margin.Right, -_margin.Top);
    }

    /// <summary>
    /// Instantiates an element prefab in the section, replaced by the prefab of the same type of
    /// <paramref name="theme"/> (empty = theme of the section) when it defines one.
    /// </summary>
    public T Add<T>(T prefab, string theme = null) where T : UiElement
    {
        var data = InterfaceData.Asset;

        if (data)
        {
            prefab = data.GetElement(prefab, string.IsNullOrEmpty(theme) ? Theme : theme);
        }

        if (!prefab)
        {
            Debug.LogError($"[UiSection] Missing prefab for {typeof(T).Name}, check InterfaceData", this);

            return null;
        }

        var element = Instantiate(prefab, _content, false);

        element.name = prefab.name;
        _elements.Add(element);
        ApplyElementSize(element, null);

        return element;
    }

    /// <summary>
    /// Default size in pixels of the elements of the section, 0 on an axis = size of each element.
    /// Applied to the elements added after this call, unless they define their own size.
    /// </summary>
    public void SetElementSize(float width, float height)
    {
        _elementSize = new Vector2(width, height);
    }

    /// <summary>
    /// Applies the default element size of the section to <paramref name="element"/>, on the axes not defined by
    /// <paramref name="definition"/> (null = element added from code). Separators keep their own size.
    /// </summary>
    private void ApplyElementSize(UiElement element, UiElementDefinition definition)
    {
        if (element is UiSeparatorElement)
        {
            return;
        }

        var buttonSize = definition is UiButtonDefinition buttonDefinition ? buttonDefinition.GetSize() : Vector2.zero;

        if (_elementSize.x > 0f && buttonSize.x <= 0f)
        {
            element.SetWidth(_elementSize.x);
        }

        var hasOwnHeight = buttonSize.y > 0f || (definition != null && definition.Height > 0f) ||
                           definition is UiLabelDefinition { AutoHeight: true };

        if (_elementSize.y > 0f && !hasOwnHeight)
        {
            element.SetHeight(_elementSize.y);
        }
    }

    /// <summary>
    /// Destroys all the elements of the section (e.g. before populating it again from code).
    /// </summary>
    public void ClearElements()
    {
        foreach (var element in _elements)
        {
            if (element)
            {
                DestroyElement(element);
            }
        }

        _elements.Clear();
    }

    /// <summary>
    /// Destroys one element of the section (e.g. an element added from code next to the elements of the definition).
    /// </summary>
    public void Remove(UiElement element)
    {
        if (!element || !_elements.Remove(element))
        {
            return;
        }

        DestroyElement(element);
    }

    private static void DestroyElement(UiElement element)
    {
        // With its margin parent
        var root = element.LayoutRoot.gameObject;

        if (Application.isPlaying)
        {
            // Disabled right away, as the destroyed objects remain until the end of the frame
            root.SetActive(false);
            Destroy(root);
        }
        else
        {
            DestroyImmediate(root);
        }
    }

    public UiLabelElement AddLabel(UiText text)
    {
        var element = Add(InterfaceData.Asset.LabelPrefab);

        element.SetText(text);

        return element;
    }

    /// <summary>
    /// Adds a line with <paramref name="label"/> on the left and <paramref name="value"/> on the right.
    /// </summary>
    public UiValueElement AddValue(UiText label, UiText value)
    {
        var element = Add(InterfaceData.Asset.ValuePrefab);

        if (element)
        {
            element.SetLabel(label);
            element.SetValue(value);
        }

        return element;
    }

    /// <summary>
    /// Adds an image, sized by <paramref name="size"/> (0 = size of the sprite on this axis).
    /// </summary>
    public UiImageElement AddImage(Sprite sprite, Vector2 size = default)
    {
        var element = Add(InterfaceData.Asset.ImagePrefab);

        if (element)
        {
            element.SetSize(size);
            element.SetSprite(sprite);
        }

        return element;
    }

    /// <summary>
    /// Displays <paramref name="prefab"/> in a space of <paramref name="size"/> (0 = size of the prefab on this axis).
    /// </summary>
    public UiCustomElement AddCustom(GameObject prefab, Vector2 size = default, bool stretch = false,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var element = Add(InterfaceData.Asset.CustomPrefab);

        if (element)
        {
            element.SetSize(size);
            element.SetPrefab(prefab);
            element.SetPlacement(stretch, alignment);
        }

        return element;
    }

    public UiSeparatorElement AddSeparator(UiText title = null)
    {
        var element = Add(InterfaceData.Asset.SeparatorPrefab);

        element.SetLabel(title);

        return element;
    }

    public UiButtonElement AddButton(UiText text, Action onClick)
    {
        var element = Add(InterfaceData.Asset.ButtonPrefab);

        element.SetLabel(text);

        if (onClick != null)
        {
            element.OnClick(onClick);
        }

        return element;
    }

    /// <summary>
    /// Adds a button of a fixed size (0 on an axis = automatic) with an optional icon.
    /// Use with <see cref="UiSectionLayout.Horizontal"/> to place them side by side, e.g. a grid of square icons.
    /// </summary>
    public UiButtonElement AddButton(UiText text, Sprite icon, Vector2 size, Action onClick,
        UiButtonTextPosition textPosition = UiButtonTextPosition.Bottom)
    {
        var element = AddButton(text, onClick);

        element.SetSize(size);
        element.SetIcon(icon, textPosition);

        return element;
    }

    /// <summary>
    /// Adds a checkbox bound to a variable through a getter and a setter.
    /// </summary>
    public UiToggleElement AddToggle(UiText label, Func<bool> getter, Action<bool> setter)
    {
        var element = Add(InterfaceData.Asset.TogglePrefab);

        element.SetLabel(label);
        element.Bind(getter, setter);

        return element;
    }

    /// <summary>
    /// Adds a slider bound to a variable through a getter and a setter.
    /// </summary>
    public UiSliderElement AddSlider(UiText label, Func<float> getter, Action<float> setter, float min = 0f, float max = 1f,
        UiValueFormat format = UiValueFormat.Percent, float step = 0.01f)
    {
        var element = Add(InterfaceData.Asset.SliderPrefab);

        element.SetLabel(label);
        element.Setup(min, max, format, step);
        element.Bind(getter, setter);

        return element;
    }

    /// <summary>
    /// Adds a dropdown bound to an index through a getter and a setter.
    /// </summary>
    public UiDropdownElement AddDropdown(UiText label, IList<UiText> options, Func<int> getter, Action<int> setter)
    {
        var element = Add(InterfaceData.Asset.DropdownPrefab);

        element.SetLabel(label);
        element.SetOptions(options);
        element.Bind(getter, setter);

        return element;
    }

    /// <summary>
    /// Adds a dropdown listing the names of <typeparamref name="TEnum"/>, bound through a getter and a setter.
    /// </summary>
    public UiDropdownElement AddDropdown<TEnum>(UiText label, Func<TEnum> getter, Action<TEnum> setter) where TEnum : Enum
    {
        var element = Add(InterfaceData.Asset.DropdownPrefab);

        element.SetLabel(label);
        element.SetOptions(typeof(TEnum));
        element.Bind(() => Convert.ToInt32(getter()), index => setter((TEnum) Enum.ToObject(typeof(TEnum), index)));

        return element;
    }

    /// <summary>
    /// Adds a search field calling <paramref name="onValueChanged"/> each time its text changes.
    /// </summary>
    public UiSearchElement AddSearch(UiText placeholder, Action<string> onValueChanged = null)
    {
        var element = Add(InterfaceData.Asset.SearchPrefab);

        if (!element)
        {
            return null;
        }

        element.SetLabel(null);
        element.SetPlaceholder(placeholder);

        if (onValueChanged != null)
        {
            element.OnValueChanged(onValueChanged);
        }

        return element;
    }

    /// <summary>
    /// Builds the section from a serialized definition.
    /// </summary>
    public void Build(UiSectionDefinition definition, UiSectionsDirection direction)
    {
        Id = definition.Id;
        VisibleWith = definition.VisibleWith;
        SetTitle(definition.Title);
        SetPreferredSize(definition.PreferredSize, direction);
        SetLayout(definition.Layout, definition.Spacing, definition.MaxPerLine, definition.Staggered);
        SetElementSize(definition.ElementWidth, definition.ElementHeight);
        SetAlignment(definition.Layout == UiSectionLayout.Vertical ? definition.Alignment : TextAnchor.UpperLeft);
        SetPadding(definition.Padding);
        SetMargin(definition.Margin);

        var data = InterfaceData.Asset;
        var hasBackground = data && !string.IsNullOrEmpty(definition.WindowStyle) && definition.WindowStyle != UiTheme.NoneName;
        var backgroundFrame = hasBackground ? data.GetWindowFrame(definition.WindowStyle) : null;

        SetBackground(backgroundFrame ? backgroundFrame.Background : null);

        foreach (var elementDefinition in definition.Elements)
        {
            // A [SerializeReference] entry can be null (type not chosen yet or removed class)
            if (elementDefinition == null)
            {
                continue;
            }

            var element = Add(elementDefinition.GetPrefab(data), elementDefinition.Theme);

            if (!element)
            {
                continue;
            }

            element.ApplyDefinition(elementDefinition);
            // After the definition, which can reset the size (e.g. an automatic button size)
            ApplyElementSize(element, elementDefinition);

            if (elementDefinition.StickToBottom)
            {
                StickToBottom(element);
            }
        }

        SetActive(definition.Enabled);
    }

    /// <summary>
    /// Re-reads every bound value.
    /// </summary>
    public void Refresh()
    {
        _titleTarget?.Refresh();

        foreach (var element in _elements)
        {
            element.RefreshLabel();
            element.Refresh();
        }
    }
}
