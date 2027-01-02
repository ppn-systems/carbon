// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Primitives.Validation;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>Reads and judges <c>mines.json</c> and builds its catalog (ADR-170).</summary>
internal static class MineCompiler
{
    private const string File = "mines.json";

    public static MineCatalog Compile(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        MineDocument document = RuleDocumentReader.Read(json, MineJsonContext.Default.MineDocument, File);
        Require(document.Version == 1, "version", "must be 1");
        Require(document.TrapDamageFirstLand > 0f && document.TrapDamageLastLand >= document.TrapDamageFirstLand &&
            document.TrapDamageLastLand < 1f, "trapDamageLastLand", "shares must grow and stay under one");
        Require(document.TrapDensityLastLand >= 1f, "trapDensityLastLand", "must be at least 1");
        Require(document.FavourFactor >= 1f, "favourFactor", "must be at least 1");

        List<MineBand> bands = Bands(document);
        Require(document.MotherlodeChancePercent is >= 0 and <= 100, "motherlodeChancePercent", "must be a percentage");
        Require(document.ChamberCacheChancePercent is >= 0 and <= 100, "chamberCacheChancePercent", "must be a percentage");
        ImmutableArray<MineTrap> traps = Traps(document);
        ImmutableArray<MineRow> rows = Rows(document, bands, traps);

        BiomeKind[] biomes = Enum.GetValues<BiomeKind>();
        MineKind[] kindOfBiome = new MineKind[(int)biomes[^1] + 1];
        HashSet<BiomeKind> taken = [];
        foreach (MineRow row in rows)
        {
            foreach (BiomeKind biome in row.Biomes)
            {
                Require(taken.Add(biome), $"kinds.{row.Kind}.biomes", $"{biome} is under two kinds");
                kindOfBiome[(int)biome] = row.Kind;
            }
        }

        foreach (BiomeKind biome in biomes)
        {
            Require(!HoldsEntrance(biome) || taken.Contains(biome), "kinds", $"{biome} may hold an entrance and has no kind");
        }

        return new MineCatalog(
            rows,
            [.. kindOfBiome],
            traps,
            (document.TrapDamageFirstLand, document.TrapDamageLastLand),
            document.TrapDensityLastLand,
            document.MotherlodeChancePercent,
            document.ChamberCacheChancePercent);
    }

    /// <summary>Whether an entrance may stand on a land.</summary>
    internal static bool HoldsEntrance(BiomeKind biome) => BiomeLand.IsOpenSurface(biome);

    private static List<MineBand> Bands(MineDocument document)
    {
        Require(document.Bands is { Count: > 0 }, "bands", "is missing");
        List<MineBand> bands = [];
        int previous = -1;
        foreach (MineBandDocument band in document.Bands!)
        {
            Require(band.MinTier > previous && (previous >= 0 || band.MinTier == 0), "bands.minTier", "must rise from 0");
            previous = band.MinTier;
            Require(band.Ores is { Count: > 0 }, "bands.ores", "is missing");
            Dictionary<MapPropKind, float> ores = [];
            float total = 0f;
            foreach ((string name, float weight) in band.Ores!)
            {
                Require(weight > 0f, $"bands.ores.{name}", "must have a weight");
                ores.Add(Prop(name, "bands.ores"), weight);
                total += weight;
            }

            foreach (MapPropKind ore in new List<MapPropKind>(ores.Keys))
            {
                ores[ore] /= total;
            }

            MapPropKind lode = band.Motherlode is null ? MapPropKind.None : Prop(band.Motherlode, "bands.motherlode");
            Require(lode == MapPropKind.None || ores.ContainsKey(lode), "bands.motherlode", $"{lode} is not an ore of its band");
            Require(band.ChamberChancePercent is >= 0 and <= 100, "bands.chamberChancePercent", "must be a percentage");
            MapPropKind chamberOre = Prop(band.ChamberOre, "bands.chamberOre");
            Require(ores.ContainsKey(chamberOre), "bands.chamberOre", $"{chamberOre} is not an ore of its band");
            bands.Add(new MineBand(band.MinTier, ores, lode, band.ChamberChancePercent, chamberOre));
        }

        return bands;
    }

    private static ImmutableArray<MineTrap> Traps(MineDocument document)
    {
        Require(document.Traps is { Count: > 0 }, "traps", "is missing");
        ImmutableArray<MineTrap>.Builder traps = ImmutableArray.CreateBuilder<MineTrap>();
        foreach (MineTrapDocument trap in document.Traps!)
        {
            MapPropKind prop = Prop(trap.Prop, "traps.prop");
            Require(LowerSnakeCode.Matches(trap.Status, 1, 64, startsWithLetter: true), $"traps.{prop}.status", "must be a status key");
            Require(trap.Seconds > 0f && trap.Damage > 0f, $"traps.{prop}", "needs seconds and damage");
            foreach (MineTrap other in traps)
            {
                Require(other.Prop != prop, $"traps.{prop}", "is listed twice");
            }

            traps.Add(new MineTrap(prop, trap.Status!, trap.Seconds, trap.Damage));
        }

        return traps.ToImmutable();
    }

    private static ImmutableArray<MineRow> Rows(
        MineDocument document, List<MineBand> bands, ImmutableArray<MineTrap> traps)
    {
        MineKind[] kinds = Enum.GetValues<MineKind>();
        MineRow?[] rows = new MineRow?[kinds.Length];
        foreach (MineRowDocument row in document.Kinds ?? [])
        {
            Require(Enum.TryParse(row.Id, ignoreCase: true, out MineKind kind) && Enum.IsDefined(kind), "kinds.id", $"'{row.Id}' is no kind");
            Require(rows[(int)kind] is null, $"kinds.{row.Id}", "is listed twice");
            rows[(int)kind] = MineRowCompiler.Compile(row, kind, document.FavourFactor, bands, traps);
        }

        ImmutableArray<MineRow>.Builder all = ImmutableArray.CreateBuilder<MineRow>(kinds.Length);
        foreach (MineKind kind in kinds)
        {
            Require(rows[(int)kind] is not null, "kinds", $"{kind} has no row");
            all.Add(rows[(int)kind]!);
        }

        return all.MoveToImmutable();
    }

    internal static MapPropKind Prop(string? name, string key)
    {
        Require(Enum.TryParse(name, ignoreCase: false, out MapPropKind prop) && Enum.IsDefined(prop) && prop != MapPropKind.None,
            key, $"'{name}' is no prop");
        return prop;
    }

    internal static void Require(bool holds, string key, string reason)
    {
        if (!holds)
        {
            throw new InvalidDataException($"{File}: '{key}' {reason}.");
        }
    }
}
