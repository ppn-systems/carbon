// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.Weather;

namespace Carbon.Application.World.Players;

/// <summary>
/// What goes to a new player once the world lock is released: the sky, their codex, their treasure hunt and the news of
/// their arrival. The sky is read under the lock first.
/// </summary>
internal sealed class PlayerWelcome(
    WorldEnvironmentState environment,
    IWorldClock clock,
    NightState night,
    IWorldOutboundSink sink,
    CodexLoader codex,
    TreasureService treasure,
    EntryAnnouncement announcement)
{
    /// <summary>What the sky was when the player entered.</summary>
    internal readonly record struct Sky(WorldEnvironmentSnapshot Snapshot, bool IsNight, bool IsBloodMoon);

    /// <summary>Reads the sky. Under the world lock.</summary>
    public Sky ReadSkyLocked() => new(environment.Snapshot(clock.CurrentTick), night.IsNight, night.IsBloodMoon);

    /// <summary>Sends it all. Outside the world lock.</summary>
    public void Send(ulong connectionId, PlayerState state, string name, in EnterWorldOutcome outcome, in Sky sky)
    {
        WorldEnvironmentSnapshot snapshot = sky.Snapshot;
        sink.SendWorldEnvironment(connectionId, in snapshot);
        codex.StartHydration(state);
        treasure.StartTreasureLoad(connectionId, state);
        announcement.Announce(connectionId, name, outcome.Power, sky.IsNight, sky.IsBloodMoon);
    }
}
