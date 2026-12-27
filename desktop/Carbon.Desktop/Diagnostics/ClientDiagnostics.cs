// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Diagnostics;

namespace Carbon.Desktop.Diagnostics;

/// <summary>What a run of the client keeps for finding its faults.</summary>
/// <param name="ring">The last lines printed.</param>
/// <param name="logFolder">Where the log files are; <see cref="string.Empty"/> when there are none.</param>
internal sealed class ClientDiagnostics(LogRing ring, string logFolder)
{
    /// <summary>Gets the last lines printed.</summary>
    public LogRing Ring { get; } = ring;

    /// <summary>Gets where the log files are, empty when there are none.</summary>
    public string LogFolder { get; } = logFolder;

    /// <summary>Gets or sets whether a frame has been drawn: from then on a fault is no failed start.</summary>
    public bool HasDrawn { get; set; }

    /// <summary>Diagnostics with nothing kept, for tools and tests.</summary>
    public static ClientDiagnostics None() => new(new LogRing(), string.Empty);
}
