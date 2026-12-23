// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Weather;

/// <summary>JSON shape of <c>resources/config/weather.json</c> (server-only, ADR-091 D6). Never served over config sync.</summary>
public sealed record WeatherDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets how long one weather lasts, in real seconds.</summary>
    public int PeriodSeconds { get; set; }

    /// <summary>Gets or sets the share of clear periods, in percent.</summary>
    public int ClearPercent { get; set; }

    /// <summary>Gets or sets the share of rain periods, in percent.</summary>
    public int RainPercent { get; set; }

    /// <summary>Gets or sets the share of thunderstorm periods, in percent.</summary>
    public int ThunderPercent { get; set; }

    /// <summary>Gets or sets the factor on the wait for a bite in the rain.</summary>
    public float RainFishingWaitMultiplier { get; set; }

    /// <summary>Gets or sets the factor on how far a monster notices a target in the rain.</summary>
    public float RainMonsterDetectionMultiplier { get; set; }

    /// <summary>Gets or sets the average time between two strikes near one player in a storm, in seconds.</summary>
    public float LightningMeanSeconds { get; set; }

    /// <summary>Gets or sets the share of maximum health one strike takes.</summary>
    public float LightningDamageFraction { get; set; }

    /// <summary>Gets or sets how far from the player a strike may land, in tiles.</summary>
    public float LightningSpreadTiles { get; set; }
}
