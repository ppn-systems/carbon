// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace Carbon.Desktop.Abstractions.Diagnostics;

/// <summary>
/// The writer put in the place of <see cref="Console.Out"/> or <see cref="Console.Error"/>: all it is given goes on to the
/// stream there was, and every whole line to the sinks. One call is never torn by another thread's.
/// </summary>
public sealed class LogWriter : TextWriter
{
    private readonly Lock _lock = new();
    private readonly StringBuilder _line = new();
    private readonly TextWriter _before;
    private readonly IReadOnlyList<ILogSink> _sinks;
    private readonly TimeProvider _time;
    private readonly bool _isError;

    /// <summary>Initializes a writer over <paramref name="before"/>.</summary>
    /// <param name="before">The stream there was.</param>
    /// <param name="sinks">Who takes each whole line.</param>
    /// <param name="time">The clock the lines are stamped by.</param>
    /// <param name="isError">Whether this is the error stream.</param>
    public LogWriter(TextWriter before, IReadOnlyList<ILogSink> sinks, TimeProvider time, bool isError)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(sinks);
        ArgumentNullException.ThrowIfNull(time);
        _before = before;
        _sinks = sinks;
        _time = time;
        _isError = isError;
    }

    /// <inheritdoc/>
    public override Encoding Encoding => _before.Encoding;

    /// <inheritdoc/>
    public override void Write(char value)
    {
        lock (_lock)
        {
            _before.Write(value);
            this.Gather(new ReadOnlySpan<char>(in value));
        }
    }

    /// <inheritdoc/>
    public override void Write(string? value) => this.Write(value.AsSpan());

    /// <inheritdoc/>
    public override void Write(char[] buffer, int index, int count) => this.Write(buffer.AsSpan(index, count));

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<char> buffer)
    {
        lock (_lock)
        {
            _before.Write(buffer);
            this.Gather(buffer);
        }
    }

    /// <inheritdoc/>
    public override void WriteLine() => this.WriteLine(ReadOnlySpan<char>.Empty);

    /// <inheritdoc/>
    public override void WriteLine(string? value) => this.WriteLine(value.AsSpan());

    /// <inheritdoc/>
    public override void WriteLine(ReadOnlySpan<char> buffer)
    {
        lock (_lock)
        {
            _before.WriteLine(buffer);
            this.Gather(buffer);
            this.Gather("\n");
        }
    }

    /// <inheritdoc/>
    public override void Flush()
    {
        lock (_lock)
        {
            _before.Flush();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _before.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Gather(ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            int end = text.IndexOf('\n');
            if (end < 0)
            {
                _ = _line.Append(text);
                return;
            }

            _ = _line.Append(text[..end]);
            this.Hand();
            text = text[(end + 1)..];
        }
    }

    private void Hand()
    {
        if (_line.Length > 0 && _line[^1] == '\r')
        {
            _line.Length--;
        }

        LogLine line = new(_time.GetLocalNow(), _line.ToString(), _isError);
        _ = _line.Clear();
        for (int i = 0; i < _sinks.Count; i++)
        {
            _sinks[i].Take(in line);
        }
    }
}
