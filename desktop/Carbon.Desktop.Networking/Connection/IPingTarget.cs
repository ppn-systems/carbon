// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>What <see cref="PingMeter"/> asks.</summary>
internal interface IPingTarget
{
    /// <summary>Gets the link that is up, a new object for each new link; <see langword="null"/> while there is none.</summary>
    object? Link { get; }

    /// <summary>Asks once on <paramref name="link"/> and returns the round trip in milliseconds.</summary>
    Task<double> PingAsync(object link, CancellationToken ct);
}
