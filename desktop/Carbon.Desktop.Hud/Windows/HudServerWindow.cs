// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Hud.Windows;

/// <summary>
/// A window over a view the server holds open. Once a frame it mirrors that view, and it tells the server when the view is
/// not shown: the window was closed, another one stood where it would open, or the player walked out of reach.
/// </summary>
/// <typeparam name="TView">What the server says the window shows.</typeparam>
public abstract class HudServerWindow<TView> : HudViewWindow<TView>
    where TView : class
{
    private bool _shown;

    /// <summary>Gets whether a window the server holds nothing for is left as it is: screenshots show sample contents.</summary>
    internal virtual bool KeepsUnsentContent => false;

    internal sealed override void Sync(float dt)
    {
        this.Follow(dt);
        TView? active = this.Active();
        if (active is not null &&
            ((_shown && this.Content is null) || (!_shown && this.Registry.IsAnotherOpen(this)) || !this.IsInReach(active)))
        {
            this.Dismiss();
            active = null;
        }

        if (active is null && !_shown && this.KeepsUnsentContent)
        {
            return;
        }

        this.Showing(active, _shown);
        this.Show(active);
        _shown = active is not null;
        this.Followed(active);
    }

    internal sealed override void LetGo()
    {
        if (this.Active() is not null)
        {
            this.Dismiss();
        }

        this.Showing(null, _shown);
        this.Show(null);
        _shown = false;
    }

    /// <summary>Reads what came from the server beside the view, such as the answer to a request.</summary>
    internal virtual void Follow(float dt)
    {
    }

    /// <summary>Gets the view the server holds open, or <see langword="null"/>.</summary>
    internal abstract TView? Active();

    /// <summary>Tells the server the view is closed.</summary>
    internal abstract void Dismiss();

    /// <summary>Gets whether the player is still where <paramref name="view"/> may be open.</summary>
    internal abstract bool IsInReach(TView view);

    /// <summary>Follows the next view before the window shows it.</summary>
    internal virtual void Showing(TView? next, bool wasShown)
    {
    }

    /// <summary>Follows the frame's view after the window took it.</summary>
    internal virtual void Followed(TView? active)
    {
    }
}
