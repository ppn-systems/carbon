// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Desktop.Abstractions.Configuration.Servers;

/// <summary>Checks whether a game server answers, and how quickly.</summary>
public interface IServerProbe
{
    /// <summary>Returns how long connecting to <paramref name="server"/> took, or <see langword="null"/> when it did not answer.</summary>
    Task<TimeSpan?> ProbeAsync(GameServer server, CancellationToken ct);
}
