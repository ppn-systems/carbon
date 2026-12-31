// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>Numbers the changes of the open window: one opening, closing or taking the place of another.</summary>
public sealed class WindowNumbering
{
    private object? _open;
    private uint _serial;

    /// <summary>Gets the number after a look at what is open now.</summary>
    /// <param name="open">The open window, or <see langword="null"/>.</param>
    public uint Look(object? open)
    {
        if (!ReferenceEquals(open, _open))
        {
            _open = open;
            _serial++;
        }

        return _serial;
    }
}
