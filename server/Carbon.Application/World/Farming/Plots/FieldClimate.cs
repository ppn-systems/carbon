// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Farming;
using Carbon.Maps.Weather;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>
/// What the crops of one world grow under: its rules, its time and the past weather of the schedule (ADR-091). Weather set
/// by <c>/weather</c> does not water plots: the schedule can be computed again for any past time.
/// </summary>
internal sealed class FieldClimate
{
    private readonly WeatherRules? _weather;
    private readonly GameplayEntropy _entropy;
    private readonly TimeProvider _time;
    private readonly Func<long, bool>? _rainsIn;

    public FieldClimate(FarmingRules rules, WeatherRules? weather, GameplayEntropy entropy, TimeProvider time)
    {
        this.Rules = rules;
        _weather = weather;
        _entropy = entropy;
        _time = time;
        _rainsIn = weather is null ? null : this.RainsIn;
    }

    public FarmingRules Rules { get; }

    /// <summary>Gets the time now, in UTC unix seconds.</summary>
    public long UtcSeconds => _time.GetUtcNow().ToUnixTimeSeconds();

    public GrowthConditions Now() => this.At(this.UtcSeconds);

    public GrowthConditions At(long now) => new(this.Rules, _weather?.PeriodSeconds ?? 0, _rainsIn, now);

    private bool RainsIn(long period) => _weather!.Resolve(_entropy.WeatherKey, period) != WeatherKind.Clear;
}
