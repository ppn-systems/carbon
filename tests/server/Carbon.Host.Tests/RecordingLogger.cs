// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Tests;

/// <summary>Keeps every line logged, each with its exception's message.</summary>
internal sealed class RecordingLogger : ILogger
{
    private readonly List<(LogLevel Level, string Line, Exception? Error)> _entries = [];

    public IReadOnlyList<(LogLevel Level, string Line, Exception? Error)> Entries
    {
        get
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (_entries)
        {
            _entries.Add((logLevel, formatter(state, exception) + " " + exception?.Message, exception));
        }
    }

    public void WaitFor(Predicate<string> wanted) =>
        ReloadFixture.WaitUntil(
            () =>
            {
                foreach ((LogLevel _, string line, Exception? _) in this.Entries)
                {
                    if (wanted(line))
                    {
                        return true;
                    }
                }

                return false;
            },
            "the line is logged");
}
