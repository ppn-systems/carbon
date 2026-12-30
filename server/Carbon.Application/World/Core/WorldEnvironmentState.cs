// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Days;
using Carbon.Maps.Generators;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Core;

/// <summary>
/// Server-authoritative world day-time offset, freeze toggle, atmospheric weather, lunar cycle, and night event state (ADR-065, ADR-068).
/// Kept inside <see cref="AuthoritativeWorld"/> under <c>_gate</c> so time controls never mutate the monotonic tick counter.
/// </summary>
internal sealed class WorldEnvironmentState
{
    private int _lastEvaluatedLunarDay = -1;
    private int _scheduledBloodMoonLunarDay = -1;
    private int _lastBloodMoonLunarDay = -1;
    private bool _manualEventOverride;

    public long TimeOffsetTicks { get; private set; }

    public bool IsTimeFrozen { get; private set; }

    public float FrozenHour { get; private set; } = WorldProgression.DefaultStartHour;

    public WeatherKind Weather { get; private set; } = WeatherKind.Clear;

    public float RainIntensity { get; private set; }

    /// <summary>Whether the schedule of the present period rains, whatever the weather was set to since (ADR-117).</summary>
    public bool ScheduleRains { get; set; }

    public NightEventKind ActiveNightEvent { get; private set; } = NightEventKind.None;

    public NightEventPhase NightEventPhase { get; private set; } = NightEventPhase.None;

    /// <summary>Whether a blood moon is running now: one that is only warned of is not.</summary>
    public bool IsBloodMoon => this.ActiveNightEvent == NightEventKind.BloodMoon && this.NightEventPhase == NightEventPhase.Active;

    public byte MoonPhaseOverride { get; private set; } = WorldEnvironmentChangedEvent.AutoMoonPhase;

    /// <summary>Computes normalized in-game hour <c>[0, 24)</c> matching client atmospheric lighting.</summary>
    public float ComputeTimeOfDayHours(ulong serverTick, ushort tickRate) =>
        WorldProgression.ComputeTimeOfDayHours(serverTick, this.TimeOffsetTicks, this.IsTimeFrozen, this.FrozenHour, tickRate);

    /// <summary>Computes the 1-based calendar day number from the server clock and offset.</summary>
    public int ComputeDayNumber(ulong serverTick, ushort tickRate) =>
        WorldProgression.ComputeDayNumber(serverTick, this.TimeOffsetTicks, tickRate);

    /// <summary>Computes the 0-based lunar day index rolling over at noon.</summary>
    public int ComputeLunarDayIndex(ulong serverTick, ushort tickRate) =>
        WorldProgression.ComputeLunarDayIndex(serverTick, this.TimeOffsetTicks, tickRate);

    /// <summary>Resolves the active moon phase, honoring any admin override.</summary>
    public MoonPhase ResolveMoonPhase(ulong serverTick, ushort tickRate) =>
        WorldEnvironmentChangedEvent.TryDecodeMoonPhaseOverride(this.MoonPhaseOverride, out MoonPhase manual)
            ? manual
            : WorldProgression.ComputeMoonPhase(this.ComputeLunarDayIndex(serverTick, tickRate));

    /// <summary>Sets the world clock to <paramref name="targetHour"/> while preserving calendar day and Freeze state.</summary>
    public void SetTimeOfDayHours(float targetHour, ulong currentTick, ushort tickRate)
    {
        float normalized = WorldProgression.NormalizeHour(targetHour);
        if (this.IsTimeFrozen)
        {
            this.FrozenHour = normalized;
            return;
        }

        this.TimeOffsetTicks = WorldProgression.ComputeTimeOffsetTicksForHour(normalized, currentTick, this.TimeOffsetTicks, tickRate);
    }

    /// <summary>Shifts the world clock forward or backward by <paramref name="deltaTicks"/>.</summary>
    public void AddTimeTicks(long deltaTicks, ushort tickRate)
    {
        if (this.IsTimeFrozen)
        {
            double deltaHours = deltaTicks / (double)tickRate * (24.0 / WorldProgression.DefaultDayLengthSeconds);
            this.FrozenHour = WorldProgression.NormalizeHour((float)(this.FrozenHour + deltaHours));
            return;
        }

        this.TimeOffsetTicks = unchecked(this.TimeOffsetTicks + deltaTicks);
    }

