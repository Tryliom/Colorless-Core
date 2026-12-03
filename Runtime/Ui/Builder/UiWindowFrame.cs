using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Visual of a window (background, title, sections area), referenced in <see cref="InterfaceData"/> and its themes.
/// Instantiated by <see cref="UiWindow"/>: restyle this prefab to change every window of the game.
/// </summary>
public class UiWindowFrame : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _title;
    [Tooltip("Parent of the generated sections")]
    [SerializeField] private RectTransform _sectionsRoot;
    [Tooltip("Background panel, hidden with the None style and copied behind the sections using this style. Empty = image of the root")]
    [SerializeField] private Image _background;

    public TextMeshProUGUI Title => _title;
    public Image Background => _background ? _background : GetComponent<Image>();
    public RectTransform SectionsRoot => _sectionsRoot ? _sectionsRoot : (RectTransform) transform;
    public RectTransform RectTransform => (RectTransform) transform;

    private bool _hasDefaultOffsets;
    private Vector2 _defaultOffsetMin;
    private Vector2 _defaultOffsetMax;
    private bool _isTitleVisible = true;
    private UiOffset _padding;

    /// <summary>
    /// Shows or hides the title. Without title, the sections use its space (same padding at the top as at the bottom).
    /// </summary>
    public void SetTitleVisible(bool visible)
    {
        if (_title)
        {
            _title.gameObject.SetActive(visible);
        }

        _isTitleVisible = visible;
        ApplySectionsOffsets();
    }

    /// <summary>
    /// Shows or hides the background panel (None style: only the title and the sections are displayed).
    /// </summary>
    public void SetBackgroundVisible(bool visible)
    {
        var background = Background;

        if (background)
        {
            background.enabled = visible;
        }
    }

    /// <summary>
    /// Space in pixels added between the border of the window and its sections (prefab padding + <paramref name="padding"/>).
    /// </summary>
    public void SetPadding(UiOffset padding)
    {
        _padding = padding;
        ApplySectionsOffsets();
    }

    private void ApplySectionsOffsets()
    {
        var root = SectionsRoot;

        if (root == transform)
        {
            return;
        }

        if (!_hasDefaultOffsets)
        {
            _hasDefaultOffsets = true;
            _defaultOffsetMin = root.offsetMin;
            _defaultOffsetMax = root.offsetMax;
        }

        // Space between the top border and the sections: below the title, or the same as at the bottom without it
        var top = _isTitleVisible ? -_defaultOffsetMax.y : _defaultOffsetMin.y;

        root.offsetMin = new Vector2(_defaultOffsetMin.x + _padding.Left, _defaultOffsetMin.y + _padding.Bottom);
        root.offsetMax = new Vector2(_defaultOffsetMax.x - _padding.Right, -(top + _padding.Top));
    }
}
