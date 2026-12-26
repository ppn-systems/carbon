// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Replication;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked world time, weather, lunar, and night-event admin handler for <see cref="AuthoritativeWorld"/> (ADR-065, ADR-068).
/// </summary>
internal sealed class WorldAdminEnvironmentService : IAdminAct
{
    private readonly ushort _tickRate;
    private readonly WorldEnvironmentState _environment;
    private readonly PlayerRegistry _players;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;

    public WorldAdminEnvironmentService(
        ushort tickRate,
        WorldEnvironmentState environment,
        PlayerRegistry players,
        OutboundTickBuffer outbound,
        IWorldClock clock)
    {
        _tickRate = tickRate;
        _environment = environment;
        _players = players;
        _outbound = outbound;
        _clock = clock;
    }

    public ReadOnlySpan<WorldAdminActionKind> Kinds =>
    [
        WorldAdminActionKind.SetTime,
        WorldAdminActionKind.AddTime,
        WorldAdminActionKind.FreezeTime,
        WorldAdminActionKind.QueryTime,
        WorldAdminActionKind.SetWeather,
        WorldAdminActionKind.QueryMoon,
        WorldAdminActionKind.SetMoon,
        WorldAdminActionKind.SetNightEvent,
    ];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.SetTime ? this.SetTimeLocked(request)
        : request.Kind == WorldAdminActionKind.AddTime ? this.AddTimeLocked(request)
        : request.Kind == WorldAdminActionKind.FreezeTime ? this.FreezeTimeLocked(request)
        : request.Kind == WorldAdminActionKind.QueryTime ? this.QueryTimeLocked()
        : request.Kind == WorldAdminActionKind.SetWeather ? this.SetWeatherLocked(request)
        : request.Kind == WorldAdminActionKind.QueryMoon ? this.QueryMoonLocked()
        : request.Kind == WorldAdminActionKind.SetMoon ? this.SetMoonLocked(request)
        : this.SetNightEventLocked(request);

    private WorldAdminOutcome SetTimeLocked(WorldAdminRequest req)
    {
        _environment.SetTimeOfDayHours(req.FloatArg0, _clock.CurrentTick, _tickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _environment.ComputeTimeOfDayHours(_clock.CurrentTick, _tickRate);
        return new WorldAdminOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome AddTimeLocked(WorldAdminRequest req)
    {
        _environment.AddTimeTicks(req.IntArg0, _tickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _environment.ComputeTimeOfDayHours(_clock.CurrentTick, _tickRate);
        return new WorldAdminOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome FreezeTimeLocked(WorldAdminRequest req)
    {
        _environment.SetFreeze(req.BoolArg, _clock.CurrentTick, _tickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _environment.ComputeTimeOfDayHours(_clock.CurrentTick, _tickRate);
        return new WorldAdminOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture), Flag: _environment.IsTimeFrozen);
    }

    private WorldAdminOutcome QueryTimeLocked()
    {
        float hour = _environment.ComputeTimeOfDayHours(_clock.CurrentTick, _tickRate);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            hour.ToString("0.0", CultureInfo.InvariantCulture),
            _environment.Weather.ToString().ToLowerInvariant(),
            Flag: _environment.IsTimeFrozen);
    }

    private WorldAdminOutcome SetWeatherLocked(WorldAdminRequest req)
    {
        _environment.SetWeather(req.Weather);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        return new WorldAdminOutcome(OpStatus.Ok, req.Weather.ToString().ToLowerInvariant());
    }

    private WorldAdminOutcome QueryMoonLocked()
    {
        int day = _environment.ComputeDayNumber(_clock.CurrentTick, _tickRate);
        MoonPhase moon = _environment.ResolveMoonPhase(_clock.CurrentTick, _tickRate);
        bool isManual = WorldEnvironmentSync.TryDecodeMoonPhaseOverride(_environment.MoonPhaseOverride, out _);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            day.ToString(CultureInfo.InvariantCulture),
            MoonToken(moon),
            Flag: isManual);
    }

    private WorldAdminOutcome SetMoonLocked(WorldAdminRequest req)
    {
        byte raw = req.IntArg0 is >= 1 and <= 8 ? (byte)req.IntArg0 : WorldEnvironmentSync.AutoMoonPhase;
        _environment.SetMoonPhaseOverride(raw);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        MoonPhase moon = _environment.ResolveMoonPhase(_clock.CurrentTick, _tickRate);
        bool isManual = WorldEnvironmentSync.TryDecodeMoonPhaseOverride(_environment.MoonPhaseOverride, out _);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            MoonToken(moon),
            Flag: isManual);
    }

    private WorldAdminOutcome SetNightEventLocked(WorldAdminRequest req)
    {
        NightEventKind kind = req.IntArg0 == (long)NightEventKind.BloodMoon ? NightEventKind.BloodMoon : NightEventKind.None;
        _environment.SetNightEventManual(kind, _clock.CurrentTick, _tickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        string eventToken = _environment.ActiveNightEvent == NightEventKind.BloodMoon
            ? CommandFeedbackTokens.BloodMoon
            : CommandFeedbackTokens.None;
        string phaseToken = _environment.NightEventPhase switch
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
        WorldEnvironmentSnapshot snapshot = _environment.Snapshot(_clock.CurrentTick);
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            _outbound.Pending.EnvironmentSyncs.Add((kvp.Key, snapshot));
        }
    }
}
