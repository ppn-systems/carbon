// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Maps;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Farming;

/// <summary>The validated rules of <c>farming.json</c> (ADR-103), shared by the server and the client.</summary>
public sealed class FarmingRules
{
    /// <summary>Config document name, without extension.</summary>
    public const string DocumentName = "farming";

    /// <summary>The stage of a ripe crop.</summary>
    public const int RipeStage = 3;

    /// <summary>The widest radius a sprinkler may be given.</summary>
    public const int MaxSprinklerRadius = 3;

    private readonly CropDocument?[] _crops;
    private readonly int _sprinklerRadius;
    private readonly int _steelSprinklerRadius;

    private FarmingRules(FarmingDocument document, CropDocument?[] crops)
    {
        _crops = crops;
        this.WaterSeconds = document.WaterSeconds;
        this.PlotLimit = document.PlotLimit;
        this.SprinklerLimit = document.SprinklerLimit;
        _sprinklerRadius = document.SprinklerRadius;
        _steelSprinklerRadius = document.SteelSprinklerRadius;
        this.WateringCan = document.WateringCan;
        this.Hoe = document.Hoe;
    }

    /// <summary>Gets how long one watering lasts, in seconds.</summary>
    public int WaterSeconds { get; }

    /// <summary>Gets how many plots one character may have.</summary>
    public int PlotLimit { get; }

    /// <summary>Gets how many sprinklers one character may have.</summary>
    public int SprinklerLimit { get; }

    /// <summary>Gets whether <paramref name="kind"/> waters the plots around it (ADR-125).</summary>
    public static bool IsSprinkler(StructureKind kind) => kind is StructureKind.Sprinkler or StructureKind.SteelSprinkler;

    /// <summary>Gets whether <paramref name="kind"/> goes only on farm soil and counts toward a limit: a plot or a sprinkler.</summary>
    public static bool IsFarmStructure(StructureKind kind) => kind == StructureKind.FarmPlot || IsSprinkler(kind);

    /// <summary>Gets how many tiles around it <paramref name="kind"/> waters; <c>0</c> for no sprinkler.</summary>
    public int SprinklerRadiusOf(StructureKind kind) =>
        kind == StructureKind.Sprinkler ? _sprinklerRadius : kind == StructureKind.SteelSprinkler ? _steelSprinklerRadius : 0;

    /// <summary>Gets the item code of the watering can.</summary>
    public string WateringCan { get; }

    /// <summary>Gets the item code of the hoe.</summary>
    public string Hoe { get; }

    /// <summary>Gets the seconds of watered growth a crop needs, or <c>0</c> for no crop.</summary>
    public int GrowSeconds(CropKind crop) => this.TryGet(crop, out CropDocument definition) ? definition.GrowMinutes * 60 : 0;

    /// <summary>Gets the definition of a crop.</summary>
    public bool TryGet(CropKind crop, out CropDocument definition)
    {
        definition = (int)crop < _crops.Length ? _crops[(int)crop]! : null!;
        return definition is not null;
    }

    /// <summary>Gets the crop a seed item grows.</summary>
    public bool TryGetCropOfSeed(string seedCode, out CropKind crop)
    {
        for (int i = 0; i < _crops.Length; i++)
        {
            if (_crops[i] is { } definition && string.Equals(definition.Seed, seedCode, StringComparison.Ordinal))
            {
                crop = (CropKind)i;
                return true;
            }
        }

        crop = CropKind.None;
        return false;
    }

    /// <summary>Gets the drawing stage of a crop: 0 to 2 while it grows, <see cref="RipeStage"/> when ripe.</summary>
    public int StageOf(CropKind crop, double grownSeconds)
    {
        int grow = this.GrowSeconds(crop);
        if (grow <= 0)
        {
            return 0;
        }

        return grownSeconds >= grow ? RipeStage : Math.Clamp((int)(grownSeconds * RipeStage / grow), 0, RipeStage - 1);
    }

    /// <summary>Parses and validates a <c>farming.json</c> document.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static FarmingRules LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        FarmingDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, FarmingJsonContext.Default.FarmingDocument)
                ?? throw new InvalidDataException($"{DocumentName}.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{DocumentName}.json is malformed: {ex.Message}", ex);
        }

        Require(document.Version >= 1, "version must be >= 1");
        Require(document.WaterSeconds is >= 60 and <= 86_400, "waterSeconds must be 60..86400");
        Require(document.PlotLimit is >= 1 and <= 1024, "plotLimit must be 1..1024");
        Require(document.SprinklerLimit is >= 1 and <= 256, "sprinklerLimit must be 1..256");
        Require(
            document.SprinklerRadius is >= 1 and <= MaxSprinklerRadius && document.SteelSprinklerRadius >= document.SprinklerRadius &&
            document.SteelSprinklerRadius <= MaxSprinklerRadius,
            "sprinklerRadius and steelSprinklerRadius must be 1..3, the steel one not smaller");
        Require(document.WateringCan.Length > 0 && document.Hoe.Length > 0, "wateringCan and hoe are required");

        CropDocument?[] crops = new CropDocument?[(int)CropKind.Moonflower + 1];
        HashSet<string> seeds = new(StringComparer.Ordinal);
        foreach (CropDocument crop in document.Crops)
        {
            Require(
                Enum.TryParse(crop.Id, ignoreCase: true, out CropKind kind) && kind != CropKind.None && Enum.IsDefined(kind),
                $"unknown crop '{crop.Id}'");
            Require(crops[(int)kind] is null, $"crop '{crop.Id}' is listed twice");
            Require(crop.Seed.Length > 0 && crop.Produce.Length > 0 && seeds.Add(crop.Seed), $"crop '{crop.Id}' needs its own seed and a produce");
            Require(crop.GrowMinutes is >= 1 and <= 10_000, $"crop '{crop.Id}': growMinutes must be 1..10000");
            crops[(int)kind] = crop;
        }

        return new FarmingRules(document, crops);
    }

    /// <summary>Parses and validates a <c>farming_odds.json</c> document.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static FarmingOddsDocument LoadOdds(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        FarmingOddsDocument odds;
        try
        {
            odds = JsonSerializer.Deserialize(json, FarmingJsonContext.Default.FarmingOddsDocument)
                ?? throw new InvalidDataException("farming_odds.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"farming_odds.json is malformed: {ex.Message}", ex);
        }

        Require(
            odds.Version >= 1 && odds.ProduceMin >= 1 && odds.ProduceMax >= odds.ProduceMin && odds.ProduceMax <= 99 &&
            odds.BonusSeedPercent is >= 0 and <= 100,
            "farming_odds.json is out of range");
        return odds;
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{DocumentName}.json: {problem}.");
        }
    }
}
