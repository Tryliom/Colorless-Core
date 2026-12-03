using System;
using UnityEngine;
using UnityEngine.UI;

public class ToggleButton : MonoBehaviour
{
    [SerializeField] private Image _sprite;
    [SerializeField] private Sprite _onSprite;
    [SerializeField] private Sprite _offSprite;
    [SerializeField] private Color _hoverColor;
    [SerializeField] private Color _normalColor;
    
    private bool _isOn;
    
    public Action OnToggle;

    public bool IsOn => _isOn;

    public void Toggle()
    {
        SetIsOnWithoutNotify(!_isOn);

        OnToggle?.Invoke();
    }

    /// <summary>
    /// Changes the state and its sprite without invoking <see cref="OnToggle"/>.
    /// </summary>
    public void SetIsOnWithoutNotify(bool isOn)
    {
        _isOn = isOn;
        _sprite.sprite = _isOn ? _onSprite : _offSprite;
    }

    public void OnPointerEnter()
    {
        _sprite.color = _hoverColor;
    }
    
    public void OnPointerExit()
    {
        _sprite.color = _normalColor;
    }
}