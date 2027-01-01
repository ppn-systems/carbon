// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.Commands;
using Carbon.Runtime.Lifecycle.Operations;
using Carbon.Runtime.Lifecycle.Ticking;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>What watches over the run: the stop countdown, the statistics and their reports, the backups and the sweep.</summary>
internal sealed record ServerMonitoring
{
    public required StopCountdown Countdown { get; init; }

    /// <summary>Gets what asks the server to stop.</summary>
    public required CancellationTokenSource Stop { get; init; }

    public required TickStatistics Statistics { get; init; }

    public required HeartbeatFile? Heartbeat { get; init; }

    public required ServerStatusReporter Status { get; init; }

    public required DatabaseBackupService Backups { get; init; }

    public required AuctionRetentionSweep Sweep { get; init; }
}
