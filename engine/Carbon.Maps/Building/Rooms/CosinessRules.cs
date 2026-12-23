// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json;

namespace Carbon.Maps.Building.Rooms;

/// <summary>
/// Tuning of the three cosiness levels of a closed room (ADR-092 D3), from the <c>cosiness</c> object of
/// <c>structures.json</c>. Index 0 is warm, 1 cosy, 2 luxurious.
/// </summary>
public sealed record CosinessRules
{
    /// <summary>Number of cosiness levels above none.</summary>
    public const int LevelCount = 3;

    /// <summary>Largest number of points one piece may give.</summary>
    public const int MaxPiecePoints = 5;

    /// <summary>Gets the rules of ADR-092.</summary>
    public static CosinessRules Default { get; } = new();

    /// <summary>Gets the points each level needs.</summary>
    public int[] Thresholds { get; init; } = [8, 16, 28];

    /// <summary>Gets the share by which each level speeds up rest recovery while sleeping or sitting.</summary>
    public float[] RestBonus { get; init; } = [0.05f, 0.10f, 0.15f];

    /// <summary>Gets the mood each level adds while the player is in the room.</summary>
    public float[] MoodBonus { get; init; } = [2f, 4f, 6f];

    /// <inheritdoc/>
    public bool Equals(CosinessRules? other) =>
        other is not null &&
        this.Thresholds.AsSpan().SequenceEqual(other.Thresholds) &&
        this.RestBonus.AsSpan().SequenceEqual(other.RestBonus) &&
        this.MoodBonus.AsSpan().SequenceEqual(other.MoodBonus);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Thresholds[0], this.RestBonus[0], this.MoodBonus[0]);

    /// <summary>Gets the level (0 = none, 1..3) of a room worth <paramref name="halfPoints"/> half points.</summary>
    public byte LevelOf(int halfPoints)
    {
        byte level = 0;
        while (level < LevelCount && halfPoints >= this.Thresholds[level] * 2)
        {
            level++;
        }

        return level;
    }

    /// <summary>Gets the rest recovery share of <paramref name="level"/>.</summary>
    public float RestBonusOf(byte level) => level == 0 ? 0f : this.RestBonus[level - 1];

    /// <summary>Gets the mood offset of <paramref name="level"/>.</summary>
    public float MoodBonusOf(byte level) => level == 0 ? 0f : this.MoodBonus[level - 1];

    /// <summary>Reads the optional <c>cosiness</c> object of a structure catalog.</summary>
    /// <exception cref="FormatException">A list does not hold three ascending, non-negative values.</exception>
    internal static CosinessRules Read(JsonElement root)
    {
        if (!root.TryGetProperty("cosiness", out JsonElement element))
        {
            return Default;
        }

        float[] thresholds = ReadLevels(element, "thresholds");
        if (thresholds[0] < 1f)
        {
            throw new FormatException("'cosiness.thresholds' must start at 1 or more.");
        }

        return new CosinessRules
        {
            Thresholds = [(int)thresholds[0], (int)thresholds[1], (int)thresholds[2]],
            RestBonus = ReadLevels(element, "restBonus"),
            MoodBonus = ReadLevels(element, "moodBonus"),
        };
    }

    private static float[] ReadLevels(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() != LevelCount)
        {
            throw new FormatException($"'cosiness.{name}' must list {LevelCount} values.");
        }

        float[] values = new float[LevelCount];
        for (int i = 0; i < LevelCount; i++)
        {
            values[i] = list[i].GetSingle();
            if (!(values[i] >= 0f) || (i > 0 && values[i] <= values[i - 1]))
            {
                throw new FormatException($"'cosiness.{name}' must ascend from zero or more.");
            }
        }

        return values;
    }
}
