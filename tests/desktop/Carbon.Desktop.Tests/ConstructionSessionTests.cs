// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Desktop.Networking.World.Lifecycle;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the construction preview and marker state that used to live in <c>MultiplayerSession</c>.</summary>
public sealed class ConstructionSessionTests
{
    private const float TileSize = 32f;
    private static readonly Vector2 s_farAway = new(-1_000_000f, -1_000_000f);
    private readonly StructureCatalog _catalog = StructureCatalog.LoadEmbedded();
    private readonly ChunkWorld2D _world;
    private readonly (int X, int Y) _freeTile;

    public ConstructionSessionTests()
    {
        _world = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL));
        (int sx, int sy) = _world.SpawnTile;
        _world.UpdateAroundPosition(new Vector2(sx * TileSize, sy * TileSize), chunkRadius: 2, evictionRadius: 4);
        PlacementPreview probe = new();
        for (int dy = -12; dy <= 12 && _freeTile == default; dy++)
        {
            for (int dx = -12; dx <= 12; dx++)
            {
                if (probe.PreviewLocked(_world, _catalog, [], s_farAway, TileSize, sx + dx, sy + dy, StructureKind.WoodWall, StructureRotation.North) == BuildOutcomeCode.Ok)
                {
                    _freeTile = (sx + dx, sy + dy);
                    break;
                }
            }
        }
    }

    [Fact]
    public void PreviewLocked_LocalPlayerOnTheTile_IsBlockedByEntity()
    {
        _freeTile.Should().NotBe((0, 0), "the spawn area has a free tile for a wall");
        PlacementPreview preview = new();

        BuildOutcomeCode result = preview.PreviewLocked(_world, _catalog, [], TileCenter(_freeTile), TileSize, _freeTile.X, _freeTile.Y, StructureKind.WoodWall, StructureRotation.North);

        result.Should().Be(BuildOutcomeCode.BlockedByEntity);
    }

    [Theory]
    [InlineData(EntityKind.Monster, BuildOutcomeCode.BlockedByEntity)]
    [InlineData(EntityKind.LootDrop, BuildOutcomeCode.Ok)]
    [InlineData(EntityKind.Projectile, BuildOutcomeCode.Ok)]
    public void PreviewLocked_RemoteOnTheTile_BlocksUnlessLootOrProjectile(EntityKind kind, BuildOutcomeCode expected)
    {
        PlacementPreview preview = new();
        RemoteEntityView remote = new(1UL, kind, string.Empty, TileCenter(_freeTile), Vector2.Zero, 7f, 1f, 1f);

        BuildOutcomeCode result = preview.PreviewLocked(_world, _catalog, [remote], s_farAway, TileSize, _freeTile.X, _freeTile.Y, StructureKind.WoodWall, StructureRotation.North);

        result.Should().Be(expected);
    }

    [Fact]
    public void ApplyConstructionMarker_Blueprint_ImportsTheSiteSoPreviewsSeeIt_ThenCompleteForgetsIt()
    {
        ConstructionSession construction = this.SessionOver(_world);
        ConstructionMarker blueprint = new(_freeTile.X, _freeTile.Y, 1, 1, StructureKind.WoodWall, StructureRotation.North, ConstructionStage.Blueprint, 0.5f, IsDeconstruction: false);

        construction.ApplyConstructionMarker(in blueprint);

        List<ConstructionMarker> markers = [];
        construction.CopyConstructionMarkers(markers);
        markers.Should().ContainSingle().Which.Should().Be(blueprint);
        new PlacementPreview()
            .PreviewLocked(_world, _catalog, [], s_farAway, TileSize, _freeTile.X, _freeTile.Y, StructureKind.WoodWall, StructureRotation.North)
            .Should().Be(BuildOutcomeCode.BlockedByConstructionSite, "the client ledger imported the pushed site");

        construction.ApplyConstructionMarker(blueprint with { Stage = ConstructionStage.Complete, Progress = 1f });

        _world.SiteBook.TryGetSiteAt(_freeTile.X, _freeTile.Y, out _, out _, out _).Should().BeFalse("a finished site leaves the ledger");
    }

    [Fact]
    public void ClearLocked_ForgetsEveryMarker()
    {
        ConstructionSession construction = this.SessionOver(null);
        ConstructionMarker marker = new(1, 1, 1, 1, StructureKind.WoodWall, StructureRotation.North, ConstructionStage.Frame, 0.1f, IsDeconstruction: true);
        construction.ApplyConstructionMarker(in marker);

        construction.ClearLocked();

        List<ConstructionMarker> markers = [];
        construction.CopyConstructionMarkers(markers);
        markers.Should().BeEmpty();
    }

    [Fact]
    public async Task ZoneEntry_SiteOfTheLastZone_IsForgotten()
    {
        MultiplayerSession client = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        client.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        ConstructionMarker site = new(1, 1, 1, 1, StructureKind.WoodWall, StructureRotation.North, ConstructionStage.Frame, 0.1f, IsDeconstruction: false);
        client.Parts.Scene.Construction.ApplyConstructionMarker(in site);
        using WorldZoneTransferredEvent transfer = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = "cave_1",
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = "cavern",
            WorldSeed = 1337UL,
            Frequency = 0.02f,
        };

        client.Feature<WorldJourney>().OnWorldZoneTransferredEvent(transfer);
        client.ReplicatedWorld.Drain(client.Parts.Scene.Inbox);

        List<ConstructionMarker> markers = [];
        client.Parts.Scene.Construction.CopyConstructionMarkers(markers);
        markers.Should().BeEmpty();
    }

    private static Vector2 TileCenter((int X, int Y) tile) => new((tile.X + 0.5f) * TileSize, (tile.Y + 0.5f) * TileSize);

    private ConstructionSession SessionOver(ChunkWorld2D? world)
    {
        ReplicatedWorld replicated = new() { ChunkWorld = world };
        return new ConstructionSession(replicated, new LocalAvatar(replicated), new SyncedStructureCatalog(), static () => []);
    }
}
