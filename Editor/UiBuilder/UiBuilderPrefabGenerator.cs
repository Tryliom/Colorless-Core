using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Generates the default UI builder prefabs (based on the existing game UI) and the InterfaceData asset referencing them.
/// "Generate" never overwrites existing prefabs, "Regenerate" rebuilds them (GUIDs and references are kept).
/// Objects are built in a preview scene: the opened scenes are never modified.
/// </summary>
public static class UiBuilderPrefabGenerator
{
    public const string PackageRoot = "Packages/com.tryliom.colorless-core/Runtime";
    public const string PrefabFolder = PackageRoot + "/Resources/Ui/Builder";
    public const string DataPath = PackageRoot + "/Resources/" + InterfaceData.ResourcesPath + ".asset";

    // Base UI of the core used as reference
    private const string FontPath = PackageRoot + "/Textures/Ui/Fonts/Retro Gaming SDF.asset";
    // Icons of the <sprite=id> tags (Icon.ToSpriteString)
    private const string IconsSpriteAssetPath = PackageRoot + "/Textures/Ui/Icons/icons.asset";
    private const string ButtonPrefabPath = PackageRoot + "/Resources/Ui/Buttons/Button.prefab";
    private const string TogglePrefabPath = PackageRoot + "/Resources/Ui/Settings/Toggle.prefab";
    private const string SliderPrefabPath = PackageRoot + "/Resources/Ui/Settings/Slider.prefab";
    private const string DropdownPrefabPath = PackageRoot + "/Resources/Ui/Settings/Dropdown.prefab";
    private const string PanelSpritePath = PackageRoot + "/Textures/Ui/display_panel2.png";
    private const string PanelSpriteName = "display_panel2";
    private const string WhiteThemeName = "White UI";
    private const string WhitePanelSpritePath = PackageRoot + "/Textures/Ui/display_panel_simple.png";
    private const string WhitePanelSpriteName = "display_panel_simple";
    private const string ScrollHandleSpritePath = PackageRoot + "/Textures/Ui/display_panel_simple.png";
    private const string ScrollHandleSpriteName = "display_panel_simple";

    // Values taken from the settings menu
    private const float LabelFontSize = 22f;
    private const float LabelFontMin = 12f;
    private const float TitleFontSize = 30f;
    private const float WindowTitleFontSize = 40f;
    private const float ButtonHeight = 50f;
    private const float ToggleHeight = 40f;
    private const float SliderHeight = 75f;
    private const float ScrollSensitivity = 6f;
    private const float DropdownScrollSensitivity = 2f;
    private const float SearchLabelWidth = 0.3f;
    private const float SearchTextPadding = 12f;
    private const float SearchClearWidth = 40f;
    private static readonly Color SearchBackgroundColor = new (0f, 0f, 0f, 0.6f);
    private static readonly Color SearchPlaceholderColor = new (1f, 1f, 1f, 0.45f);
    private static readonly Color CollectionBackgroundColor = new (0f, 0f, 0f, 0.35f);
    private const float CollectionSpacing = 6f;
    private const float CollectionRowSpacing = 2f;
    private const int CollectionPadding = 8;

    private static TMP_FontAsset _font;
    private static TMP_SpriteAsset _icons;

    /// <summary>
    /// Called during the generation to create the prefabs of element types declared outside of the core
    /// (InterfaceData, preview scene, overwrite), e.g. with <see cref="GetOrCreate{T}"/> and <see cref="InterfaceData.SetExtraElement"/>.
    /// </summary>
    public static event Action<InterfaceData, Scene, bool> GeneratingExtraPrefabs;

    [MenuItem("Tools/UI Builder/Generate Default Prefabs")]
    public static void Generate()
    {
        Generate(false);
    }

    [MenuItem("Tools/UI Builder/Regenerate Default Prefabs (Overwrite)")]
    private static void Regenerate()
    {
        if (EditorUtility.DisplayDialog("Regenerate UI prefabs", $"Overwrite every prefab in {PrefabFolder}?", "Overwrite", "Cancel"))
        {
            Generate(true);
        }
    }

    public static void Generate(bool overwrite)
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(DataPath.Substring(0, DataPath.LastIndexOf('/')));

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        _icons = GetIconsSpriteAsset();

        var data = AssetDatabase.LoadAssetAtPath<InterfaceData>(DataPath);

