// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked world time and weather admin handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminEnvironmentHandler
{
    private readonly AuthoritativeWorld _world;

    public WorldAdminEnvironmentHandler(AuthoritativeWorld world) => _world = world;

    public AdminWorldOutcome SetTimeLocked(AdminWorldRequest req)
    {
        _world.AdminEnvironment.SetTimeOfDayHours(req.FloatArg0, _world.CurrentTick, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _world.AdminEnvironment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new AdminWorldOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    public AdminWorldOutcome AddTimeLocked(AdminWorldRequest req)
    {
        _world.AdminEnvironment.AddTimeTicks(req.IntArg0, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _world.AdminEnvironment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new AdminWorldOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    public AdminWorldOutcome FreezeTimeLocked(AdminWorldRequest req)
    {
        _world.AdminEnvironment.SetFreeze(req.BoolArg, _world.CurrentTick, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _world.AdminEnvironment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new AdminWorldOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture), Flag: _world.AdminEnvironment.IsTimeFrozen);
    }

    public AdminWorldOutcome QueryTimeLocked()
    {
        float hour = _world.AdminEnvironment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            hour.ToString("0.0", CultureInfo.InvariantCulture),
            _world.AdminEnvironment.Weather.ToString().ToLowerInvariant(),
            Flag: _world.AdminEnvironment.IsTimeFrozen);
    }

    public AdminWorldOutcome SetWeatherLocked(AdminWorldRequest req)
    {
        _world.AdminEnvironment.SetWeather(req.Weather);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        return new AdminWorldOutcome(OpStatus.Ok, req.Weather.ToString().ToLowerInvariant());
    }

    private void QueueEnvironmentSyncForAllPlayersLocked()
    {
        WorldEnvironmentSnapshot snapshot = _world.AdminEnvironment.Snapshot(_world.CurrentTick);
        foreach (KeyValuePair<ulong, PlayerState> kvp in _world.AdminPlayers)
        {
            _world.AdminOutbound.Pending.EnvironmentSyncs.Add((kvp.Key, snapshot));
        }
    }
}
