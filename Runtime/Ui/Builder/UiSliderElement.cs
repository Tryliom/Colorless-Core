using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Slider element with an input field displaying the value, which can also be edited directly.
/// The label is on the left and the field (value + slider) on the right, like the toggles and the dropdowns.
/// The value can be bound to a getter/setter (code) or to a member (editor).
/// </summary>
public class UiSliderElement : UiElement
{
    [SerializeField] private Slider _slider;
    [SerializeField] private TMP_InputField _inputField;
    [Tooltip("Container of the value and the slider, placed on the right of the label when the label is displayed")]
    [SerializeField] private RectTransform _field;
    [Tooltip("Start of the field when the label is displayed, as a fraction of the element")]
    [SerializeField, Range(0f, 1f)] private float _labelWidth = 0.55f;

    private UiValueFormat _format = UiValueFormat.Percent;
    private float _step;
    private bool _suppressNotify;

    private Func<float> _getter;
    private Action<float> _setter;
    private Action<float> _onValueChanged;
    private UiMemberBinding _binding;
    private bool _isListening;

    public Slider Slider => _slider;

    /// <summary>
    /// Current value. Setting it notifies the bindings and callbacks.
    /// </summary>
    public float Value
    {
        get => _slider.value;
        set => _slider.value = Snap(value);
    }

    /// <summary>
    /// False when the slider only shows its value.
    /// </summary>
    public bool IsInteractable => _slider.IsInteractable();

    private void Awake()
    {
        Listen();
    }

    /// <summary>
    /// Moves the value to the next multiple of <paramref name="ratio"/> of the range in <paramref name="direction"/>
    /// (at least one step of the slider).
    /// </summary>
    public void Nudge(float direction, float ratio)
    {
        var size = Mathf.Max((_slider.maxValue - _slider.minValue) * ratio, _step, _slider.wholeNumbers ? 1f : 0f);
        var units = (_slider.value - _slider.minValue) / size;
        // Already on a multiple, with the imprecision of the floats
        var next = direction > 0f ? Mathf.Floor(units + 0.01f) + 1f : Mathf.Ceil(units - 0.01f) - 1f;

        Value = _slider.minValue + next * size;
    }

    /// <summary>
    /// Registers the UI listeners once (also called before Awake when bound early).
    /// </summary>
    private void Listen()
    {
        if (_isListening)
        {
            return;
        }

        _isListening = true;
        _slider.onValueChanged.AddListener(HandleSliderChanged);

        if (_inputField)
        {
            _inputField.onEndEdit.AddListener(HandleInputEndEdit);
        }
    }

    /// <summary>
    /// Configures the range, the display format and the snapping step (0 = no snapping).
    /// </summary>
    public UiSliderElement Setup(float min, float max, UiValueFormat format = UiValueFormat.Percent, float step = 0f)
    {
        if (max <= min)
        {
            min = 0f;
            max = 1f;
        }

        _format = format;
        _step = Mathf.Max(0f, step);
        _slider.wholeNumbers = format == UiValueFormat.Integer && (_step <= 0f || Mathf.Approximately(_step, Mathf.Round(_step)));

        // Changing the range may clamp the value and invoke onValueChanged
        _suppressNotify = true;
        _slider.minValue = min;
        _slider.maxValue = max;
        _suppressNotify = false;

        UpdateInputField();

        return this;
    }

    /// <summary>
    /// Binds the slider to a variable through a getter and a setter, then displays the current value.
    /// </summary>
    public UiSliderElement Bind(Func<float> getter, Action<float> setter)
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
    public UiSliderElement OnValueChanged(Action<float> callback)
    {
        Listen();

        _onValueChanged += callback;

        return this;
    }

    public void SetValueWithoutNotify(float value)
    {
        _slider.SetValueWithoutNotify(Snap(value));

        UpdateInputField();
    }

    public override void Refresh()
    {
        if (_getter != null)
        {
            SetValueWithoutNotify(_getter());
        }
        else if (_binding != null && _binding.TryGet<float>(out var value))
        {
            SetValueWithoutNotify(value);
        }
        else
        {
            UpdateInputField();
        }
    }

    public override void SetInteractable(bool interactable)
    {
        _slider.interactable = interactable;

        if (_inputField)
        {
            _inputField.interactable = interactable;
        }
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);
        Listen();

        if (definition is UiSliderDefinition sliderDefinition)
        {
            _binding = sliderDefinition.Binding;

            Setup(sliderDefinition.Min, sliderDefinition.Max, sliderDefinition.Format, sliderDefinition.Step);
            SetValueWithoutNotify(sliderDefinition.DefaultValue);
        }

        Refresh();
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

    private float Snap(float value)
    {
        value = Mathf.Clamp(value, _slider.minValue, _slider.maxValue);

        if (_step <= 0f)
        {
            return value;
        }

        var snapped = _slider.minValue + Mathf.Round((value - _slider.minValue) / _step) * _step;

        return Mathf.Clamp(snapped, _slider.minValue, _slider.maxValue);
    }

    private void UpdateInputField()
    {
        if (!_inputField)
        {
            return;
        }

        _inputField.SetTextWithoutNotify(UiValueFormatter.Format(_slider.value, _format));
    }

    private void HandleSliderChanged(float value)
    {
        if (_suppressNotify)
        {
            return;
        }

        var snapped = Snap(value);

        if (!Mathf.Approximately(snapped, value))
        {
            _slider.SetValueWithoutNotify(snapped);
        }

        UpdateInputField();

        if (_setter != null)
        {
            _setter(snapped);
        }
        else
        {
            _binding?.Set(snapped);
        }

        _onValueChanged?.Invoke(snapped);
    }

    private void HandleInputEndEdit(string text)
    {
        if (UiValueFormatter.TryParse(text, _format, out var value))
        {
            // Triggers HandleSliderChanged when the value differs
            Value = value;
        }

        UpdateInputField();
    }
}