    /// <summary>Freezes or resumes day-night progression at the current visual hour.</summary>
    public void SetFreeze(bool freeze, ulong currentTick, ushort tickRate)
    {
        if (freeze == this.IsTimeFrozen)
        {
            return;
        }

        if (freeze)
        {
            this.FrozenHour = this.ComputeTimeOfDayHours(currentTick, tickRate);
            this.IsTimeFrozen = true;
        }
        else
        {
            float resumeHour = this.FrozenHour;
            this.IsTimeFrozen = false;
            this.SetTimeOfDayHours(resumeHour, currentTick, tickRate);
        }
    }

    /// <summary>Updates the atmospheric weather preset and normalized rain intensity.</summary>
    public void SetWeather(WeatherKind weather)
    {
        this.Weather = weather;
        this.RainIntensity = weather switch
        {
            WeatherKind.Rain => 0.7f,
            WeatherKind.Thunder => 1f,
            WeatherKind.Clear or _ => 0f,
        };
    }

    /// <summary>Sets an encoded <see cref="MoonPhase"/> override byte (<c>1..8</c>), or <see cref="WorldEnvironmentChangedEvent.AutoMoonPhase"/> for automatic progression.</summary>
    public void SetMoonPhaseOverride(byte phaseOrAuto) =>
        this.MoonPhaseOverride = phaseOrAuto is >= 1 and <= 8 ? phaseOrAuto : WorldEnvironmentChangedEvent.AutoMoonPhase;

    /// <summary>Manually activates or clears a nocturnal world event.</summary>
    public void SetNightEventManual(NightEventKind kind, ulong currentTick, ushort tickRate)
    {
        int lunarDay = this.ComputeLunarDayIndex(currentTick, tickRate);
        if (kind == NightEventKind.None)
        {
            this.ActiveNightEvent = NightEventKind.None;
            this.NightEventPhase = NightEventPhase.None;
            _manualEventOverride = false;
            if (_scheduledBloodMoonLunarDay == lunarDay)
            {
                _scheduledBloodMoonLunarDay = -1;
            }

            return;
        }

        float hour = this.ComputeTimeOfDayHours(currentTick, tickRate);
        this.ActiveNightEvent = kind;
        if (WorldProgression.IsNightHour(hour))
        {
            this.NightEventPhase = NightEventPhase.Active;
            _lastBloodMoonLunarDay = lunarDay;
            _scheduledBloodMoonLunarDay = -1;
            _manualEventOverride = false;
        }
        else
        {
            this.NightEventPhase = NightEventPhase.Warning;
            _manualEventOverride = true;
        }
    }

