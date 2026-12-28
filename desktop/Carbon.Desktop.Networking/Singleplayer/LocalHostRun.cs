// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>One started <c>Carbon.Host</c> process, its world and the last lines it wrote.</summary>
internal sealed class LocalHostRun(string worldDirectory)
{
    public required Process Process { get; init; }

    public string WorldDirectory { get; } = worldDirectory;

    /// <summary>Gets or sets the world to back up automatically when this run saves and exits cleanly.</summary>
    public LocalWorldEntry? BackupWorld { get; set; }

    /// <summary>Gets the last lines of standard output; lock it to read.</summary>
    public List<string> StdoutTail { get; } = [];

    /// <summary>Gets the last lines of standard error; lock it to read.</summary>
    public List<string> StderrTail { get; } = [];

    /// <summary>Gets or sets the task that ends once standard error has been read to its end.</summary>
    public Task ErrorDrain { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets the task that ends once standard output has been read to its end.</summary>
    public Task OutputDrain { get; set; } = Task.CompletedTask;
}
