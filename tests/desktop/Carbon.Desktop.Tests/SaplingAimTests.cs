// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Composition.Passes;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The highlight of a held sapling says what planting it there answers (ADR-040 D1).</summary>
public sealed class SaplingAimTests
{
    private static readonly ColorRgba s_green = new(34, 197, 94, 110);
    private static readonly PropRegrowthRules s_rules = PropRegrowthRules.LoadEmbedded();

    [Theory]
    [InlineData("good ground")]
    [InlineData("the floor of a cavern")]
    [InlineData("a site")]
    [InlineData("a bush")]
    [InlineData("a stump")]
    [InlineData("a cleared stump")]
    public async Task Highlight_OfAHeldSapling_IsGreenExactlyWherePlantingSucceeds(string ground)
    {
        ChunkWorld2D world = ground == "the floor of a cavern" ? new(new CavernWorldGenerator(42UL)) : new(new ProceduralWorldGenerator(42UL));
        (int x, int y) = Arrange(world, ground);
        RecordingWorldSession session = new() { World = world, PlayerPosition = new Vector2(x, y) * world.TileSize };
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable held = session.ConfigureAwait(true);
        session.Items.Rules.ItemCatalog.TryGetByCode("sapling", out ItemCatalogEntry? sapling).Should().BeTrue();
        session[0] = new ItemSlot(sapling!.Id, 1);

        bool green = IsGreen(session, world, x, y);
        PlantOutcome answer = world.PropEdits.Trees.TryPlantTree(x, y, s_rules, currentTick: 0UL, tickRate: 10, out _);

        green.Should().Be(answer == PlantOutcome.Planted, $"planting on {ground} answers {answer}");
    }

    private static bool IsGreen(RecordingWorldSession session, ChunkWorld2D world, int x, int y)
    {
        using GeometryCapture capture = new();
        AimPass pass = new(new LoadedArt(null, new LootDropTracker()));
        WorldFrame frame = new() { Chunks = world };
        IReadOnlyList<VertexColor> drawn = capture.Draw(batch => pass.Draw(in frame, batch, new PlacementPreview(true, x, y), palette: null, session, session));
        return drawn.Any(v => v.Color == GeometryCapture.Packed(s_green));
    }

    private static (int X, int Y) Arrange(ChunkWorld2D world, string ground)
    {
        bool bush = ground == "a bush";
        (int x, int y) = Find(world, bush);
        switch (ground)
        {
            case "a site":
                world.SiteBook.ImportSite(StructureKind.WoodWall, StructureRotation.North, Footprint.Tile(x, y), ConstructionStage.Blueprint, 0f);
                break;
            case "a stump":
            case "a cleared stump":
                world.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, 10, out MapProp planted).Should().Be(PlantOutcome.Planted);
                PropDestructibility state = s_rules.Trees.StateOf(planted.Type, TreeGrowthStage.Stump);
                state = ground == "a stump" ? state : state with { CurrentDurability = 0f, IsDestroyed = true };
                world.PropEdits.Trees.TrySetTreeStageAt(x, y, TreeGrowthStage.Stump, state, 0UL, out _).Should().BeTrue();
                break;
            default:
                break;
        }

        return (x, y);
    }

    // The first tile of the loaded ground: open for a tree, or, in a cavern, any open floor; or one with a bush on it.
    private static (int X, int Y) Find(ChunkWorld2D world, bool bush)
    {
        for (int cy = -8; cy <= 8; cy++)
        {
            for (int cx = -8; cx <= 8; cx++)
            {
                _ = world.Chunks.GetOrCreate(cx, cy);
                for (int y = cy * Chunk2D.Size; y < (cy + 1) * Chunk2D.Size; y++)
                {
                    for (int x = cx * Chunk2D.Size; x < (cx + 1) * Chunk2D.Size; x++)
                    {
                        MapTile tile = world.Chunks.LoadTile(x, y);
                        bool takesTree = world.Generator is CavernWorldGenerator || BiomePropTables.TryGetPlantedTree(tile.Biome, out _);
                        bool there = world.Props.TryGetPropAt(x, y, out MapProp prop);
                        if (!tile.IsSolid && takesTree && !world.Buildings.TryGetStructure(x, y, out _) &&
                            (bush ? there && prop.Type == MapPropKind.Bush : !there))
                        {
                            return (x, y);
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("no such tile near the origin");
    }
}
