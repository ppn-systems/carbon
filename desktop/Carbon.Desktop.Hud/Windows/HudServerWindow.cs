// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;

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

    internal sealed override void Sync(IWorldSession session, float dt)
    {
        this.Follow(session, dt);
        TView? active = this.Active(session);
        if (active is not null &&
            ((_shown && this.Content is null) || (!_shown && this.Registry.IsAnotherOpen(this)) || !this.IsInReach(session, active)))
        {
            this.Dismiss(session);
            active = null;
        }

        if (active is null && !_shown && this.KeepsUnsentContent)
        {
            return;
        }

        this.Showing(active, _shown);
        this.Show(active);
        _shown = active is not null;
        this.Followed(session, active);
    }

    internal sealed override void LetGo(IWorldSession session)
    {
        if (this.Active(session) is not null)
        {
            this.Dismiss(session);
        }

        this.Showing(null, _shown);
        this.Show(null);
        _shown = false;
    }

    /// <summary>Reads what came from the server beside the view, such as the answer to a request.</summary>
    internal virtual void Follow(IWorldSession session, float dt)
    {
    }

    /// <summary>Gets the view the server holds open, or <see langword="null"/>.</summary>
    internal abstract TView? Active(IWorldSession session);

    /// <summary>Tells the server the view is closed.</summary>
    internal abstract void Dismiss(IWorldSession session);

    /// <summary>Gets whether the player is still where <paramref name="view"/> may be open.</summary>
    internal abstract bool IsInReach(IWorldSession session, TView view);

    /// <summary>Follows the next view before the window shows it.</summary>
    internal virtual void Showing(TView? next, bool wasShown)
    {
    }

    /// <summary>Follows the frame's view after the window took it.</summary>
    internal virtual void Followed(IWorldSession session, TView? active)
    {
    }
}
