using UnityEngine;

/// <summary>
/// Tooltip displayed by <see cref="UiTooltipTrigger"/> when hovering the label of a <see cref="UiElement"/>.
/// The game provides its implementation through <see cref="UiTooltipTrigger.Provider"/>.
/// </summary>
public interface IUiTooltip
{
    /// <summary>
    /// Transform of the tooltip, placed near the hovered element.
    /// </summary>
    RectTransform RectTransform { get; }

    void Display(string title, string description);

    void Close();
}
