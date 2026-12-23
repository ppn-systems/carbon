// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Economy.Serialization;
using Carbon.Items.Rift;

namespace Carbon.Economy.Rift;

/// <summary>The validated, immutable server-only rift table of <c>resources/config/rift.json</c> (ADR-106).</summary>
public sealed class RiftTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "rift.json";

    /// <summary>Tiers that share one monster band.</summary>
    public const int TiersPerBand = 5;

    /// <summary>Number of monster bands.</summary>
    public const int BandCount = RiftRules.MaxTier / TiersPerBand;

    private readonly RiftDocument _document;

    private RiftTable(RiftDocument document) => _document = document;

    /// <summary>Gets the clock of one run.</summary>
    public int RunSeconds => _document.RunSeconds;

    /// <summary>Gets how long an offer may be agreed to.</summary>
    public int OfferSeconds => _document.OfferSeconds;

    /// <summary>Gets how long a refused pair of rules is kept.</summary>
    public int HeldModifierSeconds => _document.HeldModifierSeconds;

    /// <summary>Gets the wait before a fallen member respawns.</summary>
    public int RespawnSeconds => _document.RespawnSeconds;

    /// <summary>Gets the clock time a death costs.</summary>
    public int DeathPenaltySeconds => _document.DeathPenaltySeconds;

    /// <summary>Gets how long a disconnected member may stay away.</summary>
    public int ReconnectSeconds => _document.ReconnectSeconds;

    /// <summary>Gets the rewards one character may take in a UTC day.</summary>
    public int DailyRewards => _document.DailyRewards;

    /// <summary>Gets the monster bands, lowest first.</summary>
    public IReadOnlyList<RiftBandEntry> Bands => _document.Bands;

    /// <summary>Gets the band of a tier.</summary>
    public RiftBandEntry GetBand(int tier) => _document.Bands[(Math.Clamp(tier, 1, RiftRules.MaxTier) - 1) / TiersPerBand];

    /// <summary>Gets the gold of a clear at a tier with <paramref name="secondsLeft"/> on the clock.</summary>
    public long GetGold(int tier, int secondsLeft)
    {
        long gold = _document.Gold[Math.Clamp(tier, 1, RiftRules.MaxTier) - 1];
        return secondsLeft >= _document.BonusSecondsLeft ? gold + (gold * _document.BonusPercent / 100L) : gold;
    }

    /// <summary>Parses and validates a <c>rift.json</c> document.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static RiftTable LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        RiftDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, EconomyJsonContext.Default.RiftDocument)
                ?? throw new InvalidDataException("rift.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"rift.json is not valid: {ex.Message}", ex);
        }

        Require(document.Version == 1, "version must be 1");
        Require(document.RunSeconds > 0 && document.OfferSeconds > 0 && document.ReconnectSeconds > 0 && document.RespawnSeconds > 0, "times must be positive");
        Require(document.HeldModifierSeconds >= 0 && document.DeathPenaltySeconds >= 0 && document.DailyRewards > 0, "limits must not be negative");
        Require(document.BonusSecondsLeft >= 0 && document.BonusPercent >= 0, "the bonus must not be negative");
        Require(document.Gold.Count == RiftRules.MaxTier, $"gold needs {RiftRules.MaxTier} tiers");
        for (int i = 0; i < document.Gold.Count; i++)
        {
            Require(document.Gold[i] > 0 && (i == 0 || document.Gold[i] >= document.Gold[i - 1]), "gold must be positive and never fall with the tier");
        }

        Require(document.Bands.Count == BandCount, $"there must be {BandCount} bands");
        for (int i = 0; i < document.Bands.Count; i++)
        {
            RiftBandEntry band = document.Bands[i];
            Require(band.Monsters.Count > 0 && band.Count is > 0 and <= 10, $"band {i} needs monsters and a count of 1 to 10");
            Require(band.BossEscort is >= 0 and <= 8 && !string.IsNullOrWhiteSpace(band.Boss), $"band {i} needs a boss");
        }

        return new RiftTable(document);
    }

    private static void Require(bool condition, string rule)
    {
        if (!condition)
        {
            throw new InvalidDataException($"rift.json: {rule}.");
        }
    }
}
