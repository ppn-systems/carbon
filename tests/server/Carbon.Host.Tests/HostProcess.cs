// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// The real host in a folder of its own, on free ports and one SQLite file, with what it writes. A variable given here
/// wins over those every test sets.
/// </summary>
internal sealed class HostProcess : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(90);

    private readonly Process _process = new();
    private readonly ConcurrentQueue<string> _lines = new();
    private readonly ConcurrentQueue<string> _output = new();
    private readonly ConcurrentQueue<string> _errors = new();

    public HostProcess(string directory, string database, IReadOnlyDictionary<string, string> environment, params string[] args)
    {
        HostSignalShutdownTests.Configure(_process.StartInfo, directory, database, HostSignalShutdownTests.FreeTcpPort());
        foreach ((string name, string value) in environment)
        {
            _process.StartInfo.Environment[name] = value;
        }

        foreach (string arg in args)
        {
            _process.StartInfo.ArgumentList.Add(arg);
        }

        _process.OutputDataReceived += (_, e) => this.Record(_output, e.Data);
        _process.ErrorDataReceived += (_, e) => this.Record(_errors, e.Data);
        _ = _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    public int Id => _process.Id;

    public int ExitCode => _process.ExitCode;

    /// <summary>Gets the lines of both streams, as they arrived.</summary>
    public IReadOnlyList<string> Lines => [.. _lines];

    /// <summary>Gets the lines of standard output.</summary>
    public IReadOnlyList<string> Output => [.. _output];

    /// <summary>Gets the lines of standard error.</summary>
    public IReadOnlyList<string> Errors => [.. _errors];

    public string Log => string.Join('\n', _lines);

    public async Task WaitForAsync(string text)
    {
        bool Logged() => _lines.Any(line => line.Contains(text, StringComparison.Ordinal));
        _ = await Eventually.HoldsAsync(() => Logged() || _process.HasExited, pauseMilliseconds: 50, limit: s_timeout).ConfigureAwait(true);
        Logged().Should().BeTrue("the host must write '{0}'; its log:\n{1}", text, this.Log);
    }

    public async Task TypeAsync(string command)
    {
        await _process.StandardInput.WriteLineAsync(command).ConfigureAwait(false);
        await _process.StandardInput.FlushAsync().ConfigureAwait(false);
    }

    /// <summary>Ends standard input, which stops a local world.</summary>
    public void CloseInput() => _process.StandardInput.Close();

    /// <summary>Waits until the process has ended and both streams are read to their end.</summary>
    public Task WaitForExitAsync() => _process.WaitForExitAsync().WaitAsync(s_timeout);

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
        }

        _process.Dispose();
    }

    private void Record(ConcurrentQueue<string> stream, string? line)
    {
        if (line is not null)
        {
            _lines.Enqueue(line);
            stream.Enqueue(line);
        }
    }
}
