using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu window: add this script to any prefab under a canvas, describe its layout in the inspector
/// (size, title, sections, elements) and/or fill it from code.
/// On build, the window frame of <see cref="InterfaceData"/> is instantiated as a child and filled.
/// </summary>
/// <example>
/// var window = UiWindow.Create(canvas.transform, "Settings", UiWindowSize.Medium);
/// var audio = window.AddSection(UiText.Localize("Menu", "AUDIO"));
/// audio.AddSlider("Music", () => audioData.MusicVolume, v => RunData.FModManager.SetMusicVolume(v));
/// </example>
// The CanvasRenderer makes Unity open the prefab in a canvas environment, so the preview is visible in isolation
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public class UiWindow : MonoBehaviour
{
    [Tooltip("Optional frame override. Empty = frame of InterfaceData")]
    [SerializeField] private UiWindowFrame _framePrefab;
    [SerializeField] private bool _buildOnAwake = true;
    [SerializeField, InlineProperty(false), Title("Layout")] 
    private UiWindowLayout _layout = new ();

    private const float SectionEntranceDuration = 0.2f;
    private const float SectionEntranceDistance = 60f;

    private readonly List<UiSection> _sections = new ();
    private readonly HashSet<UiButtonElement> _linkedButtons = new ();
    // Entrance of the sections when their content changes (tabs), created on first use
    private readonly Dictionary<UiSection, UiTransitionGroup> _sectionTransitions = new ();

    private UiWindowFrame _frame;
    private RectTransform _backdrop;
    // Opening and closing of the window (see PlayOpenTransition), created on first use
    private UiTransitionGroup _openTransition;
    private RectTransform _container;
    private RectTransform _stickyContainer;
    private RectTransform _stickyTopContainer;
    private RectTransform _bottomContainer;
    private UiTextTarget _titleTarget;
    private bool _isBuilt;
    private RectTransform _rootCanvasRect;
    private Vector2 _lastCanvasSize;

    public UiWindowLayout Layout => _layout;
    public UiWindowFrame Frame => _frame;
    public TextMeshProUGUI TitleText => _frame ? _frame.Title : null;
    public IReadOnlyList<UiSection> Sections => _sections;

    private void Awake()
    {
        if (_buildOnAwake && !_isBuilt)
        {
            Build();
        }
    }

    private void OnDestroy()
    {
        _titleTarget?.Release();
    }

    private void OnEnable()
    {
        // The canvas may have been resized while the window was disabled
        if (_frame && IsRelativeToCanvas())
        {
            ApplySize();
        }
    }

    private void OnRectTransformDimensionsChange()
    {
        if (_frame && IsRelativeToCanvas())
        {
            ApplySize();
        }
    }

    private void LateUpdate()
    {
        // The window object is not always stretched in the canvas, so its own dimensions do not follow a canvas resize
        if (!_frame || !IsRelativeToCanvas())
        {
            return;
        }

        var canvasRect = GetRootCanvasRect();

        if (canvasRect && canvasRect.rect.size != _lastCanvasSize)
        {
            ApplySize();
        }
    }

    /// <summary>
    /// True when the size of the window is a fraction of the canvas: preset sizes, or a custom size between 0 and 1 on an axis.
    /// Fill windows follow their parent with their anchors.
    /// </summary>
    private bool IsRelativeToCanvas()
    {
        switch (_layout.SizeMode)
        {
            case UiWindowSize.Fill:
                return false;
            case UiWindowSize.Custom:
                return _layout.Size.x is > 0f and <= 1f || _layout.Size.y is > 0f and <= 1f;
            default:
                return true;
        }
    }

    /// <summary>
    /// Creates a window stretched in <paramref name="parent"/> with a preset size (percentage of the canvas).
    /// </summary>
    public static UiWindow Create(Transform parent, UiText title, UiWindowSize size = UiWindowSize.Medium,
        UiSectionsDirection direction = UiSectionsDirection.Vertical)
    {
        return Create(parent, new UiWindowLayout { Title = title, SizeMode = size, Direction = direction });
    }

    /// <summary>
    /// Creates a window stretched in <paramref name="parent"/> with a custom size in pixels.
    /// </summary>
    public static UiWindow Create(Transform parent, UiText title, Vector2 size,
        UiSectionsDirection direction = UiSectionsDirection.Vertical)
    {
        return Create(parent, new UiWindowLayout { Title = title, SizeMode = UiWindowSize.Custom, Size = size, Direction = direction });
    }

    /// <summary>
    /// Creates a window stretched in <paramref name="parent"/> and builds it synchronously from <paramref name="layout"/>.
    /// </summary>
    public static UiWindow Create(Transform parent, UiWindowLayout layout)
    {
        var windowObject = new GameObject("UiWindow", typeof(RectTransform));
        var rectTransform = (RectTransform) windowObject.transform;

        // Inactive while configuring so that Awake does not build an empty layout
        windowObject.SetActive(false);
        rectTransform.SetParent(parent, false);
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        var window = windowObject.AddComponent<UiWindow>();

        window._layout = layout;
        window.Build();
        windowObject.SetActive(true);

        return window;
    }

    /// <summary>
    /// Destroys the generated frame and rebuilds it from the layout.
    /// </summary>
    public void Build()
    {
        Clear();

        _isBuilt = true;

        var framePrefab = GetFramePrefab();

        if (!framePrefab)
        {
            Debug.LogError("[UiWindow] Missing window frame prefab, check InterfaceData", this);

            return;
        }

        _frame = Instantiate(framePrefab, transform, false);
        _frame.name = framePrefab.name;
        _frame.transform.SetAsFirstSibling();
        CreateBackdrop();

        SetTitle(_layout.Title);
        _frame.SetPadding(_layout.Padding);
        _frame.SetBackgroundVisible(_layout.Theme != UiTheme.NoneName);
        ApplySize();

        foreach (var sectionDefinition in _layout.Sections)
        {
            var section = AddSection(null, 0f, sectionDefinition.Sticky, sectionDefinition.Theme, sectionDefinition.StickyTop);

            if (section)
            {
                section.Build(sectionDefinition, GetSectionDirection(sectionDefinition.Sticky));

                if (sectionDefinition.SeparatorAfter)
                {
                    AddSeparatorAfter(section);
                }

                if (sectionDefinition.Sticky && section.Footer)
                {
                    MoveFooterToBottom(section);
                }
            }
        }

        InitializeFollowers();
        InitializeLinks();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            // Editor preview: generated objects are never saved in the prefab or the scene
            var transforms = _frame.GetComponentsInChildren<Transform>(true);

            foreach (var child in transforms)
            {
                child.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            }
        }
#endif
    }

    /// <summary>
    /// Destroys the generated frame and its sections.
    /// </summary>
    public void Clear()
    {
        _titleTarget?.Release();
        _titleTarget = null;
        _sections.Clear();
        _linkedButtons.Clear();

        // The transitions of the destroyed sections
        foreach (var transition in _sectionTransitions.Values)
        {
            if (!transition)
            {
                continue;
            }

            transition.Clear();

            if (Application.isPlaying)
            {
                Destroy(transition);
            }
            else
            {
                DestroyImmediate(transition);
            }
        }

        _sectionTransitions.Clear();

        if (_openTransition)
        {
            _openTransition.Clear();
        }

        _backdrop = null;
        _container = null;
        _stickyContainer = null;
        _stickyTopContainer = null;
        _bottomContainer = null;
        _frame = null;

        for (var i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);

            if (!IsGenerated(child))
            {
                continue;
            }

            if (Application.isPlaying)
            {
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
            else
            {
                DestroyImmediate(child.gameObject);
            }
        }
    }

    /// <summary>
    /// True when the generated frame exists (used by the editor preview).
    /// </summary>
    public bool HasGeneratedFrame()
    {
        for (var i = 0; i < transform.childCount; i++)
        {
            if (IsGenerated(transform.GetChild(i)))
            {
                return true;
            }
        }

        return false;
    }

    public void SetTitle(UiText title)
    {
        _layout.Title = title;

        var titleText = TitleText;

        if (!titleText)
        {
            return;
        }

        _titleTarget ??= new UiTextTarget(titleText);
        _frame.SetTitleVisible(_titleTarget.Set(title));
    }

    /// <summary>
    /// Uses a preset size (percentage of the canvas defined in <see cref="InterfaceData"/>).
    /// </summary>
    public void SetSize(UiWindowSize size)
    {
        _layout.SizeMode = size;
        ApplySize();
    }

    /// <summary>
    /// Uses a custom size: in pixels, or a fraction of the canvas for an axis between 0 and 1 (e.g. 0.5 = 50%).
    /// </summary>
    public void SetSize(Vector2 size)
    {
        _layout.SizeMode = UiWindowSize.Custom;
        _layout.Size = size;
        ApplySize();
    }

    /// <summary>
    /// Adds an empty section at the end of the window, with the prefabs of <paramref name="theme"/> (empty = theme of the window).
    /// A sticky section of a horizontal window is placed below the columns, or above them with <paramref name="stickyTop"/>.
    /// </summary>
    public UiSection AddSection(UiText title = null, float preferredSize = 0f, bool sticky = false, string theme = null,
        bool stickyTop = false)
    {
        var data = InterfaceData.Asset;
        var sectionTheme = string.IsNullOrEmpty(theme) ? _layout.Theme : theme;
        var prefab = data ? data.GetSection(sectionTheme) : null;

        if (!prefab)
        {
            Debug.LogError("[UiWindow] Missing section prefab, check InterfaceData", this);

            return null;
        }

        var container = !sticky ? GetContainer() : stickyTop ? GetStickyTopContainer() : GetStickyContainer();

        if (!container)
        {
            return null;
        }

        var section = Instantiate(prefab, container, false);

        section.name = $"Section {_sections.Count}";
        section.Theme = sectionTheme;
        section.SetTitle(title);
        section.SetPreferredSize(preferredSize, GetSectionDirection(sticky));
        _sections.Add(section);

        return section;
    }

    /// <summary>
    /// Vertical window: places <paramref name="left"/> and <paramref name="right"/> (added one after the other) side by side
    /// on one row sharing the width, at the place of <paramref name="left"/>.
    /// </summary>
    public void PlaceOnSameRow(UiSection left, UiSection right)
    {
        if (!left || !right || _layout.Direction != UiSectionsDirection.Vertical || left.transform.parent != right.transform.parent)
        {
            return;
        }

        var parent = left.transform.parent;
        var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        var rect = (RectTransform) row.transform;
        var group = row.GetComponent<HorizontalLayoutGroup>();

        rect.SetParent(parent, false);
        rect.SetSiblingIndex(left.transform.GetSiblingIndex());
        group.childAlignment = TextAnchor.UpperLeft;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
        group.spacing = _layout.Spacing;
        left.transform.SetParent(rect, false);
        right.transform.SetParent(rect, false);
    }

    /// <summary>
    /// Direction used to size a section: the sticky sections are stacked rows, also in a horizontal window.
    /// </summary>
    private UiSectionsDirection GetSectionDirection(bool sticky)
    {
        return sticky ? UiSectionsDirection.Vertical : _layout.Direction;
    }

    /// <summary>
    /// Finds an element by its id. Returns null when not found or not of type <typeparamref name="T"/>.
    /// </summary>
    public T Get<T>(string id) where T : UiElement
    {
        foreach (var section in _sections)
        {
            foreach (var element in section.Elements)
            {
                if (element.Id == id && element is T typed)
                {
                    return typed;
                }
            }
        }

        Debug.LogWarning($"[UiWindow] No {typeof(T).Name} with id '{id}'", this);

        return null;
    }

    /// <summary>
    /// Finds a section by its id. Returns null when not found.
    /// </summary>
    public UiSection GetSection(string id)
    {
        foreach (var section in _sections)
        {
            if (section.Id == id)
            {
                return section;
            }
        }

        Debug.LogWarning($"[UiWindow] No section with id '{id}'", this);

        return null;
    }

    /// <summary>
    /// Adds a line separator after <paramref name="section"/>, shown and hidden with it:
    /// vertical between columns (horizontal window), horizontal otherwise.
    /// </summary>
    public UiSeparatorElement AddSeparatorAfter(UiSection section)
    {
        var data = InterfaceData.Asset;
        var prefab = data ? data.GetElement(data.SeparatorPrefab, section.Theme) : null;

        if (!prefab)
        {
            Debug.LogError("[UiWindow] Missing separator prefab, check InterfaceData", this);

            return null;
        }

        var separator = Instantiate(prefab, section.transform.parent, false);

        separator.name = $"{section.name} Separator";
        separator.transform.SetSiblingIndex(section.transform.GetSiblingIndex() + 1);
        separator.SetLabel(null);
        // Sticky sections are stacked rows, also in a horizontal window
        separator.SetVertical(_layout.Direction == UiSectionsDirection.Horizontal && section.transform.parent != _stickyContainer);
        section.Attach(separator.gameObject);

        return separator;
    }

    /// <summary>
    /// Shows and hides the sections with the section they are visible with.
    /// </summary>
    private void InitializeFollowers()
    {
        foreach (var section in _sections)
        {
            if (string.IsNullOrEmpty(section.VisibleWith))
            {
                continue;
            }

            var target = FindSection(section.VisibleWith);

            if (target)
            {
                target.AddFollower(section);
            }
            else
            {
                Debug.LogWarning($"[UiWindow] Section '{section.Id}' is visible with the missing section '{section.VisibleWith}'", this);
            }
        }
    }

    /// <summary>
    /// Called when the buttons of a section are linked to other sections (tabs).
    /// </summary>
    public static event System.Action<UiSection> TabsInitialized;

    /// <summary>
    /// The gamepad starts on the first element of the displayed tab, instead of the tab itself.
    /// </summary>
    public bool FocusesTabContent { get; set; }

    /// <summary>
    /// Connects the buttons linked to a section (tabs) and selects the first link of each section to an enabled section.
    /// Also to call after adding linked buttons from code.
    /// </summary>
    public void InitializeLinks()
    {
        foreach (var section in _sections)
        {
            UiButtonElement first = null;
            UiButtonElement selected = null;

            foreach (var element in section.Elements)
            {
                if (element is not UiButtonElement button || string.IsNullOrEmpty(button.LinkedSection) || _linkedButtons.Contains(button))
                {
                    continue;
                }

                var owner = section;

                _linkedButtons.Add(button);
                button.OnClick(() => SelectLink(owner, button, true));

                if (!first)
                {
                    first = button;
                }

                var target = FindSection(button.LinkedSection);

                if (!selected && target && target.IsActive)
                {
                    selected = button;
                }
            }

            if (first)
            {
                SelectLink(section, selected ? selected : first);
                TabsInitialized?.Invoke(section);
            }
        }
    }

    /// <summary>
    /// Displays the section linked to <paramref name="button"/> and hides the sections linked by the other buttons of
    /// <paramref name="owner"/>. The selected button is disabled.
    /// </summary>
    public void SelectLink(UiSection owner, UiButtonElement button)
    {
        SelectLink(owner, button, false);
    }

    /// <summary>
    /// Same as <see cref="SelectLink(UiSection, UiButtonElement)"/>. With <paramref name="animate"/>, the newly displayed section
    /// slides from the button of the section displayed before toward its own button while fading in.
    /// </summary>
    public void SelectLink(UiSection owner, UiButtonElement button, bool animate)
    {
        var index = 0;
        var previousIndex = -1;
        var selectedIndex = -1;
        UiSection selectedTarget = null;

        foreach (var element in owner.Elements)
        {
            if (element is not UiButtonElement other || string.IsNullOrEmpty(other.LinkedSection))
            {
                continue;
            }

            var isSelected = other == button;
            var target = FindSection(other.LinkedSection);

            other.SetInteractable(!isSelected);

            if (target)
            {
                if (target.IsActive && !isSelected)
                {
                    previousIndex = index;
                }

                if (isSelected)
                {
                    selectedIndex = index;
                    selectedTarget = target;
                }

                target.SetActive(isSelected);
            }

            index++;
        }

        // Only when another section was displayed (not at the initialization or when selecting the current tab again).
        // The content moves from the previous tab toward the new one: a tab on the right comes from the left
        if (animate && selectedTarget && previousIndex >= 0)
        {
            PlaySectionEntrance(selectedTarget, selectedIndex > previousIndex ? UiTransitionDirection.Left : UiTransitionDirection.Right);
        }
    }

    /// <summary>
    /// Adds the window to <paramref name="group"/>: its frame slides toward <paramref name="direction"/>,
    /// its backdrop (darkening the whole screen) only fades.
    /// </summary>
    public void AddTransitionTargets(UiTransitionGroup group, UiTransitionDirection direction)
    {
        if (_backdrop)
        {
            group.Add(_backdrop, UiTransitionDirection.None);
        }

        group.Add(_frame ? (RectTransform) _frame.transform : (RectTransform) transform, direction);
    }

    /// <summary>
    /// Plays the opening of the window: its frame comes from the bottom while fading in, its backdrop fades in.
    /// To call once its content is built.
    /// </summary>
    public void PlayOpenTransition()
    {
        if (!_openTransition)
        {
            _openTransition = gameObject.AddComponent<UiTransitionGroup>();
        }

        // Targets taken again: the frame and the backdrop are recreated by a rebuild
        _openTransition.Clear();
        AddTransitionTargets(_openTransition, UiTransitionDirection.Down);
        _openTransition.ShowFromHidden();
        UiFocus.Request(_frame ? _frame.transform : transform);
    }

    /// <summary>
    /// Plays the closing of the window (reverse of <see cref="PlayOpenTransition"/>), then calls <paramref name="onClosed"/>
    /// (e.g. to destroy the window). Without opening transition, <paramref name="onClosed"/> is called right away.
    /// </summary>
    public void PlayCloseTransition(System.Action onClosed)
    {
        if (!_openTransition || !isActiveAndEnabled)
        {
            onClosed?.Invoke();

            return;
        }

        _openTransition.Hide(onClosed);
    }

    /// <summary>
    /// Plays the entrance of <paramref name="section"/> (and of its followers): it slides in from <paramref name="from"/>
    /// while fading in, e.g. when its content was just replaced by a tab.
    /// </summary>
    public void PlaySectionEntrance(UiSection section, UiTransitionDirection from)
    {
        if (!section || !section.IsActive || !isActiveAndEnabled)
        {
            return;
        }

        if (!_sectionTransitions.TryGetValue(section, out var transition) || !transition)
        {
            transition = gameObject.AddComponent<UiTransitionGroup>()
                .Configure(SectionEntranceDuration, SectionEntranceDuration, SectionEntranceDistance)
                // No hover (tooltips of the weapons, relics...) on the elements passing under the cursor
                .SetBlockInputWhileShowing(true)
                .Add((RectTransform) section.transform);
            _sectionTransitions[section] = transition;
        }

        transition.SetDirection(from);
        transition.ShowFromHidden();

        foreach (var follower in section.Followers)
        {
            PlaySectionEntrance(follower, from);
        }
    }

    /// <summary>
    /// Selects the button linked to the section <paramref name="sectionId"/> (as if clicked).
    /// Returns false when no button is linked to it.
    /// </summary>
    public bool ShowLinkedSection(string sectionId)
    {
        foreach (var section in _sections)
        {
            foreach (var element in section.Elements)
            {
                if (element is UiButtonElement button && button.LinkedSection == sectionId)
                {
                    SelectLink(section, button);

                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Finds a section by its id without warning. Returns null when not found.
    /// </summary>
    private UiSection FindSection(string id)
    {
        foreach (var section in _sections)
        {
            if (section.Id == id)
            {
                return section;
            }
        }

        return null;
    }

    /// <summary>
    /// Shows or hides a section by its id.
    /// </summary>
    public void SetSectionActive(string id, bool active)
    {
        var section = GetSection(id);

        if (section)
        {
            section.SetActive(active);
        }
    }

    /// <summary>
    /// Re-reads every bound value and label (e.g. when the window is displayed again).
    /// </summary>
    public void Refresh()
    {
        _titleTarget?.Refresh();

        foreach (var section in _sections)
        {
            section.Refresh();
        }
    }

    private UiWindowFrame GetFramePrefab()
    {
        if (_framePrefab)
        {
            return _framePrefab;
        }

        return InterfaceData.Asset ? InterfaceData.Asset.GetWindowFrame(_layout.Theme) : null;
    }

    private static bool IsGenerated(Transform child)
    {
        return child.GetComponent<UiWindowFrame>() || child.GetComponent<UiWindowBackdrop>();
    }

    /// <summary>
    /// Full-size image behind the frame darkening what is behind the window (see <see cref="UiWindowLayout.Backdrop"/>).
    /// </summary>
    private void CreateBackdrop()
    {
        if (!_layout.Backdrop)
        {
            return;
        }

        var backdropObject = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(UiWindowBackdrop));
        var rectTransform = (RectTransform) backdropObject.transform;

        rectTransform.SetParent(transform, false);
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.SetAsFirstSibling();
        _backdrop = rectTransform;

        var image = backdropObject.GetComponent<Image>();

        image.color = _layout.BackdropColor;
        image.raycastTarget = true;
    }


    private void ApplySize()
    {
        if (!_frame)
        {
            return;
        }

        var rect = _frame.RectTransform;
        var margin = _layout.Margin;

        if (_layout.SizeMode == UiWindowSize.Fill)
        {
            // Stretched anchors: follows the parent size without recomputation
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin.Left, margin.Bottom);
            rect.offsetMax = new Vector2(-margin.Right, -margin.Top);

            return;
        }

        var size = _layout.Size;

        if (_layout.SizeMode != UiWindowSize.Custom)
        {
            var data = InterfaceData.Asset;
            var ratio = data ? data.GetSizeRatio(_layout.SizeMode) : Vector2.one;

            size = Vector2.Scale(GetCanvasSize(), ratio);
        }
        else if (size.x <= 1f || size.y <= 1f)
        {
            // Values between 0 and 1 are a fraction of the canvas
            var canvasSize = GetCanvasSize();

            if (size.x > 0f && size.x <= 1f)
            {
                size.x *= canvasSize.x;
            }

            if (size.y > 0f && size.y <= 1f)
            {
                size.y *= canvasSize.y;
            }
        }

        // Anchor and pivot on the aligned point, the margin pushes the window away from the aligned edges
        var anchor = GetAnchor(_layout.Alignment);

        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = new Vector2(GetMarginOffset(anchor.x, margin.Left, margin.Right),
            GetMarginOffset(anchor.y, margin.Bottom, margin.Top));
        rect.sizeDelta = size;
    }

    /// <summary>
    /// Offset of the window along one axis: away from the aligned edge, or between both margins when centered.
    /// </summary>
    private static float GetMarginOffset(float anchor, int minMargin, int maxMargin)
    {
        if (anchor <= 0f)
        {
            return minMargin;
        }

        if (anchor >= 1f)
        {
            return -maxMargin;
        }

        return (minMargin - maxMargin) / 2f;
    }

    /// <summary>
    /// Normalized point of the parent for an alignment, e.g. (0, 0.5) for MiddleLeft.
    /// </summary>
    private static Vector2 GetAnchor(TextAnchor alignment)
    {
        var index = (int) alignment;

        return new Vector2(index % 3 * 0.5f, 1f - index / 3 * 0.5f);
    }

    /// <summary>
    /// Places the window in its parent, with a margin in pixels from the edges of its parent (alignment not used by Fill).
    /// </summary>
    public void SetAlignment(TextAnchor alignment, UiOffset margin)
    {
        _layout.Alignment = alignment;
        _layout.Margin = margin;
        ApplySize();
    }

    /// <summary>
    /// Size of the root canvas in canvas units. Falls back to the reference resolution of InterfaceData.
    /// </summary>
    private Vector2 GetCanvasSize()
    {
        var canvasRect = GetRootCanvasRect();

        if (canvasRect)
        {
            var size = canvasRect.rect.size;

            _lastCanvasSize = size;

            if (size.x > 0f && size.y > 0f)
            {
                return size;
            }
        }

        return InterfaceData.Asset ? InterfaceData.Asset.ReferenceResolution : new Vector2(1920f, 1080f);
    }

    /// <summary>
    /// Rect of the root canvas, cached (searched again when the window is moved to another canvas).
    /// </summary>
    private RectTransform GetRootCanvasRect()
    {
        if (_rootCanvasRect && transform.IsChildOf(_rootCanvasRect))
        {
            return _rootCanvasRect;
        }

        var canvas = GetComponentInParent<Canvas>(true);

        _rootCanvasRect = canvas ? (RectTransform) canvas.rootCanvas.transform : null;

        return _rootCanvasRect;
    }

    /// <summary>
    /// Returns the generated layout container holding the sections, creating it if needed.
    /// </summary>
    private RectTransform GetContainer()
    {
        if (_container)
        {
            return _container;
        }

        if (!_frame)
        {
            Debug.LogError("[UiWindow] The window must be built before adding sections", this);

            return null;
        }

        var containerObject = new GameObject("Sections", typeof(RectTransform));

        _container = (RectTransform) containerObject.transform;
        _container.SetParent(_frame.SectionsRoot, false);
        _container.anchorMin = Vector2.zero;
        _container.anchorMax = Vector2.one;
        _container.offsetMin = Vector2.zero;
        _container.offsetMax = Vector2.zero;

        // Stacked sections scroll together when they overflow the window height
        // (columns scroll individually, see UiSection.SetPreferredSize)
        var scrollPrefab = InterfaceData.Asset ? InterfaceData.Asset.ScrollViewPrefab : null;

        if (_layout.Direction == UiSectionsDirection.Vertical && scrollPrefab)
        {
            var scrollView = Instantiate(scrollPrefab, _frame.SectionsRoot, false);
            var scrollRect = (RectTransform) scrollView.transform;

            scrollView.name = "Scroll";
            scrollRect.anchorMin = Vector2.zero;
            scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = Vector2.zero;
            scrollRect.offsetMax = Vector2.zero;
            scrollView.SetContent(_container);
        }

        HorizontalOrVerticalLayoutGroup group;

        if (_layout.Direction == UiSectionsDirection.Horizontal)
        {
            group = containerObject.AddComponent<HorizontalLayoutGroup>();
            group.childForceExpandHeight = true;
            // Columns with a preferred size keep it, the automatic ones are flexible and share the remaining width
            group.childForceExpandWidth = false;
        }
        else
        {
            group = containerObject.AddComponent<VerticalLayoutGroup>();
            group.childForceExpandHeight = false;
            group.childForceExpandWidth = true;
        }

        group.childAlignment = TextAnchor.UpperLeft;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.spacing = _layout.Spacing;

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            containerObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }
#endif

        return _container;
    }

    /// <summary>
    /// Returns the container of the sticky sections: above the scrolled sections (vertical window)
    /// or below the columns, using the full width (horizontal window).
    /// </summary>
    private RectTransform GetStickyContainer()
    {
        var container = GetContainer();

        if (_stickyContainer || !container)
        {
            return _stickyContainer ? _stickyContainer : container;
        }

        var sectionsRoot = _frame.SectionsRoot;

        // The sections root stacks the sticky sections and the scroll view, which takes the remaining height
        var rootGroup = sectionsRoot.GetComponent<VerticalLayoutGroup>();

        if (!rootGroup)
        {
            rootGroup = sectionsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        }

        rootGroup.spacing = _layout.Spacing;
        rootGroup.childControlWidth = true;
        rootGroup.childControlHeight = true;
        rootGroup.childForceExpandWidth = true;
        rootGroup.childForceExpandHeight = false;

        var scrolled = container.parent == sectionsRoot ? container : container.GetComponentInParent<UiScrollView>(true).transform;
        var scrolledLayout = scrolled.GetComponent<LayoutElement>();

        if (!scrolledLayout)
        {
            scrolledLayout = scrolled.gameObject.AddComponent<LayoutElement>();
        }

        scrolledLayout.minHeight = 0f;
        scrolledLayout.preferredHeight = 0f;
        scrolledLayout.flexibleHeight = 1f;

        _stickyContainer = CreateStickyGroup("Sticky Sections", _layout.Direction == UiSectionsDirection.Vertical);

        return _stickyContainer;
    }

    /// <summary>
    /// Returns the container of the sticky sections placed above the columns of a horizontal window
    /// (the sticky container of a vertical window is already above the scrolled sections).
    /// </summary>
    private RectTransform GetStickyTopContainer()
    {
        var stickyContainer = GetStickyContainer();

        if (_layout.Direction == UiSectionsDirection.Vertical || !stickyContainer || stickyContainer == _container)
        {
            return stickyContainer;
        }

        if (!_stickyTopContainer)
        {
            _stickyTopContainer = CreateStickyGroup("Sticky Top Sections", true);
        }

        return _stickyTopContainer;
    }

    /// <summary>
    /// Vertical group of sticky sections in the sections root, before (<paramref name="first"/>) or after the other children.
    /// </summary>
    private RectTransform CreateStickyGroup(string name, bool first)
    {
        var stickyObject = new GameObject(name, typeof(RectTransform));
        var stickyGroup = stickyObject.AddComponent<VerticalLayoutGroup>();
        var stickyContainer = (RectTransform) stickyObject.transform;

        stickyContainer.SetParent(_frame.SectionsRoot, false);

        if (first)
        {
            stickyContainer.SetAsFirstSibling();
        }
        else
        {
            stickyContainer.SetAsLastSibling();
        }

        stickyGroup.spacing = _layout.Spacing;
        stickyGroup.childControlWidth = true;
        stickyGroup.childControlHeight = true;
        stickyGroup.childForceExpandWidth = true;
        stickyGroup.childForceExpandHeight = false;

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            stickyObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        }
#endif

        return stickyContainer;
    }

    /// <summary>
    /// Sticky section of a vertical window: its elements sticking to the bottom are placed at the bottom of the window,
    /// below the scrolled sections, centered and shown and hidden with the section.
    /// From code: call it once the elements are stuck to the bottom (<see cref="UiSection.StickToBottom"/>).
    /// </summary>
    public void MoveFooterToBottom(UiSection section)
    {
        if (_layout.Direction != UiSectionsDirection.Vertical || !GetStickyContainer())
        {
            return;
        }

        if (!_bottomContainer)
        {
            var bottomObject = new GameObject("Bottom Sections", typeof(RectTransform));
            var bottomGroup = bottomObject.AddComponent<VerticalLayoutGroup>();

            _bottomContainer = (RectTransform) bottomObject.transform;
            _bottomContainer.SetParent(_frame.SectionsRoot, false);
            _bottomContainer.SetAsLastSibling();
            bottomGroup.spacing = _layout.Spacing;
            bottomGroup.childAlignment = TextAnchor.UpperCenter;
            bottomGroup.childControlWidth = true;
            bottomGroup.childControlHeight = true;
            bottomGroup.childForceExpandWidth = true;
            bottomGroup.childForceExpandHeight = false;

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                bottomObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            }
#endif
        }

        var footer = section.Footer;
        var footerGroup = footer.GetComponent<VerticalLayoutGroup>();

        var flow = section.GetComponentInChildren<UiFlowLayoutGroup>(true);
        var minWidth = flow ? flow.MinItemWidth : 0f;

        footer.SetParent(_bottomContainer, false);
        footerGroup.childAlignment = TextAnchor.UpperCenter;
        footerGroup.childForceExpandWidth = false;
        section.Attach(footer.gameObject);

        // Not stretched anymore: the elements without a preferred width keep the width they had in the section
        for (var i = 0; i < footer.childCount; i++)
        {
            var child = (RectTransform) footer.GetChild(i);

            if (LayoutUtility.GetPreferredWidth(child) > 0f)
            {
                continue;
            }

            var layoutElement = child.GetComponent<LayoutElement>();

            if (!layoutElement)
            {
                layoutElement = child.gameObject.AddComponent<LayoutElement>();
            }

            layoutElement.minWidth = minWidth;
        }
    }
}
