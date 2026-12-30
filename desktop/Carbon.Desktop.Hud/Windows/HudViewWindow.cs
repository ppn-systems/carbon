// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>A window over a view the server sends: it opens with the view, closes without one and draws the last one while it fades.</summary>
/// <typeparam name="TView">What the server says the window shows.</typeparam>
public abstract class HudViewWindow<TView> : HudWindow
    where TView : class
{
    private TView? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public TView? Content => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public TView? Displayed => _view;

    /// <summary>
    /// Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>. A window that
    /// <see cref="HudWindow.HoldsItsPlace"/> keeps it: a view that comes late is not shown, and its sender finds it closed.
    /// </summary>
    public void Show(TView? view)
    {
        if (view is null)
        {
            this.Registry.Close(this);
            return;
        }

        if (!this.IsOpen && this.Registry.IsPlaceHeld)
        {
            return;
        }

        _view = view;
        this.Registry.Open(this);
    }

    internal sealed override void OnFadeEnded() => _view = null;
}
