using System;
using UnityEngine;

/// <summary>
/// Space in pixels on each side, used as padding or margin of a window, a section or an element.
/// </summary>
[Serializable]
public struct UiOffset
{
    public int Left;
    public int Right;
    public int Top;
    public int Bottom;

    public UiOffset(int left, int right, int top, int bottom)
    {
        Left = left;
        Right = right;
        Top = top;
        Bottom = bottom;
    }

    public bool IsZero => Left == 0 && Right == 0 && Top == 0 && Bottom == 0;
    public int Horizontal => Left + Right;
    public int Vertical => Top + Bottom;

    /// <summary>
    /// <paramref name="defaults"/> (e.g. the padding of a prefab) increased by this offset.
    /// </summary>
    public RectOffset AddTo(RectOffset defaults)
    {
        return new RectOffset(defaults.left + Left, defaults.right + Right, defaults.top + Top, defaults.bottom + Bottom);
    }

    public RectOffset ToRectOffset()
    {
        return new RectOffset(Left, Right, Top, Bottom);
    }
}
