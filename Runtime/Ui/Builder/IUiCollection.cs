using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Data displayed by a <see cref="UiCollectionElement"/>: a list (entries added directly) or a dictionary
/// (entries added by choosing one of the keys not used yet in a grid of images and/or texts).
/// </summary>
public interface IUiCollection
{
    /// <summary>
    /// True: the add button opens a grid of the keys returned by <see cref="GetAddOptions"/>.
    /// False: the add button adds an entry directly (<see cref="Add"/> with -1).
    /// </summary>
    bool IsDictionary { get; }

    int Count { get; }

    /// <summary>
    /// Fills the line of the entry <paramref name="index"/> (key image, value slider...).
    /// </summary>
    void BuildRow(int index, UiCollectionRow row);

    /// <summary>
    /// Dictionary: keys that can still be added, one text and one image per option (a null/empty text = image only,
    /// null/empty layers = text only). An image can be made of several sprites drawn on top of each other.
    /// </summary>
    void GetAddOptions(List<UiText> texts, List<UiImageLayer[]> images);

    /// <summary>
    /// Adds an entry: index of the chosen option of <see cref="GetAddOptions"/>, -1 for a list.
    /// </summary>
    void Add(int optionIndex);

    void RemoveAt(int index);
}

/// <summary>
/// Line of a <see cref="UiCollectionElement"/>: elements placed side by side, built from the prefabs of <see cref="InterfaceData"/>.
/// </summary>
public class UiCollectionRow
{
    // Size in pixels of the square images of the lines
    public const float DefaultImageSize = 40f;
    // Font size of the symbol of the small buttons (e.g. "x"), relative to their size
    private const float CompactFontRatio = 0.6f;

    private readonly RectTransform _root;
    private readonly List<UiElement> _elements = new ();

    public RectTransform RectTransform => _root;
    public IReadOnlyList<UiElement> Elements => _elements;

    public UiCollectionRow(RectTransform root)
    {
        _root = root;
    }

    /// <summary>
    /// Square image (e.g. the key of a dictionary entry).
    /// </summary>
    public UiImageElement AddImage(Sprite sprite, float size = DefaultImageSize)
    {
        return AddImage(new[] { new UiImageLayer(sprite) }, size);
    }

    /// <summary>
    /// Square image made of several sprites drawn on top of each other (e.g. the color layers of a projectile).
    /// </summary>
    public UiImageElement AddImage(IReadOnlyList<UiImageLayer> layers, float size = DefaultImageSize)
    {
        var element = Add(InterfaceData.Asset.ImagePrefab, 0f);

        if (!element)
        {
            return null;
        }

        element.SetLabel(null);
        element.SetLayers(layers);
        element.SetSize(new Vector2(size, size));
        element.SetWidth(size);
        element.SetHeight(size);

        return element;
    }

    public UiLabelElement AddLabel(UiText text, float flexibleWidth = 1f)
    {
        var element = Add(InterfaceData.Asset.LabelPrefab, flexibleWidth);

        if (element)
        {
            element.SetLabel(text);
        }

        return element;
    }

    /// <summary>
    /// Slider without label, using the remaining width.
    /// </summary>
    public UiSliderElement AddSlider(Func<float> getter, Action<float> setter, float min = 0f, float max = 1f,
        UiValueFormat format = UiValueFormat.Percent, float step = 0.01f)
    {
        var element = Add(InterfaceData.Asset.SliderPrefab, 1f);

        if (!element)
        {
            return null;
        }

        element.SetLabel(null);
        element.Setup(min, max, format, step);
        element.Bind(getter, setter);

        return element;
    }

    /// <summary>
    /// Dropdown without label, using the remaining width. <paramref name="images"/> can be null.
    /// </summary>
    public UiDropdownElement AddDropdown(IList<UiText> options, IList<Sprite> images, Func<int> getter, Action<int> setter)
    {
        var element = Add(InterfaceData.Asset.DropdownPrefab, 1f);

        if (!element)
        {
            return null;
        }

        element.SetLabel(null);
        element.SetOptions(options, images);
        element.Bind(getter, setter);

        return element;
    }

    /// <summary>
    /// Checkbox with its label, using the remaining width.
    /// </summary>
    public UiToggleElement AddToggle(UiText label, Func<bool> getter, Action<bool> setter)
    {
        var element = Add(InterfaceData.Asset.TogglePrefab, 1f);

        if (!element)
        {
            return null;
        }

        element.SetLabel(label);
        element.Bind(getter, setter);

        return element;
    }

    /// <summary>
    /// Button of a fixed size with its text (e.g. an action on the line).
    /// </summary>
    public UiButtonElement AddButton(UiText text, Action onClick, Vector2 size)
    {
        var element = Add(InterfaceData.Asset.ButtonPrefab, 0f);

        if (!element)
        {
            return null;
        }

        element.SetLabel(text);
        element.SetSize(size);
        element.OnClick(onClick);

        return element;
    }

    public UiButtonElement AddButton(UiText text, Action onClick, float size = DefaultImageSize)
    {
        var element = Add(InterfaceData.Asset.ButtonPrefab, 0f);

        if (!element)
        {
            return null;
        }

        element.SetLabel(text);
        element.SetSquare(size);
        element.SetCompactLabel(size * CompactFontRatio);
        element.OnClick(onClick);

        return element;
    }

    /// <summary>
    /// Reads the bound values again.
    /// </summary>
    public void Refresh()
    {
        foreach (var element in _elements)
        {
            if (element)
            {
                element.Refresh();
            }
        }
    }

    private T Add<T>(T prefab, float flexibleWidth) where T : UiElement
    {
        if (!prefab)
        {
            Debug.LogError($"[UiCollectionRow] Missing prefab for {typeof(T).Name}, check InterfaceData");

            return null;
        }

        var element = UnityEngine.Object.Instantiate(prefab, _root, false);
        var layoutElement = element.GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = element.gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.flexibleWidth = flexibleWidth;
        element.name = prefab.name;
        _elements.Add(element);

        return element;
    }
}
