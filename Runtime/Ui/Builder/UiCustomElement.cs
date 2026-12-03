using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays any UI prefab in a defined space: stretched in the element, or with its size and an alignment.
/// </summary>
public class UiCustomElement : UiElement
{
    [Tooltip("Parent of the prefab instance, stretched in the element")]
    [SerializeField] private RectTransform _content;

    private GameObject _instance;
    private Vector2 _size;
    private Vector2 _prefabSize;
    private bool _hasFixedHeight;

    /// <summary>
    /// Instance of the displayed prefab (null without prefab).
    /// </summary>
    public GameObject Instance => _instance;

    private RectTransform Content => _content ? _content : RectTransform;

    /// <summary>
    /// Component of the prefab instance (e.g. to set it up from code), null when missing.
    /// </summary>
    public T Get<T>() where T : Component
    {
        return _instance ? _instance.GetComponentInChildren<T>(true) : null;
    }

    /// <summary>
    /// Replaces the displayed prefab. Null = empty space.
    /// </summary>
    public UiCustomElement SetPrefab(GameObject prefab)
    {
        if (_instance)
        {
            if (Application.isPlaying)
            {
                Destroy(_instance);
            }
            else
            {
                DestroyImmediate(_instance);
            }
        }

        // Size of the prefab itself, the instance may then be stretched in the element
        _prefabSize = prefab && prefab.transform is RectTransform prefabRect ? prefabRect.rect.size : Vector2.zero;
        _instance = prefab ? Instantiate(prefab, Content, false) : null;

        if (_instance)
        {
            _instance.name = prefab.name;
        }

        UpdateLayout();

        return this;
    }

    /// <summary>
    /// Size of the space given to the prefab in pixels, 0 = size of the prefab on this axis.
    /// </summary>
    public UiCustomElement SetSize(Vector2 size)
    {
        _size = size;
        UpdateLayout();

        return this;
    }

    /// <summary>
    /// True: the prefab fills the element. False: it keeps its size, placed with <paramref name="alignment"/>.
    /// </summary>
    public UiCustomElement SetPlacement(bool stretch, TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        if (_instance && _instance.transform is RectTransform rect)
        {
            if (stretch)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                var index = (int) alignment;
                var anchor = new Vector2(index % 3 * 0.5f, 1f - index / 3 * 0.5f);

                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.pivot = anchor;
                rect.sizeDelta = _prefabSize;
                rect.anchoredPosition = Vector2.zero;
            }
        }

        UpdateLayout();

        return this;
    }

    /// <summary>
    /// Preferred size of the element: <see cref="_size"/>, or the size of the prefab on the axes set to 0.
    /// </summary>
    private void UpdateLayout()
    {
        var prefabSize = _instance ? _prefabSize : Vector2.zero;
        var size = new Vector2(_size.x > 0f ? _size.x : prefabSize.x, _size.y > 0f ? _size.y : prefabSize.y);
        var layoutElement = GetComponent<LayoutElement>();

        if (!layoutElement)
        {
            layoutElement = gameObject.AddComponent<LayoutElement>();
        }

        layoutElement.preferredWidth = size.x > 0f ? size.x : -1f;
        layoutElement.minWidth = size.x > 0f ? size.x : -1f;

        // A fixed height (definition Height) is kept
        if (!_hasFixedHeight)
        {
            layoutElement.preferredHeight = size.y > 0f ? size.y : -1f;
            layoutElement.minHeight = size.y > 0f ? size.y : -1f;
        }
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        _hasFixedHeight = definition.Height > 0f;
        base.ApplyDefinition(definition);

        if (definition is not UiCustomDefinition customDefinition)
        {
            return;
        }

        _size = customDefinition.Size;
        SetPrefab(customDefinition.Prefab);
        SetPlacement(customDefinition.Stretch, customDefinition.Alignment);
    }
}
