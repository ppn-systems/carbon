// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>
/// Bounded sent-message / command history buffer supporting Up/Down navigation with unsent draft preservation (ADR-065).
/// </summary>
public sealed class ChatHistoryBuffer
{
    /// <summary>Maximum number of submitted lines retained in memory.</summary>
    public const int MaxEntries = 50;

    private readonly List<string> _entries = new(MaxEntries);
    private int _cursor = -1;
    private string _draft = string.Empty;

    /// <summary>Gets the number of recorded history entries.</summary>
    internal int Count => _entries.Count;

    /// <summary>Gets whether the player is currently browsing an older history entry rather than their live draft.</summary>
    public bool IsNavigating => _cursor >= 0;

    /// <summary>Gets an entry by chronological index (0 = oldest, <see cref="Count"/> - 1 = newest).</summary>
    public string this[int index] => _entries[index];

    /// <summary>Appends a non-empty submitted input line and resets cursor navigation.</summary>
    public void Record(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            this.ResetNavigation();
            return;
        }

        if (_entries.Count == 0 || !string.Equals(_entries[^1], input, StringComparison.Ordinal))
        {
            if (_entries.Count >= MaxEntries)
            {
                _entries.RemoveAt(0);
            }

            _entries.Add(input);
        }

        this.ResetNavigation();
    }

    /// <summary>Moves one step backward (Up Arrow) toward older history, saving <paramref name="currentInput"/> as the draft.</summary>
    public bool TryStepPrevious(string currentInput, out string text)
    {
        if (_entries.Count == 0)
        {
            text = currentInput ?? string.Empty;
            return false;
        }

        if (_cursor < 0)
        {
            _draft = currentInput ?? string.Empty;
            _cursor = _entries.Count - 1;
            text = _entries[_cursor];
            return true;
        }

        if (_cursor > 0)
        {
            _cursor--;
            text = _entries[_cursor];
            return true;
        }

        text = _entries[0];
        return false;
    }

    /// <summary>Moves one step forward (Down Arrow) toward newer history or back to the unsent draft.</summary>
    public bool TryStepNext(out string text)
    {
        if (_cursor < 0)
        {
            text = string.Empty;
            return false;
        }

        if (_cursor < _entries.Count - 1)
        {
            _cursor++;
            text = _entries[_cursor];
            return true;
        }

        _cursor = -1;
        text = _draft;
        _draft = string.Empty;
        return true;
    }

    /// <summary>Clears any active history cursor and saved draft when typing ends or input is edited manually.</summary>
    public void ResetNavigation()
    {
        _cursor = -1;
        _draft = string.Empty;
    }
}
