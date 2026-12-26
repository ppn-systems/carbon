// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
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
        _session = new MultiplayerSession(new DesktopOptions { ConfigCacheDirectory = _cache });
        _session.Feature<GameConfigSession>().Apply(Catalog());
        this.Sink.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "overworld",
            worldKind: WorldKind.Overworld,
            generatorKind: "overworld",
            worldSeed: Seed,
            frequency: ProceduralWorldGenerator.DefaultFrequency,
            position: At(16, 16)));
    }

    private IWorldInboxSink Sink => _session;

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
        this.Sink.ApplyMapStructureChanged(17, 16, (byte)StructureKind.WoodWall, 0, false, false);

        bool asked = _session.TryDemolishStructure(At(17, 16));

        asked.Should().BeFalse("the server never hears of it");
        _session.ChunkWorld.Buildings.TryGetStructure(17, 16, out StructureTile wall).Should().BeTrue();
        wall.Type.Should().Be(StructureKind.WoodWall);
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
