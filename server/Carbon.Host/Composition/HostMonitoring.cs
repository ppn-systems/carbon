// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Commands;
using Carbon.Host.Lifecycle.Operations;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Host.Lifecycle.Ticking;

namespace Carbon.Host.Composition;

/// <summary>What watches over the run: the stop countdown, the statistics and their reports, the backups and the sweep.</summary>
internal sealed record HostMonitoring
{
    public required StopCountdown Countdown { get; init; }

    public required TickStatistics Statistics { get; init; }

    public required HeartbeatFile? Heartbeat { get; init; }

    public required ServerStatusReporter Status { get; init; }

    public required DatabaseBackupService Backups { get; init; }

    public required FinishedBusinessSweep Sweep { get; init; }
}
