// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The tab on screen and how far its log is scrolled.</summary>
internal sealed class ChatTabView
{
    /// <summary>Gets the tab on screen.</summary>
    public ChatTab Tab { get; private set; }

    /// <summary>Gets how many rows the log is scrolled up from the newest.</summary>
    public int ScrollRows { get; private set; }

    /// <summary>Shows a tab at its newest line.</summary>
    public void Show(ChatTab tab)
    {
        this.Tab = tab;
        this.ToNewest();
    }

    /// <summary>Scrolls to the newest line.</summary>
    public void ToNewest() => this.ScrollRows = 0;

    /// <summary>Scrolls by <paramref name="rows"/>, up when positive; never below the newest.</summary>
    public void Scroll(int rows) => this.ScrollRows = Math.Max(0, this.ScrollRows + rows);

    /// <summary>Holds the scroll inside what there is to see.</summary>
    public void Limit(int maxRows) => this.ScrollRows = Math.Clamp(this.ScrollRows, 0, maxRows);
}
