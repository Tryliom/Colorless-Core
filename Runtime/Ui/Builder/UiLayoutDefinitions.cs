using System;
using System.Collections.Generic;
using MyInspector;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Scripting.APIUpdating;

public enum UiSectionsDirection
{
    /// <summary>Sections are stacked from top to bottom.</summary>
    Vertical,
    /// <summary>Sections are placed side by side as columns.</summary>
    Horizontal
}

public enum UiWindowSize
{
    Small,
    Medium,
    Big,
    /// <summary>Size in pixels defined by <see cref="UiWindowLayout.Size"/>.</summary>
    Custom,
    /// <summary>Takes all the available space of the parent.</summary>
    Fill
}

public enum UiSectionLayout
{
    /// <summary>One element per line, using the full width.</summary>
    Vertical,
    /// <summary>Elements side by side, wrapping to the next line when the width is full.</summary>
    Horizontal
}

public enum UiButtonSize
{
    /// <summary>Full width in a vertical section, shares the line in a horizontal section.</summary>
    Auto,
    Square,
    Custom
}

public enum UiButtonTextPosition
{
    Bottom,
    Top,
    Right
}

public enum UiValueFormat
{
    Percent,
    Integer,
    OneDecimal,
    TwoDecimals
}

/// <summary>
/// Marks the id field of an element definition (drawn with a copy button).
/// </summary>
public class UiElementIdAttribute : PropertyAttribute
{
}

/// <summary>
/// Marks a field holding the id of a section of the same window (drawn as a popup of the section ids).
/// </summary>
public class UiSectionLinkAttribute : PropertyAttribute
{
}

/// <summary>
/// Value type accepted by a <see cref="UiMemberBinding"/> field, used by its drawer to filter the members.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public class UiBindingTypeAttribute : Attribute
{
    public readonly Type ValueType;

    public UiBindingTypeAttribute(Type valueType)
    {
        ValueType = valueType;
    }
}

/// <summary>
/// Serialized description of a window: size, title and its sections.
/// </summary>
[Serializable]
public class UiWindowLayout
{
    public UiText Title = new ();
    [UiTheme(UiThemeTarget.Window)]
    [Tooltip("Style of the window frame (None = no background). The sections and elements use the prefabs of this theme too, unless they choose another theme")]
    public string Theme;
    [Tooltip("Darkens what is behind the window with a full-size image, which also blocks the clicks behind it")]
    public bool Backdrop;
    [ShowIf(nameof(Backdrop))]
    public Color BackdropColor = new (0f, 0f, 0f, 0.73f);
    [Tooltip("Preset sizes are a percentage of the canvas, defined in InterfaceData")]
    public UiWindowSize SizeMode = UiWindowSize.Medium;
    [Tooltip("Window size used when Size Mode is Custom: in pixels, or a fraction of the canvas when between 0 and 1 (e.g. 0.5 = 50%)")]
    [ShowIf(nameof(SizeMode), UiWindowSize.Custom)]
    public Vector2 Size = new (800f, 600f);
    [Tooltip("Position of the window in its parent (not used by Fill)")]
    [ShowIf(nameof(IsNotFill))]
    public TextAnchor Alignment = TextAnchor.MiddleCenter;
    [Tooltip("Space in pixels between the window and the edges of its parent: pushes the window away from the aligned edges, reduces a Fill window")]
    public UiOffset Margin;
    [Tooltip("Space in pixels added between the border of the window and its sections")]
    public UiOffset Padding;
    public UiSectionsDirection Direction;
    public float Spacing = 16f;
    public List<UiSectionDefinition> Sections = new ();

    public bool IsNotFill => SizeMode != UiWindowSize.Fill;
}

