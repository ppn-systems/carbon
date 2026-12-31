// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The signs at the entrances of a village (ADR-152 D4).</summary>
public sealed class VillageSignTests
{

    [Theory]
    [InlineData(42UL)]
    [InlineData(1337UL)]
    [InlineData(2UL)]
    public void Plan_Signs_StandBesideAMainStreetAndBlockNoPathAndNoDoor(ulong seed)
    {
        Dictionary<PointOfInterestKind, int> signed = [];
        int villages = 0;
        int signs = 0;
        foreach ((ProceduralWorldGenerator gen, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(seed))
        {
            villages++;
            HashSet<(int X, int Y)> paved = [.. layout.PavedTiles.ToArray()];
            byte level = gen.SampleTile(poi.TileX, poi.TileY).HeightLevel;
            foreach ((int x, int y) in layout.Signs)
            {
                signs++;
                signed[poi.Type] = signed.GetValueOrDefault(poi.Type) + 1;
                paved.Should().NotContain((x, y));
                gen.SampleTile(x, y).HeightLevel.Should().Be(level);
                gen.SampleTile(x, y).IsSolid.Should().BeFalse();
                layout.Plots.ToArray().Should().NotContain(p => p.Contains(x, y), "a sign stands in no building, porch or yard");
                layout.Plots.ToArray().Should().NotContain(p => VillageBlueprint.FrontTile(p).Equals(new ValueTuple<int, int>(x, y)), "a sign stands before no door");
                layout.Paths.ToArray().Should().NotContain(p => p.DistanceSquaredTo(x + 0.5f, y + 0.5f) <= p.Width * p.Width * 0.25f);
                layout.Paths.ToArray().Should().Contain(
                    p => p.Width >= 3f && p.DistanceSquaredTo(x + 0.5f, y + 0.5f) <= 4.3f * 4.3f, "it stands beside a main street");
                long dx = x - poi.TileX;
                long dy = y - poi.TileY;
                ((dx * dx) + (dy * dy)).Should().BeGreaterThan(8 * 8, "it marks an entrance, not the square");
            }

            layout.Signs.Length.Should().BeLessThanOrEqualTo(4);
        }

        villages.Should().BeGreaterThan(20);
        signs.Should().BeGreaterThan(villages, "most villages have a sign at more than one entrance");
        signed.Keys.Should().HaveCountGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void Plan_Signs_AreFoundInAllFourLands()
    {
        HashSet<PointOfInterestKind> lands = [];
        foreach (ulong seed in new[] { 1UL, 2UL, 42UL, 1337UL })
        {
            foreach ((_, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(seed))
            {
                if (!layout.Signs.IsEmpty)
                {
                    _ = lands.Add(poi.Type);
                }
            }
        }

        lands.Should().HaveCount(4, "river, desert, snow and swamp villages all carry signs");
    }

    [Fact]
    public void Materialize_ASavedVillageWithoutSigns_GetsThemAndNothingTwice()
    {
        (ChunkWorld2D world, LandmarkLayout layout, int sx, int sy) = SignedVillage();
        VillageMaterializer materializer = VillageGenerationTests.NewMaterializer(world);
        int all = materializer.Materialize(sx, sy);
        foreach ((int x, int y) in layout.Signs)
        {
            world.Buildings.TryGetStructure(x, y, out StructureTile sign).Should().BeTrue();
            sign.Type.Should().Be(StructureKind.VillageSign);
            world.Buildings.TryDemolishStructure(x, y).Should().BeTrue();
        }

        materializer.Materialize(sx, sy).Should().Be(layout.Signs.Length, "only the missing signs are put back");
        materializer.Materialize(sx, sy).Should().Be(0);
        world.Buildings.StructureCount.Should().Be(all);
    }

    [Fact]
    public void BuildingService_APlayer_CannotBuildASignOrTakeOneDown()
    {
        (ChunkWorld2D world, LandmarkLayout layout, int sx, int sy) = SignedVillage();
        _ = VillageGenerationTests.NewMaterializer(world).Materialize(sx, sy);
        ConstructionEngine service = ConstructionEngine.ForWorld(world, StructureCatalog.LoadEmbedded(), new BuildPermissionTable());
        (int x, int y) = layout.Signs[0];
        BuildActor player = new(12345UL, x, y + 1, ToolTier: 9);

        service.Placement.Validate(x + 40, y + 40, StructureKind.VillageSign, StructureRotation.North).Should().Be(BuildOutcomeCode.PermissionDenied);
        service.Upkeep.ApplyDeconstructionWork(player, x, y, 1_000_000f, new FakeInventory()).Code.Should().Be(BuildOutcomeCode.ProtectedSettlement);
        service.Rights.JudgeBlow(player, x, y).Should().Be(BuildOutcomeCode.ProtectedSettlement);
        world.Buildings.TryGetStructure(x, y, out StructureTile sign).Should().BeTrue();
        sign.Type.Should().Be(StructureKind.VillageSign);
    }

    private static (ChunkWorld2D World, LandmarkLayout Layout, int SiteX, int SiteY) SignedVillage()
    {
        (ProceduralWorldGenerator gen, PointOfInterest poi, LandmarkLayout layout) =
            VillageGenerationTests.Villages(42UL).First(v => v.Layout.Signs.Length >= 2);
        (int sx, int sy) = VillageMaterializer.SiteOfChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
        return (new ChunkWorld2D(gen), layout, sx, sy);
    }
}
