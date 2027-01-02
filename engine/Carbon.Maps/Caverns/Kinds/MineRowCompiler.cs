// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>Judges one kind of mine and builds its row.</summary>
internal static class MineRowCompiler
{
    public static MineRow Compile(
        MineRowDocument row,
        MineKind kind,
        float favourFactor,
        List<MineBand> bands,
        ImmutableArray<MineTrap> traps)
    {
        string key = $"kinds.{row.Id}";
        MineCompiler.Require(row.Biomes is { Count: > 0 }, key, "needs biomes");
        MineCompiler.Require(row.Favours is not null && row.Favours.Count == bands.Count, key, "needs one favoured ore for each band");
        MineCompiler.Require(row.Scatter is { Count: > 0 }, key, "needs something on its floor");
        MineCompiler.Require(row.Traps is { Count: > 0 }, key, "needs a trap");
        MineCompiler.Require(row.Monsters is { Count: >= 3 and <= 4 }, key, "weighs three or four species up");

        ImmutableArray<BiomeKind>.Builder biomes = ImmutableArray.CreateBuilder<BiomeKind>();
        foreach (string name in row.Biomes!)
        {
            MineCompiler.Require(
                Enum.TryParse(name, out BiomeKind biome) && Enum.IsDefined(biome) && MineCompiler.HoldsEntrance(biome),
                $"{key}.biomes", $"'{name}' is no land with an entrance");
            biomes.Add(Enum.Parse<BiomeKind>(name));
        }

        foreach ((string monster, float weight) in row.Monsters!)
        {
            MineCompiler.Require(weight > 0f, $"{key}.monsters.{monster}", "must have a weight");
        }

        return new MineRow(
            kind,
            biomes.ToImmutable(),
            Ores(row, key, favourFactor, bands),
            Scatter(row, key),
            TrapShares(row, key, traps),
            new Dictionary<string, float>(row.Monsters, StringComparer.Ordinal));
    }

    // The favoured ore grows by the factor and the others give way, so that the shares still sum to one.
    private static ImmutableArray<MineOreTable> Ores(
        MineRowDocument row, string key, float factor, List<MineBand> bands)
    {
        ImmutableArray<MineOreTable>.Builder tables = ImmutableArray.CreateBuilder<MineOreTable>(bands.Count);
        for (int i = 0; i < bands.Count; i++)
        {
            (int minTier, Dictionary<MapPropKind, float> shares, MapPropKind lode, int chamberChance, MapPropKind chamberOre) = bands[i];
            MapPropKind favoured = MineCompiler.Prop(row.Favours![i], $"{key}.favours");
            MineCompiler.Require(shares.TryGetValue(favoured, out float share), $"{key}.favours", $"{favoured} is not of band {i}");
            float grown = share * factor;
            MineCompiler.Require(grown < 1f, $"{key}.favours", $"{favoured} would take everything");
            float others = (1f - grown) / (1f - share);

            ImmutableArray<MapPropKind>.Builder ores = ImmutableArray.CreateBuilder<MapPropKind>(shares.Count);
            ImmutableArray<float>.Builder result = ImmutableArray.CreateBuilder<float>(shares.Count);
            foreach ((MapPropKind ore, float weight) in shares)
            {
                ores.Add(Replaced(row, key, ore, minTier));
                result.Add(ore == favoured ? grown : weight * others);
            }

            MapPropKind motherlode = lode == MapPropKind.None ? lode : Replaced(row, key, lode, minTier);
            tables.Add(new MineOreTable(
                minTier, ores.MoveToImmutable(), result.MoveToImmutable(), motherlode, chamberChance, Replaced(row, key, chamberOre, minTier)));
        }

        return tables.MoveToImmutable();
    }

    private static MapPropKind Replaced(MineRowDocument row, string key, MapPropKind ore, int minTier)
    {
        foreach (MineReplaceDocument replace in row.Replaces ?? [])
        {
            if (MineCompiler.Prop(replace.From, $"{key}.replaces") == ore && minTier >= replace.MinTier)
            {
                return MineCompiler.Prop(replace.To, $"{key}.replaces");
            }
        }

        return ore;
    }

    private static ImmutableArray<MineScatter> Scatter(MineRowDocument row, string key)
    {
        ImmutableArray<MineScatter>.Builder scatter = ImmutableArray.CreateBuilder<MineScatter>(row.Scatter!.Count);
        float floor = 0f;
        foreach (MineScatterDocument item in row.Scatter)
        {
            MineCompiler.Require(item.Chance > 0f, $"{key}.scatter", "needs a chance");
            floor += item.Chance;
            scatter.Add(new MineScatter(MineCompiler.Prop(item.Prop, $"{key}.scatter"), item.Chance, item.NearWall));
        }

        MineCompiler.Require(floor < 0.5f, $"{key}.scatter", "would cover the floor");
        return scatter.MoveToImmutable();
    }

    private static ImmutableArray<MineScatter> TrapShares(MineRowDocument row, string key, ImmutableArray<MineTrap> traps)
    {
        ImmutableArray<MineScatter>.Builder shares = ImmutableArray.CreateBuilder<MineScatter>(row.Traps!.Count);
        foreach (MineRowTrapDocument item in row.Traps)
        {
            MapPropKind prop = MineCompiler.Prop(item.Prop, $"{key}.traps");
            bool known = false;
            foreach (MineTrap trap in traps)
            {
                known |= trap.Prop == prop;
            }

            MineCompiler.Require(known && item.Chance is > 0f and < 0.1f, $"{key}.traps", $"{prop} is no trap with a chance");
            shares.Add(new MineScatter(prop, item.Chance, NearWall: false));
        }

        return shares.MoveToImmutable();
    }
}
