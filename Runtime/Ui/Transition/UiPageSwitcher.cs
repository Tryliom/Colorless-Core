using System;

/// <summary>
/// Navigation between the pages of a menu, each page being a <see cref="UiTransitionGroup"/>:
/// the current page plays its transition out, then the next one plays its transition in.
/// Opening another page while switching reverses or redirects the transition.
/// </summary>
public class UiPageSwitcher
{
    private UiTransitionGroup _current;

    /// <summary>
    /// Page shown or being shown.
    /// </summary>
    public UiTransitionGroup Current => _current;

    public UiPageSwitcher(UiTransitionGroup initialPage)
    {
        _current = initialPage;
    }

    /// <summary>
    /// Makes <paramref name="page"/> the current page without transition: the visibility of the pages is set by the caller
    /// (e.g. <see cref="UiTransitionGroup.SetVisibleInstant"/>), a pending switch is cancelled.
    /// </summary>
    public void SetCurrent(UiTransitionGroup page)
    {
        _current = page;
    }

    /// <summary>
    /// Hides the current page then shows <paramref name="page"/>. <paramref name="onPreviousHidden"/> is called between both,
    /// to close or prepare what the pages contain (it is not called when another page is opened before).
    /// </summary>
    public void Open(UiTransitionGroup page, Action onPreviousHidden = null)
    {
        var previous = _current;

        _current = page;

        if (!previous || previous == page)
        {
            onPreviousHidden?.Invoke();
            page.Show();
            page.RequestFocus();

            return;
        }

        previous.Hide(() =>
        {
            if (_current != page)
            {
                return;
            }

            onPreviousHidden?.Invoke();
            page.Show();
            page.RequestFocus();
        });
    }
}
