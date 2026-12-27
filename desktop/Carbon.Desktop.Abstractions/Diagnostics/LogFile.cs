// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Carbon.Desktop.Abstractions.Diagnostics;

/// <summary>
/// The log of one session on disk, <c>client.log</c>, with the one before kept as <c>client.previous.log</c>. It stops
/// growing at its size. A folder that cannot be written costs the file and nothing else. Any thread calls it.
/// </summary>
public sealed class LogFile : ILogSink, IDisposable
{
    /// <summary>The name of the file of this session.</summary>
    public const string FileName = "client.log";

    /// <summary>The name of the file of the session before.</summary>
    public const string PreviousFileName = "client.previous.log";

    /// <summary>The size a session's file ends at.</summary>
    public const long DefaultMaxBytes = 2L * 1024L * 1024L;

    private static readonly UTF8Encoding s_encoding = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Lock _lock = new();
    private readonly long _maxBytes;
    private StreamWriter? _writer;
    private long _written;

    private LogFile(StreamWriter? writer, long maxBytes)
    {
        _writer = writer;
        _maxBytes = maxBytes;
    }

    /// <summary>Gets a value indicating whether lines still go to the disk.</summary>
    public bool IsWriting
    {
        get
        {
            lock (_lock)
            {
                return _writer is not null;
            }
        }
    }

    /// <summary>Keeps the file of the session before and starts a new one in <paramref name="folder"/>.</summary>
    public static LogFile Open(string folder, long maxBytes = DefaultMaxBytes)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        try
        {
            _ = Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, FileName);
            if (File.Exists(path))
            {
                File.Move(path, Path.Combine(folder, PreviousFileName), overwrite: true);
            }

            // Shared for reading only: the file can be followed while the game runs, and on Windows a second client cannot
            // rename it away, so it goes without a file.
            FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            return new LogFile(new StreamWriter(stream, s_encoding) { AutoFlush = true, NewLine = "\n" }, maxBytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new LogFile(null, maxBytes);
        }
    }

    /// <inheritdoc/>
    public void Take(in LogLine line)
    {
        lock (_lock)
        {
            if (_writer is null)
            {
                return;
            }

            string text = string.Create(CultureInfo.InvariantCulture, $"{line.At:yyyy-MM-dd HH:mm:ss.fff} {(line.IsError ? 'E' : 'I')} {line.Text}");
            long bytes = s_encoding.GetByteCount(text) + 1L;
            if (_written + bytes > _maxBytes)
            {
                this.Write("The log is full; what follows is not written here.");
                this.Close();
                return;
            }

            _written += bytes;
            this.Write(text);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            this.Close();
        }
    }

    private void Write(string text)
    {
        try
        {
            _writer?.WriteLine(text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            this.Close();
        }
    }

    private void Close()
    {
        StreamWriter? writer = _writer;
        _writer = null;
        try
        {
            writer?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A disk that is full or gone loses the rest of the log, never the game.
        }
    }
}
