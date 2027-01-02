// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Topography;
using Carbon.Maps.Underworld;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The veins of the underworld (ADR-227 D11): beside the ways, richer the further out.</summary>
public sealed class UnderworldVeinsTests
{
    private const ulong Seed = 1337UL;

    private static readonly HashSet<MapPropKind> s_veins =
    [
        MapPropKind.CoalDeposit, MapPropKind.CopperVein, MapPropKind.IronVein, MapPropKind.SilverVein, MapPropKind.GoldVein,
        MapPropKind.EmberiteVein, MapPropKind.StarfallVein, MapPropKind.CrystalCluster, MapPropKind.GlowcapBed,
        MapPropKind.PearlClam, MapPropKind.GeodeBoulder, MapPropKind.ResonantVein, MapPropKind.SlagheartVein,
    ];

    // What a mine near the start never holds, and rough gems.
    private static readonly MapPropKind[] s_ofFurtherOn =
        [MapPropKind.SilverVein, MapPropKind.GoldVein, MapPropKind.EmberiteVein, MapPropKind.StarfallVein, MapPropKind.GeodeBoulder];

    [Fact]
    public void Veins_StandBesideTheWaysAndNeverOnOne()
    {
        UnderworldRig rig = new(Seed);
        List<(int X, int Y, MapProp Prop)> veins = Veins(tilesOut: 900);

        veins.Should().NotBeEmpty();
        veins.Should().NotContain(v => rig.Ground.SampleTile(v.X, v.Y).Soil != UnderworldSoil.Floor);
        veins.Should().OnlyContain(v => rig.Ground.IsBesideWay(v.X, v.Y, UnderworldVeins.Beside));
    }

    [Fact]
    public void Veins_NearTheStart_HoldNoOreOfFurtherOnAndNoGem()
    {
        // Every tile of the first tier, which is where the nearest ascent can be.
        List<(int X, int Y, MapProp Prop)> near =
            [.. Veins(tilesOut: 400).Where(v => ZoneProgression.GetZoneTier(Seed, v.X, v.Y) == 0)];

        near.Should().NotBeEmpty();
        near.Select(v => v.Prop.Type).Should().NotContain(kind => s_ofFurtherOn.Contains(kind));
    }

    [Fact]
    public void Veins_FarOut_HoldTheOresOfTheRichestMines()
    {
        MapPropKind[] far = [.. Veins(tilesOut: 3300, inner: 3200).Select(v => v.Prop.Type).Distinct()];

        far.Should().Contain([MapPropKind.EmberiteVein, MapPropKind.GoldVein, MapPropKind.StarfallVein, MapPropKind.GeodeBoulder]);
    }

    // The veins of the chunks of rings around the origin: all of them near it, every eighth chunk far out.
    private static List<(int X, int Y, MapProp Prop)> Veins(int tilesOut, int inner = 0)
    {
        UnderworldWorldGenerator generator = new(Seed);
        float tileSize = generator.Settings.TileSize;
        int outer = tilesOut / Chunk2D.Size;
        int from = inner / Chunk2D.Size;
        int step = inner > 0 ? 8 : 1;
        Chunk2D chunk = new(0, 0);
        List<(int X, int Y, MapProp Prop)> veins = [];
        for (int cy = -outer; cy <= outer; cy += step)
        {
            for (int cx = -outer; cx <= outer; cx += step)
            {
                double length = Math.Sqrt(((double)cx * cx) + ((double)cy * cy));
                if (length > outer || length < from)
                {
                    continue;
                }

                generator.PopulateChunk(chunk, cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    if (s_veins.Contains(prop.Type))
                    {
                        veins.Add(((int)Math.Floor(prop.WorldPosition.X / tileSize), (int)Math.Floor(prop.WorldPosition.Y / tileSize), prop));
                    }
                }
            }
        }

        return veins;
    }
}
