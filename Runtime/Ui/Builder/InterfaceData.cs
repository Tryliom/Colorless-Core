using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// References the base prefabs used by the UI builder (windows, sections and modular elements).
/// Loaded from Resources/Datas/InterfaceData.
/// Default prefabs can be generated with Tools > UI Builder > Generate Default Prefabs.
/// </summary>
[CreateAssetMenu(fileName = "InterfaceData", menuName = "ScriptableObjects/InterfaceData")]
public class InterfaceData : ScriptableObject
{
    public const string ResourcesPath = "Datas/InterfaceData";

    [Header("Containers")]
    public UiWindowFrame WindowFramePrefab;
    public UiSection SectionPrefab;
    [Tooltip("Used when the elements overflow the window or a section")]
    public UiScrollView ScrollViewPrefab;

    [Header("Window sizes (fraction of the canvas, 0-1)")]
    public Vector2 SmallSize = new (0.4f, 0.5f);
    public Vector2 MediumSize = new (0.6f, 0.7f);
    public Vector2 BigSize = new (0.85f, 0.9f);
    [Tooltip("Canvas size used when the window is not under a canvas, and by the editor preview canvas")]
    public Vector2 ReferenceResolution = new (1920f, 1080f);

    [Header("Editor preview canvas (same settings as the game canvas scaler)")]
    [Tooltip("Must match the game canvas, it scales the borders of the sliced sprites")]
    public float ReferencePixelsPerUnit = 1f;
    [Range(0f, 1f)]
    public float MatchWidthOrHeight = 1f;

    [Header("Elements")]
    public UiLabelElement LabelPrefab;
    public UiValueElement ValuePrefab;
    public UiButtonElement ButtonPrefab;
    public UiToggleElement TogglePrefab;
    public UiSliderElement SliderPrefab;
    public UiDropdownElement DropdownPrefab;
    public UiSearchElement SearchPrefab;
    public UiSeparatorElement SeparatorPrefab;
    public UiImageElement ImagePrefab;
    public UiCustomElement CustomPrefab;
    [Tooltip("List / dictionary editor (lines with a remove button, add button or key selector)")]
    public UiCollectionElement CollectionPrefab;
    [Tooltip("Element types declared outside of the core (e.g. game-specific elements), retrieved by type with GetExtraElement")]
    public List<UiElement> ExtraElementPrefabs = new ();

    [Header("Themes")]
    [Tooltip("Name of the default prefabs above in the theme selectors")]
    public string DefaultThemeName = "Color UI";
    [Tooltip("Other themes, selected by name in the windows: each one can replace the window frame, the section and any element prefab")]
    public List<UiTheme> Themes = new ();

    private static InterfaceData _asset;

    /// <summary>
    /// Singleton asset loaded from Resources.
    /// </summary>
    public static InterfaceData Asset
    {
        get
        {
            if (!_asset)
            {
                _asset = Resources.Load<InterfaceData>(ResourcesPath);
            }

            return _asset;
        }
    }

    /// <summary>
    /// Returns the fraction of the canvas used by a preset window size.
    /// </summary>
    public Vector2 GetSizeRatio(UiWindowSize size)
    {
        switch (size)
        {
            case UiWindowSize.Small:
                return SmallSize;
            case UiWindowSize.Big:
                return BigSize;
            default:
                return MediumSize;
        }
    }

    /// <summary>
    /// Prefab of <see cref="ExtraElementPrefabs"/> with the exact type <typeparamref name="T"/>, null when not registered.
    /// </summary>
    public T GetExtraElement<T>() where T : UiElement
    {
        foreach (var element in ExtraElementPrefabs)
        {
            if (element && element.GetType() == typeof(T))
            {
                return (T) element;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds or replaces the prefab of <see cref="ExtraElementPrefabs"/> with the type of <paramref name="prefab"/>.
    /// </summary>
    public void SetExtraElement(UiElement prefab)
    {
        if (!prefab)
        {
            return;
        }

        for (var i = 0; i < ExtraElementPrefabs.Count; i++)
        {
            if (ExtraElementPrefabs[i] && ExtraElementPrefabs[i].GetType() == prefab.GetType())
            {
                ExtraElementPrefabs[i] = prefab;

                return;
            }
        }

        ExtraElementPrefabs.Add(prefab);
    }

    /// <summary>
    /// Theme named <paramref name="name"/>, null for the default theme (empty name) or an unknown theme.
    /// </summary>
    public UiTheme GetTheme(string name)
    {
        if (string.IsNullOrEmpty(name) || name == DefaultThemeName || name == UiTheme.NoneName)
        {
            return null;
        }

        foreach (var theme in Themes)
        {
            if (theme != null && theme.Name == name)
            {
                return theme;
            }
        }

        return null;
    }

    /// <summary>
    /// Window frame of <paramref name="theme"/>, or the default one when the theme does not define it.
    /// </summary>
    public UiWindowFrame GetWindowFrame(string theme)
    {
        var themeData = GetTheme(theme);

        return themeData != null && themeData.WindowFrame ? themeData.WindowFrame : WindowFramePrefab;
    }

    /// <summary>
    /// Section of <paramref name="theme"/>, or the default one when the theme does not define it.
    /// </summary>
    public UiSection GetSection(string theme)
    {
        var themeData = GetTheme(theme);

        return themeData != null && themeData.Section ? themeData.Section : SectionPrefab;
    }

    /// <summary>
    /// Element prefab of <paramref name="theme"/> with the type of <paramref name="defaultPrefab"/>,
    /// or <paramref name="defaultPrefab"/> when the theme does not define it.
    /// </summary>
    public T GetElement<T>(T defaultPrefab, string theme) where T : UiElement
    {
        var themeData = GetTheme(theme);

        if (themeData == null || !defaultPrefab)
        {
            return defaultPrefab;
        }

        var themed = themeData.GetElement(defaultPrefab.GetType()) as T;

        return themed ? themed : defaultPrefab;
    }

    /// <summary>
    /// Fills <paramref name="names"/> with the themes defining a prefab for <paramref name="target"/>
    /// (<paramref name="elementType"/> for the elements). The default theme is not included.
    /// </summary>
    public void GetThemeNames(UiThemeTarget target, Type elementType, List<string> names)
    {
        names.Clear();

        foreach (var theme in Themes)
        {
            if (theme != null && !string.IsNullOrEmpty(theme.Name) && theme.Name != DefaultThemeName && theme.Name != UiTheme.NoneName &&
                !names.Contains(theme.Name) && theme.Defines(target, elementType))
            {
                names.Add(theme.Name);
            }
        }
    }
}
