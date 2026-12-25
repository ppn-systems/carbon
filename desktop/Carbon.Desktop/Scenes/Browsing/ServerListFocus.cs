// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu.Browsing;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// Where the keyboard is on the server list page: the ring's stop and the row, with what Tab, Up, Down and a changed list
/// do to them.
/// </summary>
internal sealed class ServerListFocus(ServerBrowser browser, MenuListView view, MenuButtonRing<ServerStop> ring)
{
    private int _listed = -1;

    /// <summary>Gets the row the focus is on while it is on the list.</summary>
    public int Row { get; private set; }

    /// <summary>Gets whether the focus is on the list.</summary>
    public bool IsOnList => ring.Is(ServerStop.List);

    /// <summary>Puts the focus on row <paramref name="index"/>.</summary>
    public void Put(int index)
    {
        ring.Current = ServerStop.List;
        this.Row = index;
    }

    /// <summary>Puts the focus on the chosen server's row when the list was read or has changed.</summary>
    public void Sync()
    {
        if (_listed != browser.Version)
        {
            _listed = browser.Version;
            view.Resize(browser.Servers.Count);
            this.Put(Math.Max(0, browser.SelectedIndex));
            view.Reveal(this.Row);
        }
    }

    // Up and Down stay on the list and Back; from a footer button they return to it.
    public void Step(int step)
    {
        int servers = browser.Servers.Count;
        int count = servers + 1;
        int at = this.IsOnList
            ? (((this.Row + step) % count) + count) % count
            : ring.Is(ServerStop.Back)
                ? (((servers + step) % count) + count) % count
                : step > 0 ? 0 : Math.Max(0, servers - 1);
        if (at >= servers)
        {
            ring.Current = ServerStop.Back;
            return;
        }

        this.Put(at);
        browser.Select(browser.Servers[at]);
        view.Reveal(at);
    }

    // Tab comes back to the list on the chosen server, so the buttons keep acting on it.
    public void Tab(bool reverse)
    {
        ring.Move(reverse);
        if (this.IsOnList)
        {
            this.Row = Math.Max(0, browser.SelectedIndex);
            view.Reveal(this.Row);
        }
    }
}