    /// <summary>
    /// Evaluates natural Overworld Blood Moon scheduling once per lunar day and advances dusk warning / active / dawn transitions.
    /// </summary>
    public void StepLunarEvents(
        ulong serverTick,
        ushort tickRate,
        bool isOverworld,
        BloodMoonConfig config,
        IGameplayEntropy entropy,
        out bool environmentChanged)
    {
        environmentChanged = false;
        float hour = this.ComputeTimeOfDayHours(serverTick, tickRate);
        int lunarDayIndex = this.ComputeLunarDayIndex(serverTick, tickRate);
        int dayNumber = this.ComputeDayNumber(serverTick, tickRate);

        if (isOverworld && !this.IsTimeFrozen && lunarDayIndex > _lastEvaluatedLunarDay)
        {
            _lastEvaluatedLunarDay = lunarDayIndex;
            int daysSinceLast = _lastBloodMoonLunarDay >= 0 ? lunarDayIndex - _lastBloodMoonLunarDay : lunarDayIndex;
            if (dayNumber >= config.MinDayNumber && (_lastBloodMoonLunarDay < 0 || daysSinceLast >= config.CooldownDays))
            {
                MoonPhase moon = this.ResolveMoonPhase(serverTick, tickRate);
                bool isBrightMoon = moon is MoonPhase.FullMoon or MoonPhase.WaningGibbous or MoonPhase.WaxingGibbous;
                float chance = isBrightMoon ? config.FullMoonChance : config.OtherMoonChance;
                bool pityTriggered = daysSinceLast >= config.PityMaxDays;
                // ADR-026: keyed by the server's secret, so no client can tell which nights will be red.
                float roll = entropy.KeyAt(serverTick).CreateRandom(GameplayDomain.NightEvent, (ulong)lunarDayIndex).NextFloat();
                if (pityTriggered || roll < chance)
                {
                    _scheduledBloodMoonLunarDay = lunarDayIndex;
                }
            }
        }

        bool isNight = WorldProgression.IsNightHour(hour);
        bool isWarningWindow = !isNight && hour >= WorldProgression.NightEventWarningHour && hour < 19f;

        if (isNight)
        {
            if (this.ActiveNightEvent == NightEventKind.BloodMoon || (isOverworld && _scheduledBloodMoonLunarDay == lunarDayIndex))
            {
                if (this.ActiveNightEvent != NightEventKind.BloodMoon || this.NightEventPhase != NightEventPhase.Active)
                {
                    this.ActiveNightEvent = NightEventKind.BloodMoon;
                    this.NightEventPhase = NightEventPhase.Active;
                    _lastBloodMoonLunarDay = lunarDayIndex;
                    _scheduledBloodMoonLunarDay = -1;
                    _manualEventOverride = false;
                    environmentChanged = true;
                }
            }
        }
        else if (isWarningWindow)
        {
            if (isOverworld && _scheduledBloodMoonLunarDay == lunarDayIndex && this.ActiveNightEvent == NightEventKind.None)
            {
                this.ActiveNightEvent = NightEventKind.BloodMoon;
                this.NightEventPhase = NightEventPhase.Warning;
                environmentChanged = true;
            }
        }
        else if (this.ActiveNightEvent != NightEventKind.None && !_manualEventOverride)
        {
            this.ActiveNightEvent = NightEventKind.None;
            this.NightEventPhase = NightEventPhase.None;
            environmentChanged = true;
        }
    }

    /// <summary>Takes what is kept of this world's day and sky (ADR-200 D1).</summary>
    public WorldClockState Capture(ulong serverTick, ushort tickRate, int weatherSecondsLeft) =>
        new(
            WorldClockTime.Milliseconds(serverTick, this.TimeOffsetTicks, tickRate),
            this.IsTimeFrozen,
            this.FrozenHour,
            new BloodMoonMemory(
                _lastEvaluatedLunarDay, _scheduledBloodMoonLunarDay, _lastBloodMoonLunarDay, _manualEventOverride,
                this.ActiveNightEvent, this.NightEventPhase),
            this.Weather,
            weatherSecondsLeft);

    /// <summary>Takes up where a kept world was left.</summary>
    public void Restore(in WorldClockState kept, ulong serverTick, ushort tickRate)
    {
        this.TimeOffsetTicks = WorldClockTime.OffsetTicks(kept.TimeMilliseconds, serverTick, tickRate);
        this.IsTimeFrozen = kept.IsTimeFrozen;
        this.FrozenHour = kept.FrozenHour;
        _lastEvaluatedLunarDay = kept.BloodMoon.EvaluatedDay;
        _scheduledBloodMoonLunarDay = kept.BloodMoon.ScheduledDay;
        _lastBloodMoonLunarDay = kept.BloodMoon.LastDay;
        _manualEventOverride = kept.BloodMoon.IsCalled;
        this.ActiveNightEvent = kept.BloodMoon.Event;
        this.NightEventPhase = kept.BloodMoon.Phase;
        this.SetWeather(kept.Weather);
    }

    /// <summary>Captures a wire-ready snapshot stamped at <paramref name="serverTick"/>.</summary>
    public WorldEnvironmentSnapshot Snapshot(ulong serverTick) =>
        new(
            this.TimeOffsetTicks,
            this.IsTimeFrozen,
            this.FrozenHour,
            this.Weather,
            this.RainIntensity,
            serverTick,
            this.ActiveNightEvent,
            this.NightEventPhase,
            this.MoonPhaseOverride,
            this.ScheduleRains,
            this.IsBloodMoon);
}
