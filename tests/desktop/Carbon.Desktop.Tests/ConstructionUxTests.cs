// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Tests;

public sealed class ConstructionUxTests
{
    private static ConstructionMarker Site(int x, int y, ConstructionStage stage, float progress = 0f) =>
        new(x, y, 2, 1, StructureKind.Workbench, StructureRotation.North, stage, progress, IsDeconstruction: false);

    [Fact]
    public void Apply_SitePushes_AddUpdateAndRemoveBySameAnchor()
    {
        ConstructionMarkerBook book = new();
        List<ConstructionMarker> markers = [];

        book.Apply(Site(3, 4, ConstructionStage.Blueprint));
        book.Apply(Site(3, 4, ConstructionStage.Frame, 0.5f));
        book.CopyTo(markers);
        markers.Should().ContainSingle().Which.Progress.Should().Be(0.5f);
        book.HasSite(4, 4, StructureKind.Workbench).Should().BeTrue("the 2x1 footprint covers (4,4)");
        book.HasSite(5, 4, StructureKind.Workbench).Should().BeFalse();
        book.HasSite(4, 4, StructureKind.WoodWall).Should().BeFalse("another kind of piece has no frame here");

        book.Apply(Site(3, 4, ConstructionStage.Removed));
        book.CopyTo(markers);
        markers.Should().BeEmpty();
    }

    [Fact]
    public void Apply_Deconstruction_IsTrackedApartFromSites()
    {
        ConstructionMarkerBook book = new();
        List<ConstructionMarker> markers = [];
        ConstructionMarker deconstruct = new(3, 4, 1, 1, StructureKind.WoodWall, StructureRotation.North, ConstructionStage.Complete, 0.4f, IsDeconstruction: true);

        book.Apply(Site(3, 4, ConstructionStage.Blueprint));
        book.Apply(deconstruct);
        book.CopyTo(markers);
        markers.Should().ContainSingle(m => m.IsDeconstruction);
        markers.Should().ContainSingle(m => !m.IsDeconstruction);

        book.Apply(deconstruct with { Stage = ConstructionStage.Removed });
        book.CopyTo(markers);
        markers.Should().ContainSingle().Which.IsDeconstruction.Should().BeFalse("removing a deconstruction leaves the site");
    }

    [Fact]
    public void ReplaceChunkSites_ImportedDelta_ReplacesOnlyThatChunksSites()
    {
        ConstructionMarkerBook book = new();
        book.Apply(Site(3, 4, ConstructionStage.Blueprint));
        book.Apply(Site(40, 4, ConstructionStage.Blueprint));

        ChunkDelta delta = new(0, 0);
        ConstructionSite site = new(StructureKind.WoodWall, StructureRotation.North, ownerId: 1, Footprint.Tile(10, 2));
        delta.Buildings.SetSite(10, 2, site);
        book.ReplaceChunkSites(0, 0, delta.Buildings.Sites, StructureCatalog.LoadEmbedded());

        List<ConstructionMarker> markers = [];
        book.CopyTo(markers);
        markers.Select(m => (m.AnchorX, m.AnchorY)).Should().BeEquivalentTo([(10, 2), (40, 4)]);
        markers.Single(m => m.AnchorX == 10).Type.Should().Be(StructureKind.WoodWall);
    }

    [Fact]
    public void Describe_EveryBuildResultCode_HasADistinctLabel()
    {
        BuildOutcomeCode[] codes = Enum.GetValues<BuildOutcomeCode>();
        string[] labels = [.. codes.Select(BuildOutcomeText.Describe)];

        labels.Should().OnlyContain(l => !string.IsNullOrWhiteSpace(l));
        labels.Distinct().Count().Should().Be(codes.Length, "players must be able to tell the rules apart");
    }
}
