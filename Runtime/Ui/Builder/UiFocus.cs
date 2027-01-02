using System;
using UnityEngine;

/// <summary>
/// Tells the game which part of the UI has just been opened, so that the cursor of the gamepad can be placed on it.
/// </summary>
public static class UiFocus
{
    /// <summary>
    /// A window, a page or an element is now the one to use.
    /// </summary>
    public static event Action<Transform> Requested;

    public static void Request(Transform target)
    {
        if (Application.isPlaying && target)
        {
            Requested?.Invoke(target);
        }
    }
}
