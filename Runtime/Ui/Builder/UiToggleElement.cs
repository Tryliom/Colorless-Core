using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Checkbox element based on the game <see cref="ToggleButton"/>.
/// The value can be bound to a getter/setter (code) or to a member (editor).
/// </summary>
public class UiToggleElement : UiElement
{
    [SerializeField] private ToggleButton _toggle;
    [Tooltip("Pointer events of the toggle, disabled when not interactable")]
    [SerializeField] private EventTrigger _eventTrigger;
    [SerializeField] private CanvasGroup _canvasGroup;

    private Func<bool> _getter;
    private Action<bool> _setter;
    private Action<bool> _onValueChanged;
    private UiMemberBinding _binding;
    private bool _isListening;

    public ToggleButton ToggleButton => _toggle;

    /// <summary>
    /// Current value. Setting it notifies the bindings and callbacks.
    /// </summary>
    public bool Value
    {
        get => _toggle.IsOn;
        set
        {
            if (value != _toggle.IsOn)
            {
                _toggle.Toggle();
            }
        }
    }

    private void Awake()
    {
        Listen();
    }

    /// <summary>
    /// Registers the toggle listener once (also called before Awake when bound early).
    /// </summary>
    private void Listen()
    {
        if (_isListening)
        {
            return;
        }

        _isListening = true;
        _toggle.OnToggle += HandleToggle;
    }

    /// <summary>
    /// Binds the toggle to a variable through a getter and a setter, then displays the current value.
    /// </summary>
    public UiToggleElement Bind(Func<bool> getter, Action<bool> setter)
    {
        Listen();

        _getter = getter;
        _setter = setter;

        Refresh();

        return this;
    }

    /// <summary>
    /// Adds a callback invoked when the value is changed by the user.
    /// </summary>
    public UiToggleElement OnValueChanged(Action<bool> callback)
    {
        Listen();

        _onValueChanged += callback;

        return this;
    }

    public void SetValueWithoutNotify(bool value)
    {
        _toggle.SetIsOnWithoutNotify(value);
    }

    public override void Refresh()
    {
        if (_getter != null)
        {
            SetValueWithoutNotify(_getter());
        }
        else if (_binding != null && _binding.TryGet<bool>(out var value))
        {
            SetValueWithoutNotify(value);
        }
    }

    public override void SetInteractable(bool interactable)
    {
        if (_eventTrigger)
        {
            _eventTrigger.enabled = interactable;
        }

        if (_canvasGroup)
        {
            _canvasGroup.alpha = interactable ? 1f : 0.5f;
        }
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);
        Listen();

        if (definition is UiToggleDefinition toggleDefinition)
        {
            _binding = toggleDefinition.Binding;

            SetValueWithoutNotify(toggleDefinition.DefaultValue);
        }

        Refresh();
    }

    private void HandleToggle()
    {
        var value = _toggle.IsOn;

        if (_setter != null)
        {
            _setter(value);
        }
        else
        {
            _binding?.Set(value);
        }

        _onValueChanged?.Invoke(value);
    }
}
