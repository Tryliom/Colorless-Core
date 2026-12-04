using TMPro;
using UnityEngine;
using UnityEngine.Localization;

/// <summary>
/// Applies a <see cref="UiText"/> to a TMP text. In play mode, localized texts stay updated when the locale changes.
/// <see cref="Release"/> must be called when the owner is destroyed.
/// </summary>
public class UiTextTarget
{
    private readonly TMP_Text _target;

    private UiText _text;
    private LocalizedString _subscribed;
    private LocalizedString.ChangeHandler _handler;

    public UiText Text => _text;

    public UiTextTarget(TMP_Text target)
    {
        _target = target;
    }

    /// <summary>
    /// Displays the text. Returns false when the text is empty.
    /// </summary>
    public bool Set(UiText text)
    {
        Release();

        _text = text;

        if (!_target)
        {
            return false;
        }

        if (text == null || text.IsEmpty)
        {
            _target.text = string.Empty;

            return false;
        }

        if (Application.isPlaying && text.UseLocalization)
        {
            // The handler is invoked as soon as the string is loaded, then on each locale change
            _handler ??= OnStringChanged;
            _subscribed = text.Localized;
            _subscribed.StringChanged += _handler;
        }
        else
        {
            _target.text = text.Resolve();
            UiPixelPerfectSprites.Ensure(_target, _target.text);
        }

        return true;
    }

    /// <summary>
    /// Re-applies the current text.
    /// </summary>
    public void Refresh()
    {
        if (_subscribed != null)
        {
            _subscribed.RefreshString();
        }
        else
        {
            Set(_text);
        }
    }

    /// <summary>
    /// Stops listening to locale changes.
    /// </summary>
    public void Release()
    {
        if (_subscribed == null)
        {
            return;
        }

        _subscribed.StringChanged -= _handler;
        _subscribed = null;
    }

    private void OnStringChanged(string value)
    {
        if (_target)
        {
            _target.text = value;
            UiPixelPerfectSprites.Ensure(_target, value);
        }
    }
}
