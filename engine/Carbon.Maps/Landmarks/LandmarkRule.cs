// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Where a kind of point of interest may be founded and how much a candidate spot is worth. Rules are tried
/// in order and the first that accepts a spot scores it; the best-scoring spot of a site wins.
/// </summary>
/// <param name="Type">The point of interest it founds.</param>
/// <param name="Radius">Footprint radius in tiles.</param>
/// <param name="Score">Base score.</param>
public sealed record LandmarkRule(PointOfInterestKind Type, int Radius, float Score)
{
    /// <summary>Gets a value indicating whether the 9x9 area must be flat, dry and at one height level.</summary>
    public bool RequireFlat { get; init; }

    /// <summary>Gets the required height level, or <c>null</c> for any.</summary>
    public byte? HeightLevel { get; init; }

    /// <summary>Gets the river distance the spot must exceed (exclusive).</summary>
    public float RiverAbove { get; init; } = float.NegativeInfinity;

    /// <summary>Gets the river distance the spot may not exceed (inclusive).</summary>
    public float RiverAtMost { get; init; } = float.PositiveInfinity;

    /// <summary>Gets the allowed biomes; empty for any.</summary>
    public BiomeKind[] Biomes { get; init; } = [];

    /// <summary>Gets the minimum terrain elevation.</summary>
    public float MinElevation { get; init; } = float.NegativeInfinity;

    /// <summary>Gets the score added per unit of elevation (summits rank higher).</summary>
    public float ScorePerElevation { get; init; }

    /// <summary>Gets the ideal river distance, or NaN; the score drops by <see cref="RiverSlope"/> per tile away from it.</summary>
    public float RiverSweetSpot { get; init; } = float.NaN;

    /// <summary>Gets the score lost per tile away from <see cref="RiverSweetSpot"/>.</summary>
    public float RiverSlope { get; init; }

    /// <summary>Returns the score of a candidate spot, or <c>null</c> when the rule does not accept it.</summary>
    public float? Evaluate(in MapTile tile, float river, bool flat)
    {
        if ((this.RequireFlat && !flat) ||
            (this.HeightLevel is byte level && tile.HeightLevel != level) ||
            !(river > this.RiverAbove && river <= this.RiverAtMost) ||
            tile.Elevation < this.MinElevation ||
            (this.Biomes.Length > 0 && Array.IndexOf(this.Biomes, tile.Biome) < 0))
        {
            return null;
        }

        float score = this.ScorePerElevation != 0f ? this.Score + (this.ScorePerElevation * tile.Elevation) : this.Score;
        if (!float.IsNaN(this.RiverSweetSpot))
        {
            score -= MathF.Abs(river - this.RiverSweetSpot) * this.RiverSlope;
        }

        return score;
    }
}