        if (!data)
        {
            data = ScriptableObject.CreateInstance<InterfaceData>();
            AssetDatabase.CreateAsset(data, DataPath);
        }

        var scene = EditorSceneManager.NewPreviewScene();

        try
        {
            data.LabelPrefab = GetOrCreate(data.LabelPrefab, "UiLabel", scene, CreateLabel, overwrite);
            data.ValuePrefab = GetOrCreate(data.ValuePrefab, "UiValue", scene, CreateValue, overwrite);
            data.ButtonPrefab = GetOrCreate(data.ButtonPrefab, "UiButton", scene, CreateButton, overwrite);
            data.TogglePrefab = GetOrCreate(data.TogglePrefab, "UiToggle", scene, CreateToggle, overwrite);
            data.SliderPrefab = GetOrCreate(data.SliderPrefab, "UiSlider", scene, CreateSlider, overwrite);
            data.DropdownPrefab = GetOrCreate(data.DropdownPrefab, "UiDropdown", scene, CreateDropdown, overwrite);
            data.SearchPrefab = GetOrCreate(data.SearchPrefab, "UiSearch", scene, CreateSearch, overwrite);
            data.SeparatorPrefab = GetOrCreate(data.SeparatorPrefab, "UiSeparator", scene, CreateSeparator, overwrite);
            data.ImagePrefab = GetOrCreate(data.ImagePrefab, "UiImage", scene, CreateImage, overwrite);
            data.CustomPrefab = GetOrCreate(data.CustomPrefab, "UiCustom", scene, CreateCustom, overwrite);
            data.CollectionPrefab = GetOrCreate(data.CollectionPrefab, "UiCollection", scene, CreateCollection, overwrite);
            data.ScrollViewPrefab = GetOrCreate(data.ScrollViewPrefab, "UiScrollView", scene, CreateScrollView, overwrite);
            data.SectionPrefab = GetOrCreate(data.SectionPrefab, "UiSection", scene, CreateSection, overwrite);
            data.WindowFramePrefab = GetOrCreate(data.WindowFramePrefab, "UiWindowFrame", scene, CreateWindowFrame, overwrite);

            var whiteTheme = GetOrAddTheme(data, WhiteThemeName);

            if (!whiteTheme.WindowFrame || overwrite)
            {
                var sprite = LoadSprite(WhitePanelSpritePath, WhitePanelSpriteName);

                whiteTheme.WindowFrame = CreateFrameVariant(data.WindowFramePrefab, "UiWindowFrameWhite", sprite, scene, overwrite);
            }

            GeneratingExtraPrefabs?.Invoke(data, scene, overwrite);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        Selection.activeObject = data;
        Debug.Log($"[UI Builder] Default prefabs ready in {PrefabFolder}, InterfaceData at {DataPath}", data);
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        var separator = path.LastIndexOf('/');
        var parent = path.Substring(0, separator);

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }

    /// <summary>
    /// Theme of <paramref name="data"/> named <paramref name="name"/>, added when missing.
    /// </summary>
    public static UiTheme GetOrAddTheme(InterfaceData data, string name)
    {
        foreach (var theme in data.Themes)
        {
            if (theme != null && theme.Name == name)
            {
                return theme;
            }
        }

        var newTheme = new UiTheme { Name = name };

        data.Themes.Add(newTheme);

        return newTheme;
    }

    /// <summary>
    /// Prefab variant of <paramref name="basePrefab"/> with another background sprite: it follows the changes of the base frame.
    /// </summary>
    public static UiWindowFrame CreateFrameVariant(UiWindowFrame basePrefab, string name, Sprite sprite, Scene scene, bool overwrite)
    {
        var path = $"{PrefabFolder}/{name}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<UiWindowFrame>(path);

        if (existing && !overwrite)
        {
            return existing;
        }

        var instance = (GameObject) PrefabUtility.InstantiatePrefab(basePrefab.gameObject, scene);

        instance.name = name;

        if (sprite)
        {
            instance.GetComponent<Image>().sprite = sprite;
        }

        // Saving an instance of a prefab creates a variant
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);

        Object.DestroyImmediate(instance);

