// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Economy.Serialization;
using Carbon.Items.LuckyWheel;

namespace Carbon.Economy.LuckyWheel;

/// <summary>
/// Validated, immutable server-only roll weight table compiled from <c>resources/config/lucky_wheel_odds.json</c>
/// against a <see cref="LuckyWheelTable"/> (ADR-082). Lives in <c>Carbon.Economy</c> (never linked by <c>Carbon.Desktop</c>)
/// and is listed in <c>s_serverOnlyDocuments</c> so clients have zero knowledge of server drop rates.
/// </summary>
public sealed class LuckyWheelOddsTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "lucky_wheel_odds.json";

    private readonly int[] _weights;

    private LuckyWheelOddsTable(int[] weights, int totalWeight)
    {
        _weights = weights;
        this.TotalWeight = totalWeight;
    }

    /// <summary>Gets an empty placeholder odds table when no <c>lucky_wheel_odds.json</c> was loaded.</summary>
    public static LuckyWheelOddsTable Empty { get; } = new([], 0);

    /// <summary>Gets whether this table has validated positive weights aligned with a Lucky Wheel layout.</summary>
    public bool IsConfigured => _weights.Length > 0 && this.TotalWeight > 0;

    /// <summary>Gets the number of wedges covered by this odds table.</summary>
    public int WedgeCount => _weights.Length;

    /// <summary>Gets the sum of all wedge weights.</summary>
    public int TotalWeight { get; }

    /// <summary>Gets the positive weight of <paramref name="wedgeIndex"/>.</summary>
    public int GetWeight(int wedgeIndex)
    {
        if ((uint)wedgeIndex >= (uint)_weights.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(wedgeIndex));
        }

        return _weights[wedgeIndex];
    }

    /// <summary>Returns the exact roll probability (<c>0..1</c>) of <paramref name="wedgeIndex"/>.</summary>
    public double GetProbability(int wedgeIndex) =>
        this.TotalWeight > 0 ? (double)this.GetWeight(wedgeIndex) / this.TotalWeight : 0d;

    /// <summary>
    /// Selects the <see cref="LuckyWheelWedge"/> from <paramref name="wheel"/> corresponding to a uniform weighted roll
    /// in <c>[0, <see cref="TotalWeight"/>)</c> without allocating.
    /// </summary>
    public LuckyWheelWedge PickByRoll(LuckyWheelTable wheel, int roll)
    {
        ArgumentNullException.ThrowIfNull(wheel);
        ReadOnlySpan<LuckyWheelWedge> wedges = wheel.Wedges;
        if (_weights.Length == 0 || this.TotalWeight <= 0 || wedges.Length != _weights.Length)
        {
            throw new InvalidOperationException("LuckyWheelOddsTable is unconfigured or mismatched with LuckyWheelTable.");
        }

        int clamped = Math.Clamp(roll, 0, this.TotalWeight - 1);
        for (int i = 0; i < _weights.Length; i++)
        {
            clamped -= _weights[i];
            if (clamped < 0)
            {
                return wedges[i];
            }
        }

        return wedges[^1];
    }

    /// <summary>Parses, validates, and compiles a <c>lucky_wheel_odds.json</c> document against <paramref name="wheel"/>.</summary>
    public static LuckyWheelOddsTable LoadFromJson(string json, LuckyWheelTable wheel)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(wheel);
        LuckyWheelOddsDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, EconomyJsonContext.Default.LuckyWheelOddsDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{FileName} is malformed: {ex.Message}", ex);
        }

        return Compile(document ?? throw new InvalidDataException($"{FileName} is empty."), wheel);
    }

    /// <summary>Validates and compiles <paramref name="document"/> against <paramref name="wheel"/>.</summary>
    public static LuckyWheelOddsTable Compile(LuckyWheelOddsDocument document, LuckyWheelTable wheel)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(wheel);

        if (document.Version < 1)
        {
            throw new InvalidDataException($"{FileName} version must be >= 1.");
        }

        ReadOnlySpan<LuckyWheelWedge> wedges = wheel.Wedges;
        if (wedges.IsEmpty)
        {
            throw new InvalidDataException($"{FileName} requires a configured LuckyWheelTable.");
        }

        IReadOnlyList<LuckyWheelWedgeOddsEntry> entries = document.Wedges ?? [];
        if (entries.Count != wedges.Length)
        {
            throw new InvalidDataException($"{FileName} defines {entries.Count} wedge weights, but lucky_wheel.json defines {wedges.Length} wedges.");
        }

        Dictionary<string, int> indexByCode = new(wedges.Length, StringComparer.Ordinal);
        for (int i = 0; i < wedges.Length; i++)
        {
            indexByCode[wedges[i].Code] = i;
        }

        int[] weights = new int[wedges.Length];
        HashSet<string> seen = new(wedges.Length, StringComparer.Ordinal);
        long totalWeight = 0L;

        for (int i = 0; i < entries.Count; i++)
        {
            LuckyWheelWedgeOddsEntry entry = entries[i];
            if (string.IsNullOrWhiteSpace(entry.Code) || !seen.Add(entry.Code))
            {
                throw new InvalidDataException($"{FileName} wedge code '{entry.Code}' is empty or duplicated.");
            }

            if (!indexByCode.TryGetValue(entry.Code, out int wedgeIndex))
            {
                throw new InvalidDataException($"{FileName} references unknown lucky_wheel.json wedge code '{entry.Code}'.");
            }

            if (entry.Weight <= 0)
            {
                throw new InvalidDataException($"{FileName} wedge '{entry.Code}' requires a positive weight.");
            }

            totalWeight += entry.Weight;
            if (totalWeight > int.MaxValue)
            {
                throw new InvalidDataException($"{FileName} total wedge weight overflows Int32.");
            }

            weights[wedgeIndex] = entry.Weight;
        }

        return new LuckyWheelOddsTable(weights, (int)totalWeight);
    }
}
