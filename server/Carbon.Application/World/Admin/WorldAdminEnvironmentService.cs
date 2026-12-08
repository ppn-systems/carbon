// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked world time, weather, lunar, and night-event admin handler for <see cref="AuthoritativeWorld"/> (ADR-065, ADR-068).
/// </summary>
internal sealed class WorldAdminEnvironmentService
{
    private readonly IWorldAdminContext _world;

    public WorldAdminEnvironmentService(IWorldAdminContext world) => _world = world;

    public WorldAdminOutcome SetTimeLocked(WorldAdminRequest req)
    {
        _world.Environment.SetTimeOfDayHours(req.FloatArg0, _world.CurrentTick, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _world.Environment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new WorldAdminOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome AddTimeLocked(WorldAdminRequest req)
    {
        _world.Environment.AddTimeTicks(req.IntArg0, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _world.Environment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new WorldAdminOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome FreezeTimeLocked(WorldAdminRequest req)
    {
        _world.Environment.SetFreeze(req.BoolArg, _world.CurrentTick, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _world.Environment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new WorldAdminOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture), Flag: _world.Environment.IsTimeFrozen);
    }

    public WorldAdminOutcome QueryTimeLocked()
    {
        float hour = _world.Environment.ComputeTimeOfDayHours(_world.CurrentTick, _world.TickRate);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            hour.ToString("0.0", CultureInfo.InvariantCulture),
            _world.Environment.Weather.ToString().ToLowerInvariant(),
            Flag: _world.Environment.IsTimeFrozen);
    }

    public WorldAdminOutcome SetWeatherLocked(WorldAdminRequest req)
    {
        _world.Environment.SetWeather(req.Weather);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        return new WorldAdminOutcome(OpStatus.Ok, req.Weather.ToString().ToLowerInvariant());
    }

    public WorldAdminOutcome QueryMoonLocked()
    {
        int day = _world.Environment.ComputeDayNumber(_world.CurrentTick, _world.TickRate);
        MoonPhase moon = _world.Environment.ResolveMoonPhase(_world.CurrentTick, _world.TickRate);
        bool isManual = WorldEnvironmentSync.TryDecodeMoonPhaseOverride(_world.Environment.MoonPhaseOverride, out _);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            day.ToString(CultureInfo.InvariantCulture),
            MoonToken(moon),
            Flag: isManual);
    }

    public WorldAdminOutcome SetMoonLocked(WorldAdminRequest req)
    {
        byte raw = req.IntArg0 is >= 1 and <= 8 ? (byte)req.IntArg0 : WorldEnvironmentSync.AutoMoonPhase;
        _world.Environment.SetMoonPhaseOverride(raw);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        MoonPhase moon = _world.Environment.ResolveMoonPhase(_world.CurrentTick, _world.TickRate);
        bool isManual = WorldEnvironmentSync.TryDecodeMoonPhaseOverride(_world.Environment.MoonPhaseOverride, out _);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            MoonToken(moon),
            Flag: isManual);
    }

    public WorldAdminOutcome SetNightEventLocked(WorldAdminRequest req)
    {
        NightEventKind kind = req.IntArg0 == (long)NightEventKind.BloodMoon ? NightEventKind.BloodMoon : NightEventKind.None;
        _world.Environment.SetNightEventManual(kind, _world.CurrentTick, _world.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        string eventToken = _world.Environment.ActiveNightEvent == NightEventKind.BloodMoon
            ? CommandFeedbackTokens.BloodMoon
            : CommandFeedbackTokens.None;
        string phaseToken = _world.Environment.NightEventPhase switch
        {
            NightEventPhase.Warning => CommandFeedbackTokens.Warning,
            NightEventPhase.Active => CommandFeedbackTokens.Active,
            NightEventPhase.None or _ => CommandFeedbackTokens.None,
        };
        return new WorldAdminOutcome(OpStatus.Ok, eventToken, phaseToken);
    }

    private static string MoonToken(MoonPhase phase) => phase switch
    {
        MoonPhase.FullMoon => "full",
        MoonPhase.WaningGibbous => "waning_gibbous",
        MoonPhase.LastQuarter => "last_quarter",
        MoonPhase.WaningCrescent => "waning_crescent",
        MoonPhase.NewMoon => "new",
        MoonPhase.WaxingCrescent => "waxing_crescent",
        MoonPhase.FirstQuarter => "first_quarter",
        MoonPhase.WaxingGibbous => "waxing_gibbous",
        _ => "full",
    };

    private void QueueEnvironmentSyncForAllPlayersLocked()
    {
        WorldEnvironmentSnapshot snapshot = _world.Environment.Snapshot(_world.CurrentTick);
        foreach (KeyValuePair<ulong, PlayerState> kvp in _world.Players)
        {
            _world.Outbound.Pending.EnvironmentSyncs.Add((kvp.Key, snapshot));
        }
    }
}
