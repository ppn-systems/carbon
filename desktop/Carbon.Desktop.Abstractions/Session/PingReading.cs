// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Session;

/// <summary>The round trip to the server as it is told to the player, in whole milliseconds.</summary>
/// <param name="State">Whether there is anything to show.</param>
/// <param name="Milliseconds">The number to show: the median of the last three answers.</param>
/// <param name="Average">The average of the answers of the last minute.</param>
/// <param name="Worst">The slowest answer of the last minute.</param>
/// <param name="Lost">How many pings of the last minute got no answer in time.</param>
public readonly record struct PingReading(PingState State, int Milliseconds, int Average, int Worst, int Lost)
{
    /// <summary>A server with no number to show.</summary>
    public static PingReading Unknown => new(PingState.Unknown, 0, 0, 0, 0);
}
