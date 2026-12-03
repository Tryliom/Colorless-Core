using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Named set of prefabs replacing the default prefabs of <see cref="InterfaceData"/> (e.g. "White UI").
/// Each prefab is optional: a theme can only restyle the window frame, or a single element type.
/// </summary>
[Serializable]
public class UiTheme
{
    /// <summary>
    /// Window style without background panel (window), or no background (section).
    /// </summary>
    public const string NoneName = "None";

    [Tooltip("Name displayed in the theme selectors of the windows, sections and elements")]
    public string Name;
    [Tooltip("Window frame of this theme. Empty = default frame")]
    public UiWindowFrame WindowFrame;
    [Tooltip("Section of this theme. Empty = default section")]
    public UiSection Section;
    [Tooltip("Element prefabs of this theme, each one replaces the default prefab of the same type (e.g. a UiButtonElement)")]
    public List<UiElement> Elements = new ();

    /// <summary>
    /// Element prefab of this theme with the exact type <paramref name="type"/>, null when the theme does not define it.
    /// </summary>
    public UiElement GetElement(Type type)
    {
        foreach (var element in Elements)
        {
            if (element && element.GetType() == type)
            {
                return element;
            }
        }

        return null;
    }

    /// <summary>
    /// True when the theme defines a prefab for <paramref name="target"/> (<paramref name="elementType"/> for the elements).
    /// </summary>
    public bool Defines(UiThemeTarget target, Type elementType)
    {
        switch (target)
        {
            case UiThemeTarget.Window:
            case UiThemeTarget.SectionBackground:
                return WindowFrame;
            case UiThemeTarget.Section:
                return Section;
            default:
                return elementType != null && GetElement(elementType);
        }
    }
}

/// <summary>
/// Kind of prefab selected by a <see cref="UiThemeAttribute"/>.
/// </summary>
public enum UiThemeTarget
{
    /// <summary>Default theme (empty), None (no background) or a theme with a window frame.</summary>
    Window,
    Section,
    Element,
    /// <summary>None (empty, no background), the default theme or a theme with a window frame.</summary>
    SectionBackground,
}

/// <summary>
/// Draws a string as a popup of the themes of <see cref="InterfaceData"/> defining a prefab for <see cref="Target"/>.
/// Hidden when no theme is available (sections and elements).
/// </summary>
public class UiThemeAttribute : PropertyAttribute
{
    public readonly UiThemeTarget Target;

    public UiThemeAttribute(UiThemeTarget target)
    {
        Target = target;
    }
}
