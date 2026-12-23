// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Carbon.Maps.Building.Defence;

/// <summary>Tuning of base defence (ADR-096), from the <c>defence</c> object of <c>structures.json</c>.</summary>
public sealed record DefenceRules
{
    /// <summary>Gets the rules of ADR-096.</summary>
    public static DefenceRules Default { get; } = new();

    /// <summary>Gets the Chebyshev radius in tiles around the guard post whose owner and guest structures form the plot.</summary>
    public int PlotRadiusTiles { get; init; } = 20;

    /// <summary>Gets the monsters of each wave; the last wave also counts its elite.</summary>
    public IReadOnlyList<int> WaveSizes { get; init; } = [6, 8, 10, 12, 14];

    /// <summary>Gets the seconds after which the next wave starts even though monsters remain.</summary>
    public int WaveSeconds { get; init; } = 90;

    /// <summary>Gets the nearest distance in tiles monsters appear at.</summary>
    public int SpawnMinTiles { get; init; } = 20;

    /// <summary>Gets the farthest distance in tiles monsters appear at.</summary>
    public int SpawnMaxTiles { get; init; } = 30;

    /// <summary>Gets the distance in tiles within which an entitled player must stay.</summary>
    public int PresenceRadiusTiles { get; init; } = 40;

    /// <summary>Gets the seconds the battle survives with no entitled player in range.</summary>
    public int PresenceGraceSeconds { get; init; } = 30;

    /// <summary>Gets the seconds between two battles of one plot.</summary>
    public int CooldownSeconds { get; init; } = 7200;

    /// <summary>Gets the battles one world runs at once.</summary>
    public int MaxBattles { get; init; } = 8;

    /// <summary>Gets the share of maximum durability a broken structure comes back with.</summary>
    public float RestoreDurabilityFraction { get; init; } = 0.5f;

    /// <summary>Gets the distance in tiles from the guard post at which the war horn works.</summary>
    public int HornReachTiles { get; init; } = 4;

    /// <summary>Gets the monster ids of the waves.</summary>
    public IReadOnlyList<string> Monsters { get; init; } = ["thornback_boar", "gnoll_raider", "frost_wolf"];

    /// <summary>Gets the monster id of the elite of the last wave.</summary>
    public string EliteMonster { get; init; } = "gnoll_raider";

    /// <summary>Compares every value, the lists item by item.</summary>
    public bool Equals(DefenceRules? other) =>
        other is not null &&
        (this.PlotRadiusTiles, this.WaveSeconds, this.SpawnMinTiles, this.SpawnMaxTiles, this.PresenceRadiusTiles, this.PresenceGraceSeconds) ==
            (other.PlotRadiusTiles, other.WaveSeconds, other.SpawnMinTiles, other.SpawnMaxTiles, other.PresenceRadiusTiles, other.PresenceGraceSeconds) &&
        (this.CooldownSeconds, this.MaxBattles, this.RestoreDurabilityFraction, this.HornReachTiles, this.EliteMonster) ==
            (other.CooldownSeconds, other.MaxBattles, other.RestoreDurabilityFraction, other.HornReachTiles, other.EliteMonster) &&
        Same(this.WaveSizes, other.WaveSizes) &&
        Same(this.Monsters, other.Monsters);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(this.PlotRadiusTiles, this.WaveSeconds, this.CooldownSeconds, this.MaxBattles, this.WaveSizes.Count, this.EliteMonster);

    /// <summary>Reads the optional <c>defence</c> object of a structure catalog.</summary>
    /// <exception cref="FormatException">A value is missing its range.</exception>
    internal static DefenceRules Read(JsonElement root)
    {
        if (!root.TryGetProperty("defence", out JsonElement element))
        {
            return Default;
        }

        DefenceRules rules = new()
        {
            PlotRadiusTiles = Positive(element, "plotRadiusTiles"),
            WaveSizes = ReadSizes(element),
            WaveSeconds = Positive(element, "waveSeconds"),
            SpawnMinTiles = Positive(element, "spawnMinTiles"),
            SpawnMaxTiles = Positive(element, "spawnMaxTiles"),
            PresenceRadiusTiles = Positive(element, "presenceRadiusTiles"),
            PresenceGraceSeconds = Positive(element, "presenceGraceSeconds"),
            CooldownSeconds = Positive(element, "cooldownSeconds"),
            MaxBattles = Positive(element, "maxBattles"),
            RestoreDurabilityFraction = element.GetProperty("restoreDurabilityFraction").GetSingle(),
            HornReachTiles = Positive(element, "hornReachTiles"),
            Monsters = ReadMonsters(element),
            EliteMonster = element.GetProperty("eliteMonster").GetString() ?? string.Empty,
        };

        if (rules.SpawnMaxTiles < rules.SpawnMinTiles || rules.RestoreDurabilityFraction is not (> 0f and <= 1f) ||
            string.IsNullOrWhiteSpace(rules.EliteMonster))
        {
            throw new FormatException("'defence' has an empty elite, an inverted spawn range or a restore fraction outside (0, 1].");
        }

        return rules;
    }

    private static bool Same<T>(IReadOnlyList<T> left, IReadOnlyList<T> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!EqualityComparer<T>.Default.Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static int Positive(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.GetInt32() > 0
            ? value.GetInt32()
            : throw new FormatException($"'defence.{name}' must be a positive number.");

    private static int[] ReadSizes(JsonElement element)
    {
        JsonElement list = element.GetProperty("waveSizes");
        int[] sizes = new int[list.GetArrayLength()];
        for (int i = 0; i < sizes.Length; i++)
        {
            sizes[i] = list[i].GetInt32();
        }

        return sizes.Length > 0 && Array.TrueForAll(sizes, static size => size > 0)
            ? sizes
            : throw new FormatException("'defence.waveSizes' must list positive wave sizes.");
    }

    private static string[] ReadMonsters(JsonElement element)
    {
        JsonElement list = element.GetProperty("monsters");
        string[] ids = new string[list.GetArrayLength()];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = list[i].GetString() ?? string.Empty;
        }

        return ids.Length > 0 && Array.TrueForAll(ids, static id => id.Length > 0)
            ? ids
            : throw new FormatException("'defence.monsters' must list monster ids.");
    }
}
