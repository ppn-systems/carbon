// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Cloth hangs: what a drawing marks, where the wind pushes it and where it stays still.</summary>
public sealed class ClothHangTests
{
    private const float TileSize = 64f;
    private const float ArtPixel = 1.5f;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void The_hem_of_a_cloth_moves_and_its_upper_line_stays(int turns)
    {
        // A cloth with a sign on it: both hang from the cloth's upper line, y = 4, down to its hem, y = 24.
        CompiledVectorShape cloth = Hanging(VectorShapeKind.Rect, new Vector2(8f, 4f), new Vector2(16f, 20f));
        CompiledVectorShape sign = Hanging(VectorShapeKind.Ellipse, new Vector2(16f, 14f), new Vector2(4f, 4f));
        ChunkMeshBuilder builder = new();

        VectorMeshBaker.StampFootprintShapes(builder, [cloth, sign], 0f, 0f, TileSize, 1, 1, turns, inWind: true);

        GroundVertex[] corners = builder.Vertices.ToArray();
        GroundVertex[] line = [.. corners.Where(v => Depth(v.Position, turns) <= 8.01f)];
        GroundVertex[] hem = [.. corners.Where(v => Depth(v.Position, turns) >= 47.99f)];
        line.Should().NotBeEmpty().And.OnlyContain(v => v.Mark == 0f, "the line it hangs from is nailed there");
        hem.Should().NotBeEmpty().And.OnlyContain(v => v.Mark == GroundVertex.HangMark + 1f);
        corners.Skip(4).Should().OnlyContain(v => v.Mark > GroundVertex.HangMark && v.Mark < GroundVertex.HangMark + 1f, "the sign lies on the cloth");

        List<int> moved = [];
        for (float time = 0f; time < 40f; time += 0.25f)
        {
            WindField wind = new(time, 1f);
            foreach (GroundVertex vertex in line)
            {
                TerrainShader.ClothShift(vertex.Position, in wind, vertex.Mark, ArtPixel).Should().Be(0);
            }

            moved.AddRange(hem.Select(v => TerrainShader.ClothShift(v.Position, in wind, v.Mark, ArtPixel)));
        }

        moved.Should().OnlyContain(shift => shift >= 0 && shift <= 2, "east, and never more than two art pixels");
        moved.Max().Should().Be(2);
    }

    [Theory]
    [InlineData(StructureKind.Banner)]
    [InlineData(StructureKind.GuardPost)]
    [InlineData(StructureKind.MarketStall)]
    public void A_banner_in_a_house_hangs_still(StructureKind kind)
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available to the tests");
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        for (int i = 2; i <= 9; i++)
        {
            world.Buildings.ForcePlaceStructure(i, 2, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(i, 9, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(2, i, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(9, i, StructureKind.WoodWall);
        }

        world.Buildings.ForcePlaceStructure(5, 5, kind);
        world.Buildings.ForcePlaceStructure(20, 5, kind);
        world.Buildings.Roofs.IsRoofedAt(5, 5).Should().BeTrue();

        Hung(world, art, 5).Should().Be(0, "no wind gets into a room");
        Hung(world, art, 20).Should().BeGreaterThan(0, "the drawing says its cloth hangs");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_cape_is_blown_east_whichever_way_its_wearer_looks(bool mirrored)
    {
        CompiledVectorRig rig = new(34f, 34f, new Vector2[(int)VectorBoneId.Count], [], new Dictionary<string, CompiledVectorAnimation>())
        {
            Id = "test",
            Title = "Test",
            Level = 1,
            AccentColor = new ColorRgba(255, 255, 255, 255),
            HeadTopOffset = 30f,
            SouthGrip = Vector2.Zero,
            SideGrip = Vector2.Zero,
            NorthGrip = Vector2.Zero,
            CapeSpring = new SecondaryMotionConfig(Stiffness: 140f, Damping: 14f, VelocityGain: 0.002f),
        };
        FigureAnimator tracker = new();

        float turned = tracker.Swing(1UL, rig, 0f, 0f, CapeBlow.MostRadians, mirrored).CapeRadians;

        // A positive turn swings a hem to -x in the rig, which a mirrored figure draws to the east.
        turned.Should().BeApproximately(mirrored ? CapeBlow.MostRadians : -CapeBlow.MostRadians, 1e-6f);
    }

    [Fact]
    public void A_cape_is_not_blown_under_a_roof_or_in_water()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        for (int i = 2; i <= 8; i++)
        {
            world.Buildings.ForcePlaceStructure(i, 2, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(i, 8, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(2, i, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(8, i, StructureKind.WoodWall);
        }

        WindField wind = new(12f, 1f);
        Vector2 outside = new((20 * 32f) + 16f, (5 * 32f) + 16f);

        CapeBlow.Radians(world, new Vector2((5 * 32f) + 16f, (5 * 32f) + 16f), in wind, inWater: false).Should().Be(0f);
        CapeBlow.Radians(world, outside, in wind, inWater: true).Should().Be(0f);
        CapeBlow.Radians(world, outside, in wind, inWater: false).Should().BeInRange(0.01f, CapeBlow.MostRadians);
        CapeBlow.Radians(world, outside, wind.Sheltered, inWater: false).Should().Be(0f);
    }

    // How many corners of a structure's tile hang.
    private static int Hung(ChunkWorld2D world, IVectorArtLibrary art, int tile)
    {
        ChunkMeshBuilder builder = new();
        StructureTileBaker.BakeStructures(builder, tile, 5, tile * 32f, 5 * 32f, world, 32f, art);
        int hung = 0;
        foreach (GroundVertex vertex in builder.Vertices)
        {
            hung += vertex.Kind > GroundVertex.HangMark ? 1 : 0;
        }

        return hung;
    }

    // How far below the authored upper edge of the tile a corner lies, in world units, after a footprint's quarter turns.
    private static float Depth(Vector2 position, int turns) => turns switch
    {
        0 => position.Y,
        1 => TileSize - position.X,
        2 => TileSize - position.Y,
        _ => position.X,
    };

    private static CompiledVectorShape Hanging(VectorShapeKind kind, Vector2 p0, Vector2 p1) =>
        new(kind, VectorBoneId.Root, VectorFacingFilter.Any, p0, p1, 0f, 0f, new ColorRgba(10, 20, 30), false, default, 0f, null)
        {
            Hangs = true,
        };
}
