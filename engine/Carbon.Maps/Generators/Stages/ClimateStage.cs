// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Noise;
using Carbon.Maps.Topography;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Generators.Stages;

/// <summary>
/// Temperature (a latitude band, turbulence and altitude cooling) and moisture (rainfall noise plus coastal
/// humidity).
/// </summary>
public sealed class ClimateStage : ITileStage
{
    private const float LatitudeAmplitude = 0.16f;
    private const float LatitudeFrequency = 0.55f;
    private const float RegionalScale = 0.22f;
    private const float RegionalAmplitude = 0.95f;
    private const float InteriorElevation = 0.56f;
    private const float InteriorDrying = 0.9f;
    private const float LapseFromElevation = 0.56f;
    private const float LapseRate = 0.55f;

    private readonly ulong _seed;
    private readonly FractalNoise2D _temperature;
    private readonly FractalNoise2D _moisture;

    /// <summary>Initializes a new instance of the <see cref="ClimateStage"/> class.</summary>
    /// <param name="seed">World seed.</param>
    public ClimateStage(ulong seed)
    {
        _seed = seed;
        _temperature = new FractalNoise2D(seed ^ 0xFEDCBA0987654321UL);
        _moisture = new FractalNoise2D(seed ^ 0xCAFEBABE1337BEEFUL);
    }

    /// <inheritdoc/>
    public bool Apply(ref TileSample sample)
    {
        float starter = ZoneProgression.GetStarterWeight(_seed, sample.WorldX, sample.WorldY);

        // A weak latitude band along Y (~14,000-tile wavelength at default frequency) under large warped climate
        // regions, so warm and cold lands alternate in patches instead of repeating horizontal stripes.
        float latGradient = 0.50f + (LatitudeAmplitude * DeterministicMath.Sin(sample.Fy * LatitudeFrequency));
        float regional = (_temperature.Evaluate(sample.Fx * RegionalScale, sample.Fy * RegionalScale, octaves: 3) - 0.5f) * RegionalAmplitude;
        float turbulence = (_temperature.Evaluate((sample.Fx * 0.9f) + 31.7f, (sample.Fy * 0.9f) - 17.3f, octaves: 2) - 0.5f) * 0.12f;
        float climate = latGradient + regional;
        climate += (0.50f - climate) * (starter * 0.55f);
        float temperature = Math.Clamp(climate + turbulence, 0f, 1f);

        // Adiabatic lapse rate: highlands and mountain peaks cool progressively above low plains.
        if (sample.Elevation > LapseFromElevation)
        {
            temperature = Math.Clamp(temperature - ((sample.Elevation - LapseFromElevation) * LapseRate), 0f, 1f);
        }

        float rawMoisture = _moisture.Evaluate(sample.Fx * 0.50f, sample.Fy * 0.50f, octaves: 3);
        if (sample.CoastElevation < 0.52f)
        {
            rawMoisture += (0.52f - sample.CoastElevation) * 0.45f; // coastal humidity
        }

        else if (sample.CoastElevation > InteriorElevation)
        {
            rawMoisture -= (sample.CoastElevation - InteriorElevation) * InteriorDrying; // continental interiors dry out
        }

        rawMoisture += (0.45f - rawMoisture) * (starter * 0.40f);

        sample.Temperature = temperature;
        sample.RawMoisture = rawMoisture;
        sample.Moisture = Math.Clamp(rawMoisture, 0f, 1f);
        return true;
    }
}
