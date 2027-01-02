using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// List or dictionary editor, styled like the lists of the inspector: a header (name and number of entries),
/// one line per entry with a remove button, and an add button at the bottom.
/// For a dictionary, the add button opens a large grid of the keys not used yet (images and/or texts).
/// </summary>
public class UiCollectionElement : UiElement
{
    [SerializeField] private TextMeshProUGUI _count;
    [SerializeField] private RectTransform _rows;
    [SerializeField] private RectTransform _footer;

    // Background of the lines, alternated like the inspector lists
    private static readonly Color EvenRowColor = new (1f, 1f, 1f, 0.08f);
    private static readonly Color OddRowColor = new (1f, 1f, 1f, 0.03f);
    private const float RowSpacing = 8f;
    private const int RowPadding = 4;
    // Add button at the top right of the header, like the inspector lists
    private const float AddButtonSize = 32f;
    private const float AddFontSize = 28f;
    private const float AddButtonSpacing = 8f;
    private const float PickerItemSize = 96f;
    private const float PickerSpacing = 12f;
    private const float PickerCloseSize = 60f;
    private const string AddText = "+";
    private const string RemoveText = "x";

    private readonly List<UiCollectionRow> _builtRows = new ();
    private readonly List<UiText> _addTexts = new ();
    private readonly List<UiImageLayer[]> _addImages = new ();

    private IUiCollection _collection;
    private UiMemberBinding _binding;
    private UiButtonElement _addButton;
    private UiWindow _picker;
    private static UiCollectionElement _openElement;

    /// <summary>
    /// True while the options to add are displayed, above the window of the collection.
    /// </summary>
    public static bool IsPickerOpen => _openElement && _openElement._picker;

    /// <summary>
    /// Closes the displayed options, to call first when going back. Returns false if there are none.
    /// </summary>
    public static bool CloseOpenPicker()
    {
        if (!IsPickerOpen)
        {
            return false;
        }

        var element = _openElement;

        element.ClosePicker();
        UiFocus.Request(element.transform);

        return true;
    }
    private int _builtCount = -1;
    private bool _interactable = true;

    public IUiCollection Collection => _collection;

    /// <summary>
    /// Displays <paramref name="collection"/> (from code).
    /// </summary>
    public UiCollectionElement Bind(IUiCollection collection)
    {
        _collection = collection;
        Rebuild();

        return this;
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);

        if (definition is UiCollectionDefinition collectionDefinition)
        {
            _binding = collectionDefinition.Binding;
        }

