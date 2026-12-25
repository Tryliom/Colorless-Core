using TMPro;
using UnityEngine;

/// <summary>
/// Line with a name on the left (label) and a value on the right, e.g. a stat.
/// </summary>
public class UiValueElement : UiElement
{
    [SerializeField] private TextMeshProUGUI _value;

    private UiTextTarget _valueTarget;

    public TextMeshProUGUI Value => _value;

    protected override void OnDestroy()
    {
        base.OnDestroy();
        _valueTarget?.Release();
    }

    public UiValueElement SetValue(UiText value)
    {
        if (!_value)
        {
            return this;
        }

        _valueTarget ??= new UiTextTarget(_value);
        _valueTarget.Set(value);

        return this;
    }

    public override void Refresh()
    {
        base.Refresh();
        _valueTarget?.Refresh();
    }

    public override void ApplyDefinition(UiElementDefinition definition)
    {
        base.ApplyDefinition(definition);

        if (definition is UiValueDefinition valueDefinition)
        {
            SetValue(valueDefinition.Value);
        }
    }
}