/// <summary>
/// Serialized description of a section, a titled group of elements.
/// </summary>
[Serializable]
public class UiSectionDefinition
{
    [UiElementId]
    [Tooltip("Optional identifier to retrieve this section from code: window.GetSection(\"my-id\") or window.SetSectionActive(\"my-id\", false)")]
    public string Id;
    [Tooltip("Disabled sections are built but hidden, they can be activated from code")]
    public bool Enabled = true;
    [Tooltip("Vertical window: the section stays at the top, outside of the scrolled sections (e.g. tabs). " +
             "Horizontal window: the section is placed below the columns, using the full width (e.g. a centered back button)")]
    public bool Sticky;
    [Tooltip("Horizontal window: the sticky section is placed above the columns instead of below them (e.g. tabs)")]
    [ShowIf(nameof(Sticky))]
    public bool StickyTop;
    [UiSectionLink]
    [Tooltip("Displayed only with this section (e.g. a block with another layout continuing a tab section)")]
    public string VisibleWith;
    [Tooltip("Line separator after this section, hidden with it: vertical between columns (horizontal window), horizontal otherwise")]
    public bool SeparatorAfter;
    [UiTheme(UiThemeTarget.Section)]
    [Tooltip("Style of the section and of its elements. Empty = theme of the window")]
    public string Theme;
    [UiTheme(UiThemeTarget.SectionBackground)]
    [Tooltip("Background panel of a window style behind the section (inside its margin). None = no background")]
    public string WindowStyle;
    [Tooltip("Space in pixels added around the section (title included)")]
    public UiOffset Margin;
    [Tooltip("Space in pixels added around the elements of the section")]
    public UiOffset Padding;
    public UiText Title = new ();
    [Tooltip("Preferred height (vertical window) or width (horizontal window). 0 = automatic")]
    public float PreferredSize;
    [Tooltip("Vertical: one element per line. Horizontal: elements side by side, wrapping to the next line")]
    public UiSectionLayout Layout;
    [Tooltip("Vertical layout: position of the elements in the section, e.g. MiddleCenter to center them in the height of a column")]
    [ShowIf(nameof(Layout), UiSectionLayout.Vertical)]
    public TextAnchor Alignment = TextAnchor.UpperLeft;
    [Tooltip("Horizontal layout: maximum number of elements per line before wrapping. 0 = unlimited")]
    [ShowIf(nameof(Layout), UiSectionLayout.Horizontal)]
    [Min(0)]
    public int MaxPerLine;
    [Tooltip("Horizontal layout: honeycomb, odd lines are shifted by half an element and overlap the previous line by half its height")]
    [ShowIf(nameof(Layout), UiSectionLayout.Horizontal)]
    public bool Staggered;
    [Tooltip("Space between the elements")]
    public float Spacing = 10f;
    [Tooltip("Default width in pixels of the elements (e.g. same width for all the buttons of a horizontal section). " +
             "0 = width of each element. An element with its own width (button size) keeps it")]
    [Min(0f)]
    public float ElementWidth;
    [Tooltip("Default height in pixels of the elements (e.g. a line of tabs). " +
             "0 = height of each element. An element with its own height (Height, button size, auto height label) keeps it")]
    [Min(0f)]
    public float ElementHeight;
    [Tooltip("The element type is chosen when adding an element")]
    [SerializeReference, ListDrawerSettings(ShowFoldout = true)]
    public List<UiElementDefinition> Elements = new ();
}

/// <summary>
/// Serialized description of a modular element. One subclass per element type, chosen when added to a section.
/// </summary>
[Serializable, FoldoutLabel(nameof(HeaderLabel))]
public abstract class UiElementDefinition
{
    [UiElementId]
    [Tooltip("Optional identifier to retrieve this element from code: window.Get<UiToggleElement>(\"my-id\")")]
    public string Id;
    [UiTheme(UiThemeTarget.Element)]
    [Tooltip("Style of the element. Empty = theme of the section")]
    public string Theme;
    public UiText Text = new ();
    [Tooltip("Space in pixels added around the element")]
    public UiOffset Margin;
    [Tooltip("Space in pixels added between the edges of the element and its text")]
    public UiOffset Padding;
    [Tooltip("Displayed in a tooltip when hovering the label. Empty = no tooltip")]
    public UiText Tooltip = new () { UseLocalization = false };
    [Tooltip("Preferred height. 0 = prefab height")]
    public float Height;
    public bool Disabled;
    [Tooltip("Placed at the bottom of the section, outside of its scrolled elements (e.g. back button at the bottom of a column). " +
             "In a sticky section of a vertical window: at the bottom of the window, centered")]
    public bool StickToBottom;

    [NonSerialized] private string _cachedHeaderId;
    [NonSerialized] private string _cachedHeader;

    /// <summary>
    /// Name of the element type displayed in the inspector.
    /// </summary>
    public abstract string TypeName { get; }

    /// <summary>
    /// Base prefab of this element type.
    /// </summary>
    public abstract UiElement GetPrefab(InterfaceData data);

