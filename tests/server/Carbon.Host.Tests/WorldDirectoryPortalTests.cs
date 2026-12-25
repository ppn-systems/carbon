// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A portal packet names the tile and the target; both come from the client and neither is taken on trust.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldDirectoryPortalTests
{
    private const ulong Conn = 71UL;

    [Theory]
    [InlineData("overworld", "skyhaven")]
    [InlineData("skyhaven", "overworld")]
    public async Task PortalInteract_WithNoBalloonAtTheTile_IsRefused(string from, string to)
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        AuthoritativeWorld source = World(directory, from);
        Vector2 position = source.DefaultSpawnWorldPosition;
        Enter(directory, from, position);
        (int x, int y) = TileOf(position);

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, to, x, y).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.OutOfRange, "the player's own tile is near, but holds no balloon");
        directory.ResolveForConnection(Conn).Should().BeSameAs(source);
    }

    [Fact]
    public async Task PortalInteract_ToATargetTheSourceHasNoPortalTo_IsRefused()
    {
        WorldDirectory directory = await CreateAsync(CatalogWithoutSkyhavenPortals()).ConfigureAwait(true);
        AuthoritativeWorld town = World(directory, "skyhaven");
        Enter(directory, "skyhaven", new Vector2(16f, 41f * 32f));

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, "overworld", 0, 41).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Invalid);
        directory.ResolveForConnection(Conn).Should().BeSameAs(town);
    }

    [Fact]
    public async Task PortalInteract_FromACaveExit_LeadsOnlyToTheOverworld()
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        AuthoritativeWorld caverns = World(directory, "caverns");
        CaveEntranceSite site = FindCave();
        Enter(directory, "caverns", new Vector2((site.TileX + 0.5f) * 32f, (site.TileY + 1.25f) * 32f));

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, "skyhaven", site.TileX, site.TileY).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Invalid);
        directory.ResolveForConnection(Conn).Should().BeSameAs(caverns);
    }

    [Fact]
    public async Task PortalInteract_OfADeadPlayerAtTheBalloon_IsRefusedAndTheyStayDead()
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        AuthoritativeWorld town = World(directory, "skyhaven");
        Enter(directory, "skyhaven", new Vector2(16f, 41f * 32f));
        await KillAsync(directory).ConfigureAwait(true);

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, "overworld", 0, 41).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Forbidden);
        directory.ResolveForConnection(Conn).Should().BeSameAs(town);
        town.IsPlayerDead(Conn).Should().BeTrue("a transfer would have revived them");
    }

    [Theory]
    [InlineData(WorldPortalTargets.WaystoneHome)]
    [InlineData(WorldPortalTargets.WaystoneTravelPrefix + "1")]
    public async Task PortalInteract_OfADeadPlayerAtAWaystone_IsRefused(string target)
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        AuthoritativeWorld town = World(directory, "skyhaven");
        Enter(directory, "skyhaven", new Vector2(16f, 16f));
        town.Chunks.Buildings.ForcePlaceStructure(1, 0, StructureKind.Waystone);
        await KillAsync(directory).ConfigureAwait(true);

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, target, 1, 0).ConfigureAwait(true);

        outcome.Status.Should().NotBe(OpStatus.Ok);
        town.IsPlayerDead(Conn).Should().BeTrue("a journey would have revived them");
    }

    private static async Task<WorldDirectory> CreateAsync(WorldTemplateCatalog catalog)
    {
        WorldDirectory directory = new(catalog, template => new AuthoritativeWorldDependencies
        {
            RiftStore = new InMemoryRiftStore(),
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new NullOutboundSink(),
            Logger = NullLogger.Instance,
        });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        return directory;
    }

    private static WorldTemplateCatalog CatalogWithoutSkyhavenPortals()
    {
        using Stream stream = typeof(WorldTemplateCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith("worlds.json", StringComparison.Ordinal))
            .Select(typeof(WorldTemplateCatalog).Assembly.GetManifestResourceStream)
            .Single()!;
        using StreamReader reader = new(stream);
        return WorldTemplateCatalog.LoadFromJson(reader.ReadToEnd().Replace("\"targetWorldId\": \"overworld\"", "\"targetWorldId\": \"nowhere\"", StringComparison.Ordinal));
    }

    private static AuthoritativeWorld World(WorldDirectory directory, string worldId)
    {
        directory.TryGetWorld(worldId, out AuthoritativeWorld? world).Should().BeTrue();
        return world!;
    }

    private static (int X, int Y) TileOf(Vector2 position) => ((int)MathF.Floor(position.X / 32f), (int)MathF.Floor(position.Y / 32f));

    private static void Enter(WorldDirectory directory, string worldId, Vector2 position)
    {
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Traveller", 1, new CharacterLook(1, 0, []), position.X, position.Y, 100f, 100f, 0, [],
            DateTimeOffset.UtcNow, WorldId: worldId);
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
    }

    private static async Task KillAsync(WorldDirectory directory)
    {
        AuthoritativeWorld world = directory.ResolveForConnection(Conn);
        ValueTask<WorldAdminOutcome> kill = world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.KillTarget, ActorConnectionId: Conn, TargetConnectionId: Conn));
        directory.StepFixedTick();
        (await kill.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        world.IsPlayerDead(Conn).Should().BeTrue();
    }

    private static CaveEntranceSite FindCave()
    {
        CaveEntranceResolver caves = new ProceduralWorldGenerator(1337UL).Caves;
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                if (caves.GetCell(cx, cy) is { Exists: true } site)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException("No cave near the origin.");
    }
}
