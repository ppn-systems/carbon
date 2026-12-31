// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Players.Joining;

/// <summary>What goes to a player who took their lingering character over, once the world lock is released.</summary>
internal sealed class PlayerReturn(
    WorldEnvironmentState environment,
    IWorldClock clock,
    IWorldEnvironmentSink sink,
    ICodexResend codex)
{
    /// <summary>Reads the sky. Under the world lock.</summary>
    public WorldEnvironmentSnapshot ReadSkyLocked() => environment.Snapshot(clock.CurrentTick);

    /// <summary>Sends it. Outside the world lock.</summary>
    public void Send(ulong connectionId, PlayerState state, in WorldEnvironmentSnapshot sky)
    {
        sink.SendWorldEnvironment(connectionId, in sky);
        codex.Resend(state);
    }
}