    /// <summary>
    /// Inspector header: type and id (cached to avoid allocations while drawing).
    /// </summary>
    public string HeaderLabel
    {
        get
        {
            if (_cachedHeader == null || _cachedHeaderId != Id)
            {
                _cachedHeaderId = Id;
                _cachedHeader = string.IsNullOrEmpty(Id) ? TypeName : $"{TypeName}  ({Id})";
            }

            return _cachedHeader;
        }
    }
}

/// <summary>
/// Horizontal alignment of a label text, <see cref="Prefab"/> keeps the alignment of the prefab.
/// </summary>
public enum UiLabelAlignment
{
    Prefab,
    Left,
    Center,
    Right,
    Justified,
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Label")]
public class UiLabelDefinition : UiElementDefinition
{
    [Tooltip("The height fits the text (multi-line texts) instead of the prefab or Height value, the font is not auto sized")]
    public bool AutoHeight;
    [Tooltip("Sprite asset of the <sprite> tags of the text. Empty = sprite asset of the prefab (game icons)")]
    public TMPro.TMP_SpriteAsset SpriteAsset;
    [Tooltip("Horizontal alignment of the text. Prefab = alignment of the label prefab")]
    public UiLabelAlignment Alignment;
    [Tooltip("Horizontal section: alone on its line, using the full width (e.g. a description followed by buttons)")]
    public bool FullLine;

    public override string TypeName => "Label";
    public override UiElement GetPrefab(InterfaceData data) => data.LabelPrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Value")]
public class UiValueDefinition : UiElementDefinition
{
    [Tooltip("Text on the right of the line, the Text of the element being the name on the left")]
    public UiText Value = new ();

    public override string TypeName => "Value";
    public override UiElement GetPrefab(InterfaceData data) => data.ValuePrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Line Separator")]
public class UiSeparatorDefinition : UiElementDefinition
{
    [Tooltip("Vertical line (e.g. between buttons of a horizontal section), the text is not displayed")]
    public bool Vertical;
    [Tooltip("Width of the line in pixels")]
    [Min(1f)]
    public float Thickness = 2f;
    public Color Color = new (1f, 1f, 1f, 0.5f);

    public override string TypeName => "Line Separator";
    public override UiElement GetPrefab(InterfaceData data) => data.SeparatorPrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Image")]
public class UiImageDefinition : UiElementDefinition
{
    [Tooltip("Displayed image (first sprite of the animation when animated)")]
    public Sprite Sprite;
    public Color Color = Color.white;
    [Tooltip("Size of the image in pixels. 0 = size of the sprite (on each axis)")]
    public Vector2 Size;
    [Tooltip("Keeps the proportions of the sprite inside its size")]
    public bool PreserveAspect = true;
    [Tooltip("Position of the image in the element")]
    public TextAnchor Alignment = TextAnchor.MiddleCenter;
    [Tooltip("Plays a sprite animation (unscaled time, also while the game is paused)")]
    public bool Animated;
    [ShowIf(nameof(Animated))]
    public TryliomUtility.TraditionalAnimation Animation = new () { Sprites = new List<Sprite>() };
    [Tooltip("Duration of one loop in seconds, used when the time between sprites of the animation is 0")]
    [ShowIf(nameof(Animated))]
    [Min(0f)]
    public float AnimationDuration = 1f;

    public override string TypeName => "Image";
    public override UiElement GetPrefab(InterfaceData data) => data.ImagePrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Custom")]
public class UiCustomDefinition : UiElementDefinition
{
    [Tooltip("UI prefab displayed in the element (also in the editor preview)")]
    public GameObject Prefab;
    [Tooltip("Size of the space given to the prefab in pixels. 0 = size of the prefab (on each axis)")]
    public Vector2 Size;
    [Tooltip("The prefab fills the space of the element, else it keeps its size and is placed with the alignment")]
    public bool Stretch;
    [Tooltip("Position of the prefab in the element")]
    [HideIf(nameof(Stretch))]
    public TextAnchor Alignment = TextAnchor.MiddleCenter;