        Refresh();
    }

    public override void Refresh()
    {
        if (_binding != null && _binding.TryGet<IUiCollection>(out var collection) && collection != _collection)
        {
            Bind(collection);
            return;
        }

        if (_collection == null || _collection.Count != _builtCount)
        {
            Rebuild();
            return;
        }

        foreach (var row in _builtRows)
        {
            row.Refresh();
        }
    }

    public override void SetInteractable(bool interactable)
    {
        _interactable = interactable;

        foreach (var row in _builtRows)
        {
            foreach (var element in row.Elements)
            {
                element.SetInteractable(interactable);
            }
        }

        if (_addButton)
        {
            _addButton.SetInteractable(interactable);
        }
    }

    private void OnDisable()
    {
        ClosePicker();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        ClosePicker();
    }

    /// <summary>
    /// Builds the lines and the add button again (after an entry is added or removed).
    /// </summary>
    public void Rebuild()
    {
        ClearRows();

        var count = _collection?.Count ?? 0;

        for (var i = 0; i < count; i++)
        {
            BuildRow(i);
        }

        _builtCount = count;

        if (_count)
        {
            _count.text = count.ToString();
        }

        BuildFooter();
        SetInteractable(_interactable);
        LayoutRebuilder.MarkLayoutForRebuild(RectTransform);
    }

    private void BuildRow(int index)
    {
        var rowObject = new GameObject($"Row {index}", typeof(RectTransform));
        var rect = (RectTransform) rowObject.transform;
        var background = rowObject.AddComponent<Image>();
        var group = rowObject.AddComponent<HorizontalLayoutGroup>();

        rect.SetParent(_rows, false);
        background.color = index % 2 == 0 ? EvenRowColor : OddRowColor;
        background.raycastTarget = false;
        group.spacing = RowSpacing;
        group.padding = new RectOffset(RowPadding, RowPadding, RowPadding, RowPadding);
        group.childAlignment = TextAnchor.MiddleLeft;
        group.childControlWidth = true;
        group.childControlHeight = true;
        group.childForceExpandWidth = false;
        group.childForceExpandHeight = false;

        var row = new UiCollectionRow(rect);

        _collection.BuildRow(index, row);
        row.AddButton(RemoveText, () => Remove(index));
        _builtRows.Add(row);
    }

    private void BuildFooter()
    {
        // Header holding the count, else the footer of older prefabs
        var parent = _count ? (RectTransform) _count.transform.parent : _footer;

        if (!parent)
        {
            return;
        }

        if (!_addButton)
        {
            _addButton = Instantiate(InterfaceData.Asset.ButtonPrefab, parent, false);
            _addButton.SetLabel(AddText);
            _addButton.SetSquare(AddButtonSize);
            _addButton.SetCompactLabel(AddFontSize);
            _addButton.OnClick(OnAddClicked);

            if (parent != _footer)
            {
                PlaceInHeader();
            }
        }

        var visible = _collection != null;

        // Dictionary: hidden when every key is already used
        if (visible && _collection.IsDictionary)
        {
            FillAddOptions();
            visible = _addTexts.Count > 0;
        }

        _addButton.gameObject.SetActive(visible);
    }

    /// <summary>
    /// Top right of the header, the count being moved on its left. The footer is no longer used.
    /// </summary>
    private void PlaceInHeader()
    {
        var rect = _addButton.LayoutRoot;

        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(AddButtonSize, AddButtonSize);

        var countRect = _count.rectTransform;

        countRect.offsetMax = new Vector2(-(AddButtonSize + AddButtonSpacing), countRect.offsetMax.y);

        if (_footer)
        {
            _footer.gameObject.SetActive(false);
        }
    }

    private void FillAddOptions()
    {
        _addTexts.Clear();
        _addImages.Clear();
        _collection.GetAddOptions(_addTexts, _addImages);

        // One image per text, even when the collection gives less
        while (_addImages.Count < _addTexts.Count)
        {
            _addImages.Add(null);
        }
    }

    private void OnAddClicked()
    {
        if (_collection == null)
        {
            return;
        }

        if (_collection.IsDictionary)
        {
            OpenPicker();
        }
        else
        {
            Add(-1);
        }
    }

    /// <summary>
    /// Large window over the screen with a grid of the keys that can be added, closed after a choice.
    /// </summary>
    private void OpenPicker()
    {
        ClosePicker();
        FillAddOptions();

        var canvas = GetComponentInParent<Canvas>();
        var parent = canvas ? canvas.rootCanvas.transform : transform;
        var title = _label ? _label.text : string.Empty;

        _picker = UiWindow.Create(parent, new UiWindowLayout { Title = title, SizeMode = UiWindowSize.Big, Backdrop = true });

        var grid = _picker.AddSection();

        grid.SetLayout(UiSectionLayout.Horizontal, PickerSpacing);

        for (var i = 0; i < _addTexts.Count; i++)
        {
            var optionIndex = i;
            var layers = _addImages[i];
            var hasImage = layers is { Length: > 0 };
            var button = grid.AddButton(hasImage ? null : _addTexts[i], null, new Vector2(PickerItemSize, PickerItemSize), () => Pick(optionIndex));

            if (button && hasImage)
            {
                button.SetIconLayers(layers);
            }
        }

        var footer = _picker.AddSection(sticky: true);
        var close = footer.AddButton(RemoveText, ClosePicker);

        if (close)
        {
            close.SetSquare(PickerCloseSize);
            close.SetCompactLabel(PickerCloseSize * 0.6f);
            footer.StickToBottom(close);
        }

        _picker.MoveFooterToBottom(footer);
        _openElement = this;
        UiFocus.Request(_picker.transform);
    }

    private void Pick(int optionIndex)
    {
        ClosePicker();
        Add(optionIndex);
        UiFocus.Request(transform);
    }

    private void ClosePicker()
    {
        if (!_picker)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(_picker.gameObject);
        }
        else
        {
            DestroyImmediate(_picker.gameObject);
        }

        _picker = null;
    }

    private void Add(int optionIndex)
    {
        _collection?.Add(optionIndex);
        Rebuild();
    }

    private void Remove(int index)
    {
        if (_collection == null || index < 0 || index >= _collection.Count)
        {
            return;
        }

        _collection.RemoveAt(index);
        Rebuild();
    }

    private void ClearRows()
    {
        _builtRows.Clear();

        for (var i = _rows.childCount - 1; i >= 0; i--)
        {
            var child = _rows.GetChild(i).gameObject;

            if (Application.isPlaying)
            {
                // Disabled right away, as the destroyed objects remain until the end of the frame
                child.SetActive(false);
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }
}
