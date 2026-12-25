// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Networking.World;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>The server's sky: time of day, day and moon, weather and night events, as the client last heard them.</summary>
/// <param name="clock">The server's time.</param>
/// <param name="worldGate">The session's world lock, under which the clock moves.</param>
/// <param name="farming">Told the weather, which waters the plots.</param>
/// <param name="online">Whether a world is loaded and the connection is up; without it nothing is known.</param>
internal sealed class EnvironmentSession(ServerClock clock, Lock worldGate, FarmingSession farming, Func<bool> online)
{
    private readonly ServerClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Lock _worldGate = worldGate ?? throw new ArgumentNullException(nameof(worldGate));
    private readonly FarmingSession _farming = farming ?? throw new ArgumentNullException(nameof(farming));
    private readonly Func<bool> _online = online ?? throw new ArgumentNullException(nameof(online));
    private volatile State? _state;

    /// <summary>Forgets the sky.</summary>
    public void Reset() => _state = null;

    /// <summary>Forgets a sky older than the zone being entered at <paramref name="serverTick"/>.</summary>
    public void DropOlderThan(ulong serverTick)
    {
        if (_state is { } env && env.ServerTick < serverTick)
        {
            _state = null;
        }
    }

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public float? AuthoritativeTimeHour
    {
        get
        {
            if (!_online() || _clock.TickRate == 0)
            {
                return null;
            }

            State? env = _state;
            double serverTime = _clock.Time;
            ulong baseTicks = (ulong)Math.Max(0L, (long)Math.Round(serverTime * _clock.TickRate));
            return env is not null
                ? WorldProgression.ComputeTimeOfDayHours(
                    baseTicks,
                    env.TimeOffsetTicks,
                    env.IsTimeFrozen,
                    env.FrozenHour,
                    _clock.TickRate)
                : WorldProgression.ComputeTimeOfDayHours(baseTicks, _clock.TickRate);
        }
    }

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public bool? AuthoritativeIsNight =>
        this.AuthoritativeTimeHour is float hour ? WorldProgression.IsNightHour(hour) : null;

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public WeatherKind? AuthoritativeWeather
    {
        get
        {
            if (!_online())
            {
                return null;
            }

            return _state?.Weather;
        }
    }

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public float? AuthoritativeRainIntensity
    {
        get
        {
            if (!_online())
            {
                return null;
            }

            return _state?.RainIntensity;
        }
    }

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public int? AuthoritativeDayNumber
    {
        get
        {
            if (!_online() || _clock.TickRate == 0)
            {
                return null;
            }

            State? env = _state;
            double serverTime = _clock.Time;
            ulong baseTicks = (ulong)Math.Max(0L, (long)Math.Round(serverTime * _clock.TickRate));
            return WorldProgression.ComputeDayNumber(baseTicks, env?.TimeOffsetTicks ?? 0L, _clock.TickRate);
        }
    }

    /// <summary>
    /// The day the bounty boards share (ADR-077 D4): the server's ticks alone. A world's offset (<c>/time</c>), which moves
    /// its sky, moves neither the day of a board nor the time left in it.
    /// </summary>
    public int? BountyClockDay =>
        this.UnshiftedTick is ulong tick ? WorldProgression.ComputeDayNumber(tick, 0L, _clock.TickRate) : null;

    /// <summary>The hour of <see cref="BountyClockDay"/>.</summary>
    public float? BountyClockHour =>
        this.UnshiftedTick is ulong tick ? WorldProgression.ComputeTimeOfDayHours(tick, _clock.TickRate) : null;

    private ulong? UnshiftedTick =>
        _online() && _clock.TickRate != 0 ? (ulong)Math.Max(0L, (long)Math.Round(_clock.Time * _clock.TickRate)) : null;

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public MoonPhase? AuthoritativeMoonPhase
    {
        get
        {
            if (!_online() || _clock.TickRate == 0)
            {
                return null;
            }

            State? env = _state;
            if (env is not null && WorldEnvironmentSync.TryDecodeMoonPhaseOverride(env.MoonPhaseOverride, out MoonPhase manual))
            {
                return manual;
            }

            double serverTime = _clock.Time;
            ulong baseTicks = (ulong)Math.Max(0L, (long)Math.Round(serverTime * _clock.TickRate));
            int lunarDay = WorldProgression.ComputeLunarDayIndex(baseTicks, env?.TimeOffsetTicks ?? 0L, _clock.TickRate);
            return WorldProgression.ComputeMoonPhase(lunarDay);
        }
    }

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public NightEventKind AuthoritativeNightEvent =>
        _online() && _state is State env
            ? env.ActiveNightEvent
            : NightEventKind.None;

    /// <inheritdoc cref="Abstractions.World.IWorldReadModel"/>
    public NightEventPhase AuthoritativeNightEventPhase =>
        _online() && _state is State env
            ? env.NightEventPhase
            : NightEventPhase.None;

    public void OnWorldEnvironmentSync(WorldEnvironmentSync pkt)
    {
        if (pkt.ServerTick > 0UL && _clock.TickRate > 0)
        {
            lock (_worldGate)
            {
                _clock.Advance(pkt.ServerTick / (double)_clock.TickRate);
            }
        }

        _state = new State(
            pkt.TimeOffsetTicks,
            pkt.IsTimeFrozen,
            pkt.FrozenHour,
            pkt.Weather,
            pkt.RainIntensity,
            pkt.ServerTick,
            pkt.ActiveNightEvent,
            pkt.NightEventPhase,
            pkt.MoonPhaseOverride);
        // ADR-117: the plots grow by the schedule, also while the sky shows the weather somebody set.
        _farming.OnSchedule(pkt.ScheduleRains);
    }

    private sealed record State(
        long TimeOffsetTicks,
        bool IsTimeFrozen,
        float FrozenHour,
        WeatherKind Weather,
        float RainIntensity,
        ulong ServerTick,
        NightEventKind ActiveNightEvent,
        NightEventPhase NightEventPhase,
        byte MoonPhaseOverride);
}