        return prefab.GetComponent<UiWindowFrame>();
    }

    private static T GetOrCreate<T>(T current, string name, Scene scene, Func<Scene, GameObject> create, bool overwrite) where T : Component
    {
        return GetOrCreate(current, PrefabFolder, name, scene, create, overwrite);
    }

    /// <summary>
    /// Returns <paramref name="current"/> or the prefab saved at <paramref name="folder"/>/<paramref name="name"/>,
    /// created with <paramref name="create"/> when missing or when <paramref name="overwrite"/> is set.
    /// </summary>
    public static T GetOrCreate<T>(T current, string folder, string name, Scene scene, Func<Scene, GameObject> create, bool overwrite) where T : Component
    {
        EnsureFolder(folder);

        var path = $"{folder}/{name}.prefab";

        if (!overwrite)
        {
            if (current)
            {
                return current;
            }

            var existing = AssetDatabase.LoadAssetAtPath<T>(path);

            if (existing)
            {
                return existing;
            }
        }

        var root = create(scene);

        root.name = name;

        // Saving on the same path keeps the asset GUID, so references to the prefab stay valid
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);

        Object.DestroyImmediate(root);

        return prefab.GetComponent<T>();
    }

    private static Sprite LoadSprite(string path, string name)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(path);

        foreach (var asset in assets)
        {
            if (asset is Sprite sprite && sprite.name == name)
            {
                return sprite;
            }
        }

        return null;
    }

    /// <summary>
    /// Instantiates a prefab as a nested prefab (kept linked to the original design).
    /// </summary>
    public static T InstantiateNested<T>(string path, Transform parent) where T : Component
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var instance = (GameObject) PrefabUtility.InstantiatePrefab(prefab, parent);

        return instance.GetComponent<T>();
    }

    private static void RemoveLocalizeEvents(GameObject root)
    {
        var events = root.GetComponentsInChildren<LocalizeStringEvent>(true);

        foreach (var localizeEvent in events)
        {
            Object.DestroyImmediate(localizeEvent);
        }
    }

    private static void ApplyAutoSize(TMP_Text text, float size, float min, float max)
    {
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
    }

    // ---------- Prefab builders (based on the existing game UI) ----------

    private static GameObject CreateLabel(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, 40f), 40f);
        var text = root.AddComponent<TextMeshProUGUI>();

        SetupText(text, "Label", TextAlignmentOptions.Left);
        ApplyAutoSize(text, LabelFontSize, LabelFontMin, LabelFontSize);

        var element = root.AddComponent<UiLabelElement>();

        SetReference(element, "_label", text);

        return root;
    }

    /// <summary>
    /// Name on the left, value on the right. The root is a transparent raycast target (hover explanations).
    /// </summary>
    private static GameObject CreateValue(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, 40f), 40f);
        var raycast = root.AddComponent<Image>();

        raycast.color = Color.clear;

        var label = CreateText(root.transform, "Text", TextAlignmentOptions.Left);
        var value = CreateText(root.transform, "Value", TextAlignmentOptions.Right);

        ApplyAutoSize(label, LabelFontSize, LabelFontMin, LabelFontSize);
        ApplyAutoSize(value, LabelFontSize, LabelFontMin, LabelFontSize);
        label.rectTransform.anchorMax = new Vector2(0.7f, 1f);
        value.rectTransform.anchorMin = new Vector2(0.7f, 0f);
        label.raycastTarget = false;
        value.raycastTarget = false;

        var element = root.AddComponent<UiValueElement>();

        SetReference(element, "_label", label);
        SetReference(element, "_value", value);

        return root;
    }

    /// <summary>
    /// Image placed in the element with an alignment, sized by the element (sprite size by default).
    /// </summary>
    private static GameObject CreateImage(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(100f, 100f), 100f);
        var imageObject = new GameObject("Image", typeof(RectTransform));
        var image = imageObject.AddComponent<Image>();

        imageObject.transform.SetParent(root.transform, false);
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = new Vector2(100f, 100f);

        var element = root.AddComponent<UiImageElement>();

        SetReference(element, "_image", image);

        return root;
    }

    /// <summary>
    /// Empty space holding the instance of any UI prefab in a stretched content.
    /// </summary>
    private static GameObject CreateCustom(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(100f, 100f), -1f);
        var content = new GameObject("Content", typeof(RectTransform));

        Attach(content, root.transform, Vector2.zero, Vector2.one);

        var element = root.AddComponent<UiCustomElement>();

        SetReference(element, "_content", content.transform);

        return root;
    }

    /// <summary>
    /// Nested instance of the game button prefab, stretched in the element.
    /// </summary>
    private static GameObject CreateButton(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(300f, ButtonHeight), ButtonHeight);
        var button = InstantiateNested<Button>(ButtonPrefabPath, root.transform);

        Attach(button.gameObject, root.transform, Vector2.zero, Vector2.one);

        // The game button prefab is scaled x2
        button.transform.localScale = Vector3.one;

        // The game button uses Sprites-Default, which ignores the RectMask2D of the scroll views
        button.image.material = null;

        var element = root.AddComponent<UiButtonElement>();

        SetReference(element, "_label", button.GetComponentInChildren<TextMeshProUGUI>(true));
        SetReference(element, "_button", button);
        AddButtonIcon(element, button);

        return root;
    }

    /// <summary>
    /// Adds the optional icon image of a button element (hidden until a sprite is set).
    /// </summary>
    public static void AddButtonIcon(UiButtonElement element, Button button)
    {
        var iconObject = new GameObject("Icon", typeof(RectTransform));
        var icon = iconObject.AddComponent<Image>();

        Attach(iconObject, button.transform, Vector2.zero, Vector2.one);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        iconObject.SetActive(false);
        SetReference(element, "_icon", icon);
    }

    /// <summary>
    /// Label + nested instance of the game toggle prefab, as in the General settings.
    /// </summary>
    private static GameObject CreateToggle(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, ToggleHeight), ToggleHeight);
        var canvasGroup = root.AddComponent<CanvasGroup>();
        var label = CreateText(root.transform, "Text", TextAlignmentOptions.Left);

        ApplyAutoSize(label, LabelFontSize, LabelFontMin, LabelFontSize);
        label.rectTransform.anchorMax = new Vector2(0.9f, 1f);

        var toggle = InstantiateNested<ToggleButton>(TogglePrefabPath, root.transform);
        var toggleRect = (RectTransform) toggle.transform;

        toggleRect.anchorMin = new Vector2(1f, 0.5f);
        toggleRect.anchorMax = new Vector2(1f, 0.5f);
        toggleRect.pivot = new Vector2(1f, 0.5f);
        toggleRect.sizeDelta = new Vector2(30f, 30f);
        toggleRect.anchoredPosition = new Vector2(-1f, 0f);

        var element = root.AddComponent<UiToggleElement>();

        SetReference(element, "_label", label);
        SetReference(element, "_toggle", toggle);
        SetReference(element, "_eventTrigger", toggle.GetComponent<EventTrigger>());
        SetReference(element, "_canvasGroup", canvasGroup);

        return root;
    }

    /// <summary>
    /// Unpacked copy of the game slider prefab. Its value text becomes an editable input field.
    /// </summary>
    private static GameObject CreateSlider(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(500f, SliderHeight), SliderHeight);
        var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SliderPrefabPath);
        var source = (GameObject) PrefabUtility.InstantiatePrefab(sourcePrefab, root.transform);

        PrefabUtility.UnpackPrefabInstance(source, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        // Move the slider children into the root (keeping their anchors), then remove the source container
        var sourceRect = (RectTransform) source.transform;

        sourceRect.anchorMin = Vector2.zero;
        sourceRect.anchorMax = Vector2.one;
        sourceRect.offsetMin = Vector2.zero;
        sourceRect.offsetMax = Vector2.zero;

        for (var i = source.transform.childCount - 1; i >= 0; i--)
        {
            source.transform.GetChild(i).SetParent(root.transform, false);
        }

        Object.DestroyImmediate(source);

        // The label is set by the builder, not by a fixed localized entry
        RemoveLocalizeEvents(root);

        var label = root.transform.Find("Text").GetComponent<TextMeshProUGUI>();
        var slider = root.GetComponentInChildren<Slider>(true);
        var inputField = ConvertToInputField(root.transform.Find("Value").gameObject);
        var element = root.AddComponent<UiSliderElement>();

        SetReference(element, "_label", label);
        SetReference(element, "_slider", slider);
        SetReference(element, "_inputField", inputField);

        return root;
    }

    /// <summary>
    /// Turns a TMP text into an input field keeping the exact same text settings.
    /// </summary>
    private static TMP_InputField ConvertToInputField(GameObject valueObject)
    {
        var original = valueObject.GetComponent<TextMeshProUGUI>();
        var textObject = new GameObject("Text", typeof(RectTransform));

        textObject.transform.SetParent(valueObject.transform, false);
        Stretch((RectTransform) textObject.transform, Vector2.zero);

        var text = textObject.AddComponent<TextMeshProUGUI>();

        EditorUtility.CopySerialized(original, text);
        Object.DestroyImmediate(original);

        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = true;

        // Transparent click area
        var hitArea = valueObject.AddComponent<Image>();

        hitArea.color = Color.clear;
        valueObject.AddComponent<RectMask2D>();

        var inputField = valueObject.AddComponent<TMP_InputField>();

        inputField.transition = Selectable.Transition.None;
        inputField.targetGraphic = hitArea;
        inputField.textViewport = (RectTransform) valueObject.transform;
        inputField.textComponent = text;
        inputField.fontAsset = text.font;
        inputField.pointSize = text.fontSize;
        inputField.contentType = TMP_InputField.ContentType.Standard;
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.characterLimit = 8;

        return inputField;
    }

    private static GameObject CreateSection(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, 200f), -1f);
        var rootGroup = root.AddComponent<VerticalLayoutGroup>();

        SetupGroup(rootGroup, 8f);
        rootGroup.padding = new RectOffset(8, 8, 8, 8);

        // Same text settings as the slider names of the settings menu
        var title = CreateText(root.transform, "Title", TextAlignmentOptions.Center);

        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 45f;

        var content = new GameObject("Content", typeof(RectTransform));

        content.transform.SetParent(root.transform, false);
        SetupGroup(content.AddComponent<VerticalLayoutGroup>(), 10f);

        var section = root.AddComponent<UiSection>();

        SetReference(section, "_title", title);
        SetReference(section, "_content", content.transform);

        return root;
    }

    private static GameObject CreateWindowFrame(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(800f, 600f), -1f);
        var background = root.AddComponent<Image>();

        // Same panel as the settings menu pages
        background.sprite = LoadSprite(PanelSpritePath, PanelSpriteName);
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 0.5f;
        background.color = Color.white;

        var title = CreateText(root.transform, "Title", TextAlignmentOptions.Center);
        var titleRect = title.rectTransform;

        title.text = "Window";
        title.fontSize = WindowTitleFontSize;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = Vector2.one;
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(-32f, 60f);
        titleRect.anchoredPosition = new Vector2(0f, -10f);

        var sectionsRoot = new GameObject("SectionsRoot", typeof(RectTransform));
        var sectionsRect = (RectTransform) sectionsRoot.transform;

        sectionsRect.SetParent(root.transform, false);
        sectionsRect.anchorMin = Vector2.zero;
        sectionsRect.anchorMax = Vector2.one;
        sectionsRect.offsetMin = new Vector2(16f, 16f);
        sectionsRect.offsetMax = new Vector2(-16f, -80f);

        var frame = root.AddComponent<UiWindowFrame>();

        SetReference(frame, "_title", title);
        SetReference(frame, "_sectionsRoot", sectionsRect);

        return root;
    }

    /// <summary>
    /// Vertical scroll view with the same settings and scrollbar as the settings menu pages.
    /// </summary>
    private static GameObject CreateScrollView(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, 300f), -1f);
        var scrollRect = root.AddComponent<ScrollRect>();

        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.elasticity = 0.1f;
        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.135f;
        scrollRect.scrollSensitivity = ScrollSensitivity;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        scrollRect.verticalScrollbarSpacing = 12f;

        // Viewport: transparent graphic to receive the mouse wheel everywhere, clipped by a RectMask2D
        var viewport = new GameObject("Viewport", typeof(RectTransform));
        var viewportRect = (RectTransform) viewport.transform;

        viewportRect.SetParent(root.transform, false);
        Stretch(viewportRect, Vector2.zero);
        viewportRect.pivot = new Vector2(0f, 1f);
        viewport.AddComponent<Image>().color = Color.clear;
        viewport.AddComponent<RectMask2D>();

        var content = new GameObject("Content", typeof(RectTransform));
        var contentRect = (RectTransform) content.transform;

        contentRect.SetParent(viewportRect, false);
        UiScrollView.ConfigureContent(contentRect);

        // Scrollbar
        var scrollbarObject = new GameObject("Scrollbar Vertical", typeof(RectTransform));
        var scrollbarRect = (RectTransform) scrollbarObject.transform;

        scrollbarRect.SetParent(root.transform, false);
        scrollbarRect.anchorMin = new Vector2(1f, 0f);
        scrollbarRect.anchorMax = Vector2.one;
        scrollbarRect.pivot = new Vector2(1f, 0f);
        scrollbarRect.sizeDelta = new Vector2(20f, -17f);
        scrollbarRect.anchoredPosition = Vector2.zero;

        var scrollbarBackground = scrollbarObject.AddComponent<Image>();

        // Same framed sprite as the handle, like the game scroll views (ScrollableContent)
        scrollbarBackground.sprite = LoadSprite(ScrollHandleSpritePath, ScrollHandleSpriteName);
        scrollbarBackground.type = Image.Type.Sliced;
        scrollbarBackground.pixelsPerUnitMultiplier = 1f;
        // Darker than the handle so the handle stands out
        scrollbarBackground.color = new Color(0.35f, 0.35f, 0.35f, 1f);

        var slidingArea = new GameObject("Sliding Area", typeof(RectTransform));
        var slidingRect = (RectTransform) slidingArea.transform;

        slidingRect.SetParent(scrollbarRect, false);
        Stretch(slidingRect, Vector2.zero);
        slidingRect.sizeDelta = new Vector2(-20f, -20f);

        var handle = new GameObject("Handle", typeof(RectTransform));
        var handleRect = (RectTransform) handle.transform;
        var handleImage = handle.AddComponent<Image>();

        handleRect.SetParent(slidingRect, false);
        handleRect.sizeDelta = new Vector2(20f, 20f);
        handleImage.sprite = LoadSprite(ScrollHandleSpritePath, ScrollHandleSpriteName);
        handleImage.type = Image.Type.Sliced;
        handleImage.pixelsPerUnitMultiplier = 2f;

        var scrollbar = scrollbarObject.AddComponent<Scrollbar>();

        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handleRect;
        scrollbar.targetGraphic = handleImage;
        scrollbarBackground.raycastTarget = true;

        scrollRect.viewport = viewportRect;
        scrollRect.content = contentRect;
        scrollRect.verticalScrollbar = scrollbar;

        var scrollView = root.AddComponent<UiScrollView>();

        SetReference(scrollView, "_scrollRect", scrollRect);

        return root;
    }

    /// <summary>
    /// Label + nested instance of the game dropdown prefab, as the Language row of the General settings.
    /// </summary>
    private static GameObject CreateDropdown(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, ToggleHeight), ToggleHeight);
        var label = CreateText(root.transform, "Text", TextAlignmentOptions.Left);

        ApplyAutoSize(label, LabelFontSize, LabelFontMin, LabelFontSize);
        label.rectTransform.anchorMax = new Vector2(0.5f, 1f);

        var dropdown = InstantiateNested<TMP_Dropdown>(DropdownPrefabPath, root.transform);
        var dropdownRect = (RectTransform) dropdown.transform;

        dropdownRect.anchorMin = new Vector2(0.55f, 0f);
        dropdownRect.anchorMax = Vector2.one;
        dropdownRect.offsetMin = Vector2.zero;
        dropdownRect.offsetMax = Vector2.zero;
        ConfigureList(dropdown);

        var element = root.AddComponent<UiDropdownElement>();

        SetReference(element, "_label", label);
        SetReference(element, "_dropdown", dropdown);

        return root;
    }

    /// <summary>
    /// Optional label on the left, then a dark panel holding the text field (placeholder + text) and a clear button on its right.
    /// </summary>
    private static GameObject CreateSearch(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, ToggleHeight), ToggleHeight);
        var label = CreateText(root.transform, "Text", TextAlignmentOptions.Left);

        ApplyAutoSize(label, LabelFontSize, LabelFontMin, LabelFontSize);
        label.rectTransform.anchorMax = new Vector2(SearchLabelWidth, 1f);

        // Field panel, the input field target graphic
        var fieldObject = new GameObject("Field", typeof(RectTransform));

        Attach(fieldObject, root.transform, Vector2.zero, Vector2.one);

        var background = fieldObject.AddComponent<Image>();

        background.sprite = LoadSprite(WhitePanelSpritePath, WhitePanelSpriteName);
        background.type = Image.Type.Sliced;
        background.color = SearchBackgroundColor;

        // Text area masking the text when it overflows, leaving space for the clear button
        var areaObject = new GameObject("Text Area", typeof(RectTransform));
        var area = (RectTransform) areaObject.transform;

        Attach(areaObject, fieldObject.transform, Vector2.zero, Vector2.one);
        area.offsetMin = new Vector2(SearchTextPadding, 0f);
        area.offsetMax = new Vector2(-SearchClearWidth, 0f);
        areaObject.AddComponent<RectMask2D>();

        var placeholder = CreateText(area, "Placeholder", TextAlignmentOptions.Left);

        placeholder.text = "Search...";
        placeholder.fontSize = LabelFontSize;
        placeholder.fontStyle = FontStyles.Italic;
        placeholder.color = SearchPlaceholderColor;

        var text = CreateText(area, "Text", TextAlignmentOptions.Left);

        text.text = string.Empty;
        text.fontSize = LabelFontSize;

        var inputField = fieldObject.AddComponent<TMP_InputField>();

        inputField.transition = Selectable.Transition.None;
        inputField.targetGraphic = background;
        inputField.textViewport = area;
        inputField.textComponent = text;
        inputField.placeholder = placeholder;
        inputField.fontAsset = text.font;
        inputField.pointSize = LabelFontSize;
        inputField.contentType = TMP_InputField.ContentType.Standard;
        inputField.lineType = TMP_InputField.LineType.SingleLine;
        inputField.characterLimit = 32;

        // Clear button on the right of the field
        var clearObject = new GameObject("Clear", typeof(RectTransform));
        var clearRect = (RectTransform) clearObject.transform;

        Attach(clearObject, fieldObject.transform, new Vector2(1f, 0f), Vector2.one);
        clearRect.offsetMin = new Vector2(-SearchClearWidth, 0f);

        var clearHitArea = clearObject.AddComponent<Image>();

        clearHitArea.color = Color.clear;

        var clearButton = clearObject.AddComponent<Button>();

        clearButton.transition = Selectable.Transition.None;
        clearButton.targetGraphic = clearHitArea;

        var clearText = CreateText(clearRect, "Label", TextAlignmentOptions.Center);

        clearText.text = "x";
        clearText.fontSize = LabelFontSize;

        var element = root.AddComponent<UiSearchElement>();

        SetReference(element, "_label", label);
        SetReference(element, "_inputField", inputField);
        SetReference(element, "_placeholder", placeholder);
        SetReference(element, "_field", (RectTransform) fieldObject.transform);
        SetReference(element, "_clearButton", clearButton);

        return root;
    }

    /// <summary>
    /// The mask of the settings dropdown list has its image disabled, so it does not mask the options of a long list.
    /// Also scrolls the list faster.
    /// </summary>
    public static void ConfigureList(TMP_Dropdown dropdown)
    {
        if (!dropdown.template)
        {
            return;
        }

        var scrollRect = dropdown.template.GetComponent<ScrollRect>();

        if (scrollRect)
        {
            scrollRect.scrollSensitivity = DropdownScrollSensitivity;
        }

        var masks = dropdown.template.GetComponentsInChildren<Mask>(true);

        foreach (var mask in masks)
        {
            var graphic = mask.GetComponent<Graphic>();

            if (graphic)
            {
                graphic.enabled = true;
            }
        }
    }

    /// <summary>
    /// List / dictionary editor: header (name and count), lines (filled at runtime) and a footer holding the add button.
    /// The height follows its content.
    /// </summary>
    private static GameObject CreateCollection(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, 100f), -1f);
        var background = root.AddComponent<Image>();

        background.sprite = LoadSprite(WhitePanelSpritePath, WhitePanelSpriteName);
        background.type = Image.Type.Sliced;
        background.color = CollectionBackgroundColor;
        background.raycastTarget = false;

        var group = root.AddComponent<VerticalLayoutGroup>();

        SetupGroup(group, CollectionSpacing);
        group.padding = new RectOffset(CollectionPadding, CollectionPadding, CollectionPadding, CollectionPadding);

        // Header: name on the left, number of entries on the right
        var header = new GameObject("Header", typeof(RectTransform));

        header.transform.SetParent(root.transform, false);

        var headerLayout = header.AddComponent<LayoutElement>();

        headerLayout.preferredHeight = ToggleHeight;
        headerLayout.minHeight = ToggleHeight;

        var label = CreateText(header.transform, "Text", TextAlignmentOptions.Left);
        var count = CreateText(header.transform, "Count", TextAlignmentOptions.Right);

        ApplyAutoSize(label, LabelFontSize, LabelFontMin, LabelFontSize);
        ApplyAutoSize(count, LabelFontSize, LabelFontMin, LabelFontSize);
        label.rectTransform.anchorMax = new Vector2(0.8f, 1f);
        count.rectTransform.anchorMin = new Vector2(0.8f, 0f);
        count.text = "0";

        var rows = new GameObject("Rows", typeof(RectTransform));

        rows.transform.SetParent(root.transform, false);
        SetupGroup(rows.AddComponent<VerticalLayoutGroup>(), CollectionRowSpacing);

        // Footer: add button (list) or key selector (dictionary), on the right
        var footer = new GameObject("Footer", typeof(RectTransform));

        footer.transform.SetParent(root.transform, false);

        var footerGroup = footer.AddComponent<HorizontalLayoutGroup>();

        footerGroup.childAlignment = TextAnchor.MiddleRight;
        footerGroup.childControlWidth = true;
        footerGroup.childControlHeight = true;
        footerGroup.childForceExpandWidth = false;
        footerGroup.childForceExpandHeight = false;

        var footerLayout = footer.AddComponent<LayoutElement>();

        footerLayout.minHeight = ToggleHeight;

        var element = root.AddComponent<UiCollectionElement>();

        SetReference(element, "_label", label);
        SetReference(element, "_count", count);
        SetReference(element, "_rows", rows.transform);
        SetReference(element, "_footer", footer.transform);

        return root;
    }

    /// <summary>
    /// Optional title at the top and a line at the bottom, placed by <see cref="UiSeparatorElement"/>.
    /// </summary>
    private static GameObject CreateSeparator(Scene scene)
    {
        var root = CreateRoot(scene, new Vector2(400f, 40f), 40f);
        var title = CreateText(root.transform, "Title", TextAlignmentOptions.BottomLeft);

        ApplyAutoSize(title, LabelFontSize, LabelFontMin, LabelFontSize);

        var lineObject = new GameObject("Line", typeof(RectTransform));

        lineObject.transform.SetParent(root.transform, false);

        var line = lineObject.AddComponent<Image>();

        line.color = new Color(1f, 1f, 1f, 0.5f);
        line.raycastTarget = false;

        var element = root.AddComponent<UiSeparatorElement>();

        SetReference(element, "_label", title);
        SetReference(element, "_line", line);

        return root;
    }

    // ---------- Helpers ----------

    public static TMP_SpriteAsset GetIconsSpriteAsset()
    {
        return AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(IconsSpriteAssetPath);
    }

    /// <summary>
    /// Creates a root object directly in the preview scene, with an optional fixed preferred height.
    /// </summary>
    public static GameObject CreateRoot(Scene scene, Vector2 size, float preferredHeight)
    {
        var root = new GameObject("Root", typeof(RectTransform));

        SceneManager.MoveGameObjectToScene(root, scene);
        ((RectTransform) root.transform).sizeDelta = size;

        if (preferredHeight > 0f)
        {
            var layoutElement = root.AddComponent<LayoutElement>();

            layoutElement.preferredHeight = preferredHeight;
            layoutElement.minHeight = preferredHeight;
        }

        return root;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, TextAlignmentOptions alignment)
    {
        var textObject = new GameObject(name, typeof(RectTransform));

        textObject.transform.SetParent(parent, false);
        Stretch((RectTransform) textObject.transform, Vector2.zero);

        var text = textObject.AddComponent<TextMeshProUGUI>();

        SetupText(text, name, alignment);

        return text;
    }

    /// <summary>
    /// Applies the game font (with its atlas material) and the default title size.
    /// </summary>
    private static void SetupText(TextMeshProUGUI text, string content, TextAlignmentOptions alignment)
    {
        if (_font)
        {
            text.font = _font;
            text.fontSharedMaterial = _font.material;
        }

        if (_icons)
        {
            text.spriteAsset = _icons;
        }

        text.text = content;
        text.fontSize = TitleFontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }

    private static void SetupGroup(HorizontalOrVerticalLayoutGroup group, float spacing)
    {
        group.spacing = spacing;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
    }

    private static void Attach(GameObject child, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var rect = (RectTransform) child.transform;

        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rect, Vector2 padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = padding;
        rect.offsetMax = -padding;
    }

    public static void SetReference(Object target, string propertyName, Object value)
    {
        var serializedObject = new SerializedObject(target);

        serializedObject.FindProperty(propertyName).objectReferenceValue = value;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }
}
