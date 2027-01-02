// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What the client shows of building is what the server last said (prompt 315): nothing is torn down without it, and a
/// deconstruction is shown only while the client hears of it.
/// </summary>
public sealed class BuildingFaultTests : IAsyncDisposable
{
    private const ulong Seed = 50501UL;

    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-build-faults-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;

    public BuildingFaultTests()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache });
        _session.Feature<GameConfigSession>().Apply(Catalog());
        this.Sink.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "overworld",
            worldKind: WorldKind.Overworld,
            generatorKind: "procedural",
            worldSeed: Seed,
            frequency: ProceduralWorldGenerator.DefaultFrequency,
            position: At(16, 16)));
    }

    private IWorldInboxSink Sink => _session.Parts.Scene.Inbox;

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public void Demolish_WithoutALink_LeavesTheWallStanding()
    {
        this.Sink.ApplyMapStructureChanged(WorldInboxEvent.ForStructureChanged(17, 16, (byte)StructureKind.WoodWall, 0));

        bool asked = _session.Building.TryDemolishStructure(At(17, 16));

        asked.Should().BeFalse("the server never hears of it");
        _session.ChunkWorld.Buildings.TryGetStructure(17, 16, out StructureTile wall).Should().BeTrue();
        wall.Type.Should().Be(StructureKind.WoodWall);
    }

    [Fact]
    public void ADeconstruction_IsForgottenOnceItsChunkLeavesTheRing_AndASiteIsNot()
    {
        this.MarkASiteAndADeconstruction();

        this.WalkTo(16 + (3 * 32), 16);
        this.WalkTo(16, 16);

        this.Markers().Should().Equal("site 20 16");
    }

    [Fact]
    public void ADeconstruction_InsideTheRing_IsKeptAsTheHeroWalks()
    {
        this.MarkASiteAndADeconstruction();

        this.WalkTo(16 + (2 * 32), 16);

        this.Markers().Should().BeEquivalentTo("site 20 16", "down 18 16");
    }

    [Fact]
    public void ADeconstruction_IsForgottenWhenTheHeroRejoins_AndASiteIsNot()
    {
        this.MarkASiteAndADeconstruction();

        this.Sink.RebuildWorldForRejoin(WorldInboxEvent.ForRejoin(
            At(16, 16), Seed, ProceduralWorldGenerator.DefaultFrequency, "overworld", WorldKind.Overworld, "procedural"));

        this.Markers().Should().Equal("site 20 16");
    }

    private void MarkASiteAndADeconstruction()
    {
        this.Sink.ApplyConstructionMarker(new ConstructionMarker(
            18, 16, 1, 1, StructureKind.WoodWall, StructureRotation.North, ConstructionStage.Complete, 0.4f, IsDeconstruction: true));
        this.Sink.ApplyConstructionMarker(new ConstructionMarker(
            20, 16, 1, 1, StructureKind.WoodWall, StructureRotation.North, ConstructionStage.Blueprint, 0f, IsDeconstruction: false));
    }

    // Moves the hero and runs the frame that streams the ground around them.
    private void WalkTo(int tileX, int tileY)
    {
        _session.Simulation.Entities.GetTransform(_session.LocalPlayer).Position = At(tileX, tileY);
        _session.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
    }

    private List<string> Markers()
    {
        List<ConstructionMarker> markers = [];
        _session.CopyConstructionMarkers(markers);
        return markers.ConvertAll(static m => $"{(m.IsDeconstruction ? "down" : "site")} {m.AnchorX} {m.AnchorY}");
    }

    private static Vector2 At(int tileX, int tileY) => new((tileX + 0.5f) * 32f, (tileY + 0.5f) * 32f);

    private static ConfigCatalog Catalog()
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["structures", "status_effects", "items", "recipes", "enhancement", "repair", "food", "needs"])
        {
            byte[] utf8 = File.ReadAllBytes(RepositoryPaths.ConfigFile(name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        return new ConfigCatalog(1U, [.. entries]);
    }
}
