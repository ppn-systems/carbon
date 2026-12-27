// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Desktop.Abstractions.Diagnostics;

/// <summary>The last lines the program printed, kept in memory for the debug panel. Any thread calls it.</summary>
public sealed class LogRing : ILogSink
{
    /// <summary>How many lines are kept.</summary>
    public const int Capacity = 200;

    private readonly Lock _lock = new();
    private readonly LogLine[] _lines = new LogLine[Capacity];
    private long _taken;

    /// <summary>Gets how many lines were ever taken; it changes when what <see cref="CopyLatest"/> gives does.</summary>
    public long Revision => Interlocked.Read(ref _taken);

    /// <inheritdoc/>
    public void Take(in LogLine line)
    {
        lock (_lock)
        {
            _lines[(int)(_taken % Capacity)] = line;
            _ = Interlocked.Increment(ref _taken);
        }
    }

    /// <summary>Writes the newest lines into <paramref name="into"/>, oldest of them first, and returns how many.</summary>
    public int CopyLatest(Span<LogLine> into)
    {
        lock (_lock)
        {
            int count = (int)Math.Min(Math.Min(_taken, Capacity), into.Length);
            for (int i = 0; i < count; i++)
            {
                into[i] = _lines[(int)((_taken - count + i) % Capacity)];
            }

            return count;
        }
    }
}
