// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Maps.Environment;
using Carbon.Primitives.Random;
using Carbon.Primitives.Validation;

namespace Carbon.Maps.Weather;

/// <summary>The validated weather rules of <c>weather.json</c> and the weather they give each period (ADR-091).</summary>
public sealed class WeatherRules
{
    /// <summary>Config document name, without extension.</summary>
    public const string DocumentName = "weather";

    // The largest share allowed rolls a storm half the time: a run of rolls this long has a chance below 1e-38.
    private const int MaxStormRun = 128;

    private readonly double _stormRoll;
    private readonly double _rainRoll;

    private WeatherRules(WeatherDocument document)
    {
        this.PeriodSeconds = document.PeriodSeconds;
        this.RainFishingWaitMultiplier = document.RainFishingWaitMultiplier;
        this.RainMonsterDetectionMultiplier = document.RainMonsterDetectionMultiplier;
        this.LightningMeanSeconds = document.LightningMeanSeconds;
        this.LightningDamageFraction = document.LightningDamageFraction;
        this.LightningSpreadTiles = document.LightningSpreadTiles;

        // No storm follows a storm, so a storm roll counts only after another weather: a share s needs a roll of
        // s / (1 - s).
        double storm = document.ThunderPercent / 100.0;
        _stormRoll = storm / (1.0 - storm);
        int calm = document.ClearPercent + document.RainPercent;
        _rainRoll = calm == 0 ? 0.0 : (double)document.RainPercent / calm;
    }

    /// <summary>Gets how long one weather lasts, in real seconds.</summary>
    public int PeriodSeconds { get; }

    /// <summary>Gets the factor on the wait for a bite in the rain.</summary>
    public float RainFishingWaitMultiplier { get; }

    /// <summary>Gets the factor on how far a monster notices a target in the rain.</summary>
    public float RainMonsterDetectionMultiplier { get; }

    /// <summary>Gets the average time between two strikes near one player in a storm, in seconds.</summary>
    public float LightningMeanSeconds { get; }

    /// <summary>Gets the share of maximum health one strike takes.</summary>
    public float LightningDamageFraction { get; }

    /// <summary>Gets how far from the player a strike may land, in tiles.</summary>
    public float LightningSpreadTiles { get; }

    /// <summary>Parses and validates a <c>weather.json</c> document.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static WeatherRules LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        WeatherDocument document = RuleDocumentReader.Read(json, WeatherJsonContext.Default.WeatherDocument, $"{DocumentName}.json");

        Require(document.Version >= 1, "version must be >= 1");
        Require(document.PeriodSeconds is >= 10 and <= 86_400, "periodSeconds must be 10..86400");
        Require(
            document.ClearPercent >= 0 && document.RainPercent >= 0 && document.ThunderPercent is >= 0 and <= 33 &&
            document.ClearPercent + document.RainPercent + document.ThunderPercent == 100,
            "clearPercent, rainPercent and thunderPercent must add to 100, with thunderPercent at most 33");
        Require(document.RainFishingWaitMultiplier is > 0f and <= 1f, "rainFishingWaitMultiplier must be in (0, 1]");
        Require(document.RainMonsterDetectionMultiplier is > 0f and <= 1f, "rainMonsterDetectionMultiplier must be in (0, 1]");
        Require(document.LightningMeanSeconds is >= 1f and <= 3600f, "lightningMeanSeconds must be 1..3600");
        Require(document.LightningDamageFraction is >= 0f and < 1f, "lightningDamageFraction must be in [0, 1)");
        Require(document.LightningSpreadTiles is >= 0f and <= 12f, "lightningSpreadTiles must be 0..12");
        return new WeatherRules(document);
    }

    /// <summary>
    /// Gets the weather of period number <paramref name="period"/>. It depends only on the key and the number, so a
    /// restart gives the same weather.
    /// </summary>
    /// <param name="key">The secret weather key. Never the world seed: clients know that.</param>
    /// <param name="period">Real time divided by <see cref="PeriodSeconds"/>.</param>
    public WeatherKind Resolve(GameplayKey key, long period)
    {
        if (this.RollsStorm(key, period))
        {
            int before = 0;
            while (before < MaxStormRun && this.RollsStorm(key, period - before - 1))
            {
                before++;
            }

            // In a run of storm rolls every second one is a storm.
            if ((before & 1) == 0)
            {
                return WeatherKind.Thunder;
            }
        }

        return key.Sample(GameplayDomain.Weather, unchecked((ulong)period), 2UL) < _rainRoll ? WeatherKind.Rain : WeatherKind.Clear;
    }

    /// <summary>Gets how long the period of <paramref name="unixSeconds"/> still lasts.</summary>
    public int SecondsLeft(long unixSeconds) => this.PeriodSeconds - (int)(unixSeconds % this.PeriodSeconds);

    /// <summary>
    /// Gets how long until the next strike near a player, in seconds: uniform in half to one and a half times the mean.
    /// </summary>
    /// <param name="draw">A uniform draw in [0, 1).</param>
    public float StrikeIntervalSeconds(float draw) => this.LightningMeanSeconds * (0.5f + draw);

    /// <summary>Gets how far from the player a strike lands, in tiles; every spot within the spread is as likely.</summary>
    /// <param name="draw">A uniform draw in [0, 1).</param>
    public float StrikeDistanceTiles(float draw) => MathF.Sqrt(draw) * this.LightningSpreadTiles;

    /// <summary>Gets what one strike takes from a body with this maximum of health.</summary>
    public float StrikeDamage(float maxHealth) => maxHealth * this.LightningDamageFraction;

    private bool RollsStorm(GameplayKey key, long period) =>
        key.Sample(GameplayDomain.Weather, unchecked((ulong)period), 1UL) < _stormRoll;

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{DocumentName}.json: {problem}.");
        }
    }
}
