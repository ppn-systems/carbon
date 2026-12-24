// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Economy.Serialization;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Tower;

namespace Carbon.Economy.Tower;

/// <summary>
/// The validated, immutable server-only tower table compiled from <c>resources/config/tower.json</c> (ADR-095 D6).
/// </summary>
public sealed class TowerTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "tower.json";

    private readonly TowerBand[] _bands;

    private TowerTable(TowerDocument document, TowerBand[] bands)
    {
        this.FloorSeconds = document.FloorSeconds;
        this.BreakSeconds = document.BreakSeconds;
        this.ReconnectSeconds = document.ReconnectSeconds;
        this.FirstFloorLevel = document.FirstFloorLevel;
        this.LastFloorLevel = document.LastFloorLevel;
        _bands = bands;
    }

    /// <summary>Gets the time limit of one floor.</summary>
    public int FloorSeconds { get; }

    /// <summary>Gets the rest between floors.</summary>
    public int BreakSeconds { get; }

    /// <summary>Gets how long a disconnected climber may stay away.</summary>
    public int ReconnectSeconds { get; }

    /// <summary>Gets the monster level of floor 1.</summary>
    public int FirstFloorLevel { get; }

    /// <summary>Gets the monster level of the last floor.</summary>
    public int LastFloorLevel { get; }

    /// <summary>Gets the bands, one per milestone.</summary>
    public IReadOnlyList<TowerBand> Bands => _bands;

    /// <summary>Gets the band of a floor.</summary>
    public TowerBand GetBand(int floor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floor, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(floor, TowerRules.FloorCount);
        return _bands[(floor - 1) / TowerRules.MilestoneFloors];
    }

    /// <summary>Gets the monster level of a floor, rising evenly from the first to the last.</summary>
    public int GetLevel(int floor) =>
        this.FirstFloorLevel + (int)MathF.Round((floor - 1) * (this.LastFloorLevel - this.FirstFloorLevel) / (float)(TowerRules.FloorCount - 1));

    /// <summary>Parses, validates and compiles a <c>tower.json</c> document against <paramref name="items"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static TowerTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentNullException.ThrowIfNull(items);

        TowerDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, EconomyJsonContext.Default.TowerDocument)
                ?? throw new InvalidDataException("tower.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"tower.json is not valid: {ex.Message}", ex);
        }

        Require(document.Version == 1, "version must be 1");
        Require(document.FloorSeconds > 0 && document.BreakSeconds >= 0 && document.ReconnectSeconds > 0, "times must be positive");
        Require(document.FirstFloorLevel >= 1 && document.LastFloorLevel >= document.FirstFloorLevel, "floor levels must rise from at least 1");
        Require(document.Bands.Count == TowerRules.MilestoneCount, $"there must be {TowerRules.MilestoneCount} bands");

        TowerBand[] bands = new TowerBand[document.Bands.Count];
        for (int i = 0; i < bands.Length; i++)
        {
            TowerBandEntry entry = document.Bands[i];
            Require(entry.Monsters.Count > 0 && entry.Count is > 0 and <= 15, $"band {i} needs monsters and a count of 1 to 15");
            Require(entry.BossEscort is >= 0 and <= 10 && !string.IsNullOrWhiteSpace(entry.Boss), $"band {i} needs a boss");
            Require(entry.HealthScale is > 0f and <= 4f, $"band {i} needs a healthScale above 0 and at most 4");
            Require(entry.Gold >= 0 && entry.Items.Count <= 2, $"band {i} pays gold of at least 0 and at most 2 item stacks");

            TowerReward[] rewards = new TowerReward[entry.Items.Count];
            for (int r = 0; r < rewards.Length; r++)
            {
                TowerRewardEntry reward = entry.Items[r];
                if (!items.TryGetByCode(reward.Item, out ItemCatalogEntry? item))
                {
                    throw new InvalidDataException($"tower.json band {i} names unknown item '{reward.Item}'.");
                }

                Require(reward.Count is > 0 and <= ushort.MaxValue, $"band {i} item '{reward.Item}' needs a positive count");
                rewards[r] = new TowerReward(item.Id, reward.Count);
            }

            bands[i] = new TowerBand([.. entry.Monsters], entry.Count, entry.BossEscort, entry.Boss, entry.Gold, rewards, entry.HealthScale);
        }

        return new TowerTable(document, bands);
    }

    private static void Require(bool condition, string rule)
    {
        if (!condition)
        {
            throw new InvalidDataException($"tower.json: {rule}.");
        }
    }
}
