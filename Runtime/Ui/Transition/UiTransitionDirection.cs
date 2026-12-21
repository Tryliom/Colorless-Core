/// <summary>
/// Side toward which an element of a <see cref="UiTransitionGroup"/> leaves when hidden (and from which it comes back when shown).
/// </summary>
public enum UiTransitionDirection
{
    /// <summary>Top or bottom, whichever edge of the canvas is the nearest to the element.</summary>
    NearestVerticalEdge,
    /// <summary>Left or right, whichever edge of the canvas is the nearest to the element.</summary>
    NearestHorizontalEdge,
    /// <summary>The nearest edge of the canvas, in any direction.</summary>
    NearestEdge,
    Up,
    Down,
    Left,
    Right,
    /// <summary>Fade only, no movement.</summary>
    None,
}
