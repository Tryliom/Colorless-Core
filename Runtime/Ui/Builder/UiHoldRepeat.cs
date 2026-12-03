using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Repeats an action while the pointer is held on the object: after <see cref="Delay"/>, every <see cref="Interval"/>.
/// Uses the unscaled time, so it works in menus that stop the time.
/// </summary>
public class UiHoldRepeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float MinInterval = 0.01f;

    public float Delay = 0.2f;
    public float Interval = 0.05f;

    private bool _isHolding;
    private float _timer;

    /// <summary>
    /// Called on each repetition.
    /// </summary>
    public Action OnRepeat { get; set; }

    /// <summary>
    /// True when the last press repeated at least once (the click on release can then be ignored).
    /// </summary>
    public bool HasRepeated { get; private set; }

    private void OnDisable()
    {
        _isHolding = false;
    }

    private void Update()
    {
        if (!_isHolding)
        {
            return;
        }

        _timer -= Time.unscaledDeltaTime;

        while (_timer <= 0f)
        {
            HasRepeated = true;
            _timer += Mathf.Max(Interval, MinInterval);
            OnRepeat?.Invoke();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        _isHolding = true;
        HasRepeated = false;
        _timer = Delay;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _isHolding = false;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isHolding = false;
    }
}
