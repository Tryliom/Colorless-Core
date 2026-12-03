using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Single-line text field used to filter content (search bar), with a localizable placeholder and an optional clear button.
/// The label of the element is displayed on the left of the field when not empty.
/// </summary>
public class UiSearchElement : UiElement
{
    [SerializeField] private TMP_InputField _inputField;
    [SerializeField] private TextMeshProUGUI _placeholder;
    [Tooltip("Container of the field, placed on the right of the label when the label is displayed")]
    [SerializeField] private RectTransform _field;
    [Tooltip("Optional button clearing the text, hidden while the text is empty")]
    [SerializeField] private Button _clearButton;
    [Tooltip("Width of the label when displayed, as a fraction of the element")]
    [SerializeField, Range(0f, 1f)] private float _labelWidth = 0.3f;

    private UiTextTarget _placeholderTarget;
    private Action<string> _onValueChanged;
    private Action<string> _onSubmit;
    private bool _isListening;

    public TMP_InputField InputField => _inputField;

    /// <summary>
    /// True while the field is being edited: keyboard shortcuts should be ignored.
    /// </summary>
    public bool IsFocused => _inputField && _inputField.isFocused;

    /// <summary>
    /// Current text. Setting it notifies the callbacks.
    /// </summary>
    public string Value
    {
        get => _inputField ? _inputField.text : string.Empty;
        set
        {
            if (_inputField)
            {
                _inputField.text = value ?? string.Empty;
            }
        }
    }

    private void Awake()
    {
        Listen();
        RefreshClearButton();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        _placeholderTarget?.Release();
    }

    /// <summary>
    /// Registers the field listeners once (also called before Awake when configured early).
    /// </summary>
    private void Listen()
    {
        if (_isListening || !_inputField)
        {
            return;
        }

        _isListening = true;
        _inputField.onValueChanged.AddListener(HandleValueChanged);
        _inputField.onSubmit.AddListener(HandleSubmit);

        if (_clearButton)
        {
            _clearButton.onClick.AddListener(HandleClear);
        }
    }

    /// <summary>
    /// Text displayed while the field is empty (localized or plain).
    /// </summary>
    public UiSearchElement SetPlaceholder(UiText placeholder)
    {
        if (!_placeholder)
        {
            return this;
        }

        _placeholderTarget ??= new UiTextTarget(_placeholder);
        _placeholderTarget.Set(placeholder);

        return this;
    }

    /// <summary>
    /// Maximum number of characters, 0 = unlimited.
    /// </summary>
    public UiSearchElement SetCharacterLimit(int limit)
    {
        if (_inputField)
        {
            _inputField.characterLimit = Mathf.Max(0, limit);
        }

        return this;
    }

    /// <summary>
    /// Adds a callback invoked each time the text is changed (typing, clear button or <see cref="Value"/>).
    /// </summary>
    public UiSearchElement OnValueChanged(Action<string> callback)
    {
        Listen();

        _onValueChanged += callback;

        return this;
    }

    /// <summary>
    /// Adds a callback invoked when the text is submitted (Enter key).
    /// </summary>
    public UiSearchElement OnSubmit(Action<string> callback)
    {
        Listen();

        _onSubmit += callback;

        return this;
    }

    public void SetValueWithoutNotify(string value)
    {
        if (!_inputField)
        {
            return;
        }

        _inputField.SetTextWithoutNotify(value ?? string.Empty);
        RefreshClearButton();
    }

    /// <summary>
    /// Empties the field and notifies the callbacks.
    /// </summary>
    public void Clear()
    {
        Value = string.Empty;
    }

    /// <summary>
    /// Selects the field to type directly in it.
    /// </summary>
    public void Focus()
    {
        if (!_inputField || !_inputField.interactable)
        {
            return;
        }

        _inputField.Select();
        _inputField.ActivateInputField();
    }

    public override void SetInteractable(bool interactable)
    {
        if (_inputField)
        {
            _inputField.interactable = interactable;
        }

        if (_clearButton)
        {
            _clearButton.interactable = interactable;
        }
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);
        Listen();

        if (definition is UiSearchDefinition searchDefinition)
        {
            SetPlaceholder(searchDefinition.Placeholder);
            SetCharacterLimit(searchDefinition.CharacterLimit);
        }

        RefreshClearButton();
    }

    /// <summary>
    /// The field uses the full width without label, else it is placed on the right of the label.
    /// </summary>
    protected override void OnLabelChanged()
    {
        if (!_field || !_label)
        {
            return;
        }

        // The label object is hidden by SetLabel when the text is empty
        var hasLabel = _label.gameObject.activeSelf;

        _field.anchorMin = new Vector2(hasLabel ? _labelWidth : 0f, _field.anchorMin.y);
    }

    private void RefreshClearButton()
    {
        if (_clearButton)
        {
            _clearButton.gameObject.SetActive(!string.IsNullOrEmpty(Value));
        }
    }

    private void HandleValueChanged(string value)
    {
        RefreshClearButton();
        _onValueChanged?.Invoke(value);
    }

    private void HandleSubmit(string value)
    {
        _onSubmit?.Invoke(value);
    }

    private void HandleClear()
    {
        Clear();
        Focus();
    }
}
