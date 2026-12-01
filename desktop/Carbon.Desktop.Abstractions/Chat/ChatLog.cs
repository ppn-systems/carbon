// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Chat scrollback (ADR-058): a fixed-size ring buffer of the newest <see cref="Capacity"/> lines, oldest first, plus
/// unread counts per tab. Adding a line past capacity drops the oldest without allocating. UI thread only.
/// </summary>
public sealed class ChatLog
{
    /// <summary>Default number of lines kept.</summary>
    public const int DefaultCapacity = 200;

    private readonly ChatLine[] _lines;
    private readonly int[] _unread = new int[ChatTabs.Count];
    private int _start;
    private int _count;

    /// <summary>Initializes a new instance of the <see cref="ChatLog"/> class.</summary>
    /// <param name="capacity">Number of lines kept.</param>
    public ChatLog(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _lines = new ChatLine[capacity];
    }

    /// <summary>Gets the number of lines kept.</summary>
    public int Capacity => _lines.Length;

    /// <summary>Gets the number of lines held.</summary>
    public int Count => _count;

    /// <summary>Gets how many lines were ever added (changes whenever the log does).</summary>
    public long Version { get; private set; }

    /// <summary>Gets the <paramref name="index"/>-th line, oldest first.</summary>
    /// <param name="index">0 = oldest held line.</param>
    public ChatLine this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _count);
            return _lines[(_start + index) % _lines.Length];
        }
    }

    /// <summary>Adds a line, dropping the oldest when full, and counts it as unread on every tab that shows it except <paramref name="viewedTab"/>.</summary>
    /// <param name="line">The line.</param>
    /// <param name="viewedTab">The tab on screen.</param>
    public void Add(ChatLine line, ChatTab viewedTab)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (_count < _lines.Length)
        {
            _lines[(_start + _count) % _lines.Length] = line;
            _count++;
        }
        else
        {
            _lines[_start] = line;
            _start = (_start + 1) % _lines.Length;
        }

        this.Version++;
        for (int t = 1; t < ChatTabs.Count; t++)
        {
            ChatTab tab = (ChatTab)t;
            if (tab != viewedTab && ChatTabs.Shows(tab, line.Channel))
            {
                _unread[t]++;
            }
        }
    }

    /// <summary>Gets the unread count of a tab (always 0 for <see cref="ChatTab.All"/>).</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The count.</returns>
    public int Unread(ChatTab tab) => _unread[(int)tab];

    /// <summary>Clears a tab's unread count (the player opened it).</summary>
    /// <param name="tab">The tab.</param>
    public void MarkRead(ChatTab tab) => _unread[(int)tab] = 0;
}
