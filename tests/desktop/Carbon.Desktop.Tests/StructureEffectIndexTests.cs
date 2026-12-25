// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The flames, lights and smoke a base has are found again when the player walks back to it.</summary>
public sealed class StructureEffectIndexTests
{
    private const float TileSize = 32f;
    private const float FarAway = 32f * TileSize * 40f;

    [Fact]
    public void Refresh_ComingHomeAfterAStructureChangedFarAway_FindsTheTorchAgain()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: TileSize);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        world.Buildings.ForcePlaceStructure(2, 2, StructureKind.StandingTorch);
        VisibleStructureEffectIndex index = new();
        index.Refresh(world);
        index.GetSpan(StructureKind.StandingTorch).Length.Should().Be(1);

        world.UpdateAroundPosition(new Vector2(FarAway, 0f), chunkRadius: 1, evictionRadius: 2);
        world.Buildings.ForcePlaceStructure(2000, 2000, StructureKind.WoodDoor);
        index.Refresh(world);
        index.GetSpan(StructureKind.StandingTorch).Length.Should().Be(0, "the base is not loaded");

        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        index.Refresh(world);

        index.GetSpan(StructureKind.StandingTorch).ToArray().Should().Equal((2, 2));
    }
}
