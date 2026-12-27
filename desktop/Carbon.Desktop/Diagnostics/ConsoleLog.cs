// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Abstractions.Diagnostics;

namespace Carbon.Desktop.Diagnostics;

/// <summary>What the program prints, kept: the file of the session and the last lines in memory.</summary>
internal sealed class ConsoleLog : IDisposable
{
    private readonly TimeProvider _time;
    private readonly LogFile? _file;
    private readonly ILogSink[] _sinks;
    // Kept, never disposed: they stand in the console's place for as long as the program runs.
    private readonly List<TextWriter> _inPlace = new(2);

    private ConsoleLog(LogRing ring, LogFile? file, TimeProvider time)
    {
        this.Ring = ring;
        _file = file;
        _time = time;
        _sinks = file is null ? [ring] : [file, ring];
    }

    /// <summary>Gets the last lines.</summary>
    public LogRing Ring { get; }

    /// <summary>A log that also writes to a file in <paramref name="folder"/>, stamped by <paramref name="time"/>.</summary>
    public static ConsoleLog Open(string folder, TimeProvider time) => new(new LogRing(), LogFile.Open(folder), time);

    /// <summary>Gets the writer to put in the place of <paramref name="before"/>.</summary>
    public TextWriter Over(TextWriter before, bool isError) => new LogWriter(before, _sinks, _time, isError);

    /// <summary>Puts the log over the console's two streams; the one place the program does it.</summary>
    public void TakeConsole()
    {
        _inPlace.Add(this.Over(Console.Out, isError: false));
        _inPlace.Add(this.Over(Console.Error, isError: true));
        Console.SetOut(_inPlace[0]);
        Console.SetError(_inPlace[1]);
    }

    /// <inheritdoc/>
    public void Dispose() => _file?.Dispose();
}