    public override string TypeName => "Custom";
    public override UiElement GetPrefab(InterfaceData data) => data.CustomPrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Button")]
public class UiButtonDefinition : UiElementDefinition
{
    public UiButtonSize Size;
    [ShowIf(nameof(Size), UiButtonSize.Square)]
    [Tooltip("Side of the square in pixels")]
    public float SquareSize = 100f;
    [ShowIf(nameof(Size), UiButtonSize.Custom)]
    [Tooltip("Size in pixels. 0 on an axis = automatic")]
    public Vector2 CustomSize = new (200f, 60f);
    [Tooltip("Optional image displayed instead of the text (empty text) or with it")]
    public Sprite Icon;
    [ShowIf(nameof(HasIconAndText))]
    public UiButtonTextPosition TextPosition;
    [UiSectionLink]
    [Tooltip("Section displayed when clicked (tabs). The other sections linked by the buttons of the same section are hidden " +
             "and the button of the displayed section is disabled. On build, the first link to an enabled section is selected")]
    public string LinkedSection;
    public UnityEvent OnClick = new ();

    public bool HasIconAndText => Icon && Text != null && !Text.IsEmpty;

    /// <summary>
    /// Size in pixels of the button, 0 on an axis = automatic.
    /// </summary>
    public Vector2 GetSize()
    {
        switch (Size)
        {
            case UiButtonSize.Square:
                return new Vector2(SquareSize, SquareSize);
            case UiButtonSize.Custom:
                return CustomSize;
            default:
                return Vector2.zero;
        }
    }

    public override string TypeName => "Button";
    public override UiElement GetPrefab(InterfaceData data) => data.ButtonPrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Toggle")]
public class UiToggleDefinition : UiElementDefinition
{
    [Tooltip("Value used when there is no binding")]
    public bool DefaultValue;
    [UiBindingType(typeof(bool))]
    [Tooltip("ScriptableObject field read for the initial value and written on change, and optional method called after")]
    public UiMemberBinding Binding = new ();

    public override string TypeName => "Toggle";
    public override UiElement GetPrefab(InterfaceData data) => data.TogglePrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Slider")]
public class UiSliderDefinition : UiElementDefinition
{
    public float Min;
    public float Max = 1f;
    [Tooltip("Snapping step. 0 = no snapping")]
    public float Step = 0.01f;
    public UiValueFormat Format;
    [Tooltip("Value used when there is no binding")]
    public float DefaultValue = 1f;
    [UiBindingType(typeof(float))]
    [Tooltip("ScriptableObject field read for the initial value and written on change, and optional method called after")]
    public UiMemberBinding Binding = new ();

    public override string TypeName => "Slider";
    public override UiElement GetPrefab(InterfaceData data) => data.SliderPrefab;
}

[MovedFrom(false, sourceAssembly: "Assembly-CSharp")]
[Serializable, TypeLabel("Dropdown")]
public class UiDropdownDefinition : UiElementDefinition
{
    [Tooltip("Displayed options. Empty with an enum binding = enum names")]
    public List<UiText> Options = new ();
    [Tooltip("Optional image of each option (same index as Options). An option with an image and an empty text only shows its image")]
    public List<Sprite> OptionImages = new ();
    [Tooltip("Index used when there is no binding")]
    public int DefaultValue;
    [UiBindingType(typeof(int))]
    [Tooltip("ScriptableObject field (int or enum) read for the initial value and written on change, and optional method called after")]
    public UiMemberBinding Binding = new ();

    public override string TypeName => "Dropdown";
    public override UiElement GetPrefab(InterfaceData data) => data.DropdownPrefab;
}

[Serializable, TypeLabel("List / Dictionary")]
public class UiCollectionDefinition : UiElementDefinition
{
    [UiBindingType(typeof(IUiCollection))]
    [Tooltip("Member returning the displayed list or dictionary (IUiCollection), e.g. a property of a ScriptableObject")]
    public UiMemberBinding Binding = new ();

    public override string TypeName => "List / Dictionary";
    public override UiElement GetPrefab(InterfaceData data) => data.CollectionPrefab;
}

[Serializable, TypeLabel("Search")]
public class UiSearchDefinition : UiElementDefinition
{
    [Tooltip("Text displayed while the field is empty")]
    public UiText Placeholder = new ();
    [Tooltip("Maximum number of characters. 0 = unlimited")]
    [Min(0)]
    public int CharacterLimit = 32;

    public override string TypeName => "Search";
    public override UiElement GetPrefab(InterfaceData data) => data.SearchPrefab;
}
