// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.App.Hud.Common.Frames;

/// <summary>
/// The HUD's windows, in the order they are drawn in, and the only writer of which one is open. At most one window is open;
/// a window that <see cref="InGameWindow.StaysAbove"/> others (Settings) may stand over it, and one that
/// <see cref="InGameWindow.HoldsItsPlace"/> (the player trade) is not replaced by a late server view. Needs no GL context.
/// </summary>
public sealed class WindowRegistry
{
    private readonly List<InGameWindow> _windows = new();
    private InGameWindow? _window;
    private InGameWindow? _above;

    /// <summary>Gets the window that is drawn, takes the input and closes on Escape, or <see langword="null"/>.</summary>
    public InGameWindow? Current => _above ?? _window;

    /// <summary>Gets whether a window is open.</summary>
    public bool HasOpen => this.Current is not null;

    /// <summary>Gets the window drawn this frame: the open one, or the last one while its closing animation plays.</summary>
    public InGameWindow? Displayed { get; private set; }

    /// <summary>Gets the open and close animation of the windows (drawn only; input uses <see cref="Current"/>).</summary>
    public ModalTransition Transition { get; } = new();

    /// <summary>Gets whether a window covers the HUD: one is open or still leaving.</summary>
    public bool IsCovering => this.HasOpen || this.Transition.IsVisible;

    /// <summary>Gets the registered windows in the order they are drawn in.</summary>
    internal IReadOnlyList<InGameWindow> All => _windows;

    /// <summary>Gets whether the open window <see cref="InGameWindow.HoldsItsPlace"/>.</summary>
    internal bool IsPlaceHeld => _window?.HoldsItsPlace == true;

    /// <summary>Gets whether a window stands over <paramref name="window"/>.</summary>
    internal bool IsCovered(InGameWindow window) => _above is not null && !ReferenceEquals(_above, window);

    /// <summary>Gets whether a window other than <paramref name="window"/> stands where it would open.</summary>
    internal bool IsAnotherOpen(InGameWindow window) => _window is not null && !ReferenceEquals(_window, window);

    /// <summary>Gets whether <paramref name="window"/> is open, on top or under the window that stays above it.</summary>
    public bool IsOpen(InGameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return ReferenceEquals(window, _window) || ReferenceEquals(window, _above);
    }

    /// <summary>Opens <paramref name="window"/> in the place of the open one; an open window is left as it is.</summary>
    public void Open(InGameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (this.IsOpen(window))
        {
            return;
        }

        if (window.StaysAbove)
        {
            this.CloseIfOpen(_above);
            _above = window;
        }
        else
        {
            _above?.OnAnotherOpened();
            this.CloseIfOpen(_window);
            _window = window;
        }

        window.OnOpened();
    }

    /// <summary>Closes <paramref name="window"/>; nothing when it is not open.</summary>
    public void Close(InGameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (ReferenceEquals(window, _window))
        {
            _window = null;
        }
        else if (ReferenceEquals(window, _above))
        {
            _above = null;
        }
        else
        {
            return;
        }

        window.OnClosed();
    }

    /// <summary>Puts away every open window whose station or NPC the player has walked away from.</summary>
    public void CloseOutOfReach()
    {
        this.CloseIfOutOfReach(_above);
        this.CloseIfOutOfReach(_window);
    }

    private void CloseIfOutOfReach(InGameWindow? window)
    {
        if (window is not null && !window.StaysOpen())
        {
            this.Close(window);
        }
    }

    /// <summary>
    /// Lets go of what the server holds open for any window (<see cref="InGameWindow.LetGo"/>): views that came after their
    /// window closed too.
    /// </summary>
    public void LetGoAll()
    {
        for (int i = 0; i < _windows.Count; i++)
        {
            _windows[i].LetGo();
        }
    }

    /// <summary>Closes every window.</summary>
    public void CloseAll()
    {
        this.CloseIfOpen(_above);
        this.CloseIfOpen(_window);
    }

    /// <summary>Closes every window but <paramref name="window"/>.</summary>
    internal void CloseOthers(InGameWindow window)
    {
        if (!ReferenceEquals(window, _above))
        {
            this.CloseIfOpen(_above);
        }

        if (!ReferenceEquals(window, _window))
        {
            this.CloseIfOpen(_window);
        }
    }

    /// <summary>Steps the animation once a frame and lets a window that has gone forget what it showed.</summary>
    /// <param name="frameDt">Frame seconds.</param>
    public void Step(float frameDt)
    {
        InGameWindow? current = this.Current;
        if (current is not null && !ReferenceEquals(current, this.Displayed))
        {
            this.Forget(this.Displayed);
            this.Displayed = current;
        }

        this.Transition.Step(current is not null, frameDt);
        if (current is null && !this.Transition.IsVisible)
        {
            this.Forget(this.Displayed);
            this.Displayed = null;
        }
    }

    internal T Register<T>(T window)
        where T : InGameWindow
    {
        ArgumentNullException.ThrowIfNull(window);
        _windows.Add(window);
        window.Join(this, _windows.Count);
        return window;
    }

    private void CloseIfOpen(InGameWindow? window)
    {
        if (window is not null)
        {
            this.Close(window);
        }
    }

    private void Forget(InGameWindow? window)
    {
        if (window is not null && !this.IsOpen(window))
        {
            window.OnFadeEnded();
        }
    }
}
