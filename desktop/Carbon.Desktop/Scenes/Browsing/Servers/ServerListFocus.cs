// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Menu.Browsing.Servers;

namespace Carbon.Desktop.Scenes.Browsing.Servers;

/// <summary>
/// Where the keyboard is on the server list page: the ring's stop and the row, with what Tab, Up, Down and a changed list
/// do to them.
/// </summary>
internal sealed class ServerListFocus(ServerBrowser browser, MenuListView view, MenuButtonRing<ServerStop> ring)
{
    private int _listed = -1;
    private int _rows = -1;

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

    /// <summary>
    /// Takes the rows and sizes the view to them; nothing else takes them, so the view never runs past them. Puts the focus
    /// on the chosen server's row when the list was read or has changed. A world nearby that comes or goes
    /// moves neither the focused stop nor the scrolled place: the focus only follows its row.
    /// </summary>
    public void Sync()
    {
        browser.TakeRows();
        ServerRows rows = browser.Rows;
        if (_listed != browser.Version)
        {
            _listed = browser.Version;
            _rows = rows.Version;
            view.Resize(rows.All.Count);
            this.Put(Math.Max(0, rows.IndexOf(browser.Selected)));
            view.Reveal(this.Row);
        }
        else if (_rows != rows.Version)
        {
            _rows = rows.Version;
            view.Resize(rows.All.Count);
            int chosen = rows.IndexOf(browser.Selected);
            this.Row = chosen >= 0 ? chosen : this.ChoosableFrom(Math.Min(this.Row, rows.All.Count - 1), -1);
        }
    }

    // Up and Down stay on the list and Back; from a footer button they return to it.
    public void Step(int step)
    {
        IReadOnlyList<ServerRow> rows = browser.Rows.All;
        int count = rows.Count + 1;
        int at = this.IsOnList
            ? (((this.Row + step) % count) + count) % count
            : ring.Is(ServerStop.Back)
                ? (((rows.Count + step) % count) + count) % count
                : step > 0 ? 0 : Math.Max(0, rows.Count - 1);

        // The lines that cannot be chosen are stepped over.
        while (at < rows.Count && !rows[at].CanChoose)
        {
            at = (((at + step) % count) + count) % count;
        }

        if (at >= rows.Count)
        {
            ring.Current = ServerStop.Back;
            return;
        }

        this.Put(at);
        browser.Select(rows[at].Server!);
        view.Reveal(at);
    }

    // Tab comes back to the list on the chosen server, so the buttons keep acting on it.
    public void Tab(bool reverse)
    {
        ring.Move(reverse);
        if (this.IsOnList)
        {
            this.Row = Math.Max(0, browser.Rows.IndexOf(browser.Selected));
            view.Reveal(this.Row);
        }
    }

    // The nearest row at or before (step -1) that can be chosen; the first row is a server.
    private int ChoosableFrom(int row, int step)
    {
        IReadOnlyList<ServerRow> rows = browser.Rows.All;
        while (row > 0 && !rows[row].CanChoose)
        {
            row += step;
        }

        return Math.Max(0, row);
    }
}
