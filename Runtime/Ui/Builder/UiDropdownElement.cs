using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// Dropdown element based on the settings menu dropdown. Options can be localized.
/// The selected index can be bound to a getter/setter (code) or to a member (editor, int or enum).
/// </summary>
public class UiDropdownElement : UiElement
{
    [SerializeField] private TMP_Dropdown _dropdown;

    private readonly List<UiText> _options = new ();
    private readonly List<string> _resolvedOptions = new ();

    private Func<int> _getter;
    private Action<int> _setter;
    private Action<int> _onValueChanged;
    private UiMemberBinding _binding;
    private bool _isListening;
    private bool _isListeningLocale;

    public TMP_Dropdown Dropdown => _dropdown;

    /// <summary>
    /// Selected index. Setting it notifies the bindings and callbacks.
    /// </summary>
    public int Value
    {
        get => _dropdown.value;
        set => _dropdown.value = value;
    }

    private void Awake()
    {
        Listen();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (_isListeningLocale)
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }
    }

    /// <summary>
    /// Registers the dropdown listener once (also called before Awake when bound early).
    /// </summary>
    private void Listen()
    {
        if (_isListening)
        {
            return;
        }

        _isListening = true;
        _dropdown.onValueChanged.AddListener(HandleValueChanged);
    }

    /// <summary>
    /// Replaces the options (localized or plain).
    /// </summary>
    public UiDropdownElement SetOptions(IList<UiText> options)
    {
        _options.Clear();

        if (options != null)
        {
            _options.AddRange(options);
        }

        RefreshOptions();

        if (Application.isPlaying && !_isListeningLocale)
        {
            _isListeningLocale = true;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        }

        return this;
    }

    /// <summary>
    /// Uses the names of an enum as options.
    /// </summary>
    public UiDropdownElement SetOptions(Type enumType)
    {
        var names = Enum.GetNames(enumType);
        var options = new List<UiText>(names.Length);

        foreach (var name in names)
        {
            options.Add(name);
        }

        return SetOptions(options);
    }

    /// <summary>
    /// Binds the dropdown to a variable through a getter and a setter, then displays the current value.
    /// </summary>
    public UiDropdownElement Bind(Func<int> getter, Action<int> setter)
    {
        Listen();

        _getter = getter;
        _setter = setter;

        Refresh();

        return this;
    }

    /// <summary>
    /// Adds a callback invoked when the selection is changed by the user.
    /// </summary>
    public UiDropdownElement OnValueChanged(Action<int> callback)
    {
        Listen();

        _onValueChanged += callback;

        return this;
    }

    public void SetValueWithoutNotify(int value)
    {
        _dropdown.SetValueWithoutNotify(value);
    }

    public override void Refresh()
    {
        if (_getter != null)
        {
            SetValueWithoutNotify(_getter());
        }
        else if (_binding != null && _binding.TryGet<int>(out var value))
        {
            SetValueWithoutNotify(value);
        }
    }

    public override void SetInteractable(bool interactable)
    {
        _dropdown.interactable = interactable;
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);
        Listen();

        if (definition is UiDropdownDefinition dropdownDefinition)
        {
            _binding = dropdownDefinition.Binding;

            var enumType = _binding.ValueType;

            if (dropdownDefinition.Options.Count == 0 && enumType != null && enumType.IsEnum)
            {
                SetOptions(enumType);
            }
            else
            {
                SetOptions(dropdownDefinition.Options);
            }

            SetValueWithoutNotify(dropdownDefinition.DefaultValue);
        }

        Refresh();
    }

    private void RefreshOptions()
    {
        var value = _dropdown.value;

        _resolvedOptions.Clear();

        foreach (var option in _options)
        {
            _resolvedOptions.Add(option != null ? option.Resolve() : string.Empty);
        }

        _dropdown.ClearOptions();
        _dropdown.AddOptions(_resolvedOptions);
        _dropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, Mathf.Max(0, _resolvedOptions.Count - 1)));
    }

    private void OnLocaleChanged(Locale locale)
    {
        RefreshOptions();
    }

    private void HandleValueChanged(int value)
    {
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
