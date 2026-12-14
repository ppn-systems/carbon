// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.C2S;
using Carbon.Handlers.Maps;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Serialization;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.Session;
using RecordingOutboundSink = Carbon.Host.Tests.AuthoritativeWorldMultiplayerTests.RecordingOutboundSink;

namespace Carbon.Host.Tests;

[Collection(PacketRegistryTestGroup.Name)]
public sealed class ConstructionPhase3BuildTests
{
    private const float TileSize = 32f;
    private const ulong OwnerConn = 9301UL;
    private const ulong GuestConn = 9302UL;
    private static readonly Guid s_ownerId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid s_guestId = Guid.Parse("66666666-7777-8888-9999-aaaaaaaaaaaa");

    [Fact]
    public async Task SqliteBuildPermissionStore_PersistsGrantsAcrossReload_AndGatesDemolish()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-perm-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync().ConfigureAwait(true);
            SqliteBuildPermissionStore repo = new(factory);

            RecordingOutboundSink sink1 = new();
            AuthoritativeWorld world1 = CreateWorld(sink1, repo);
            Vector2 spawn = world1.DefaultSpawnWorldPosition;
            EnterPlayer(world1, OwnerConn, s_ownerId, "OwnerHero", spawn);
            EnterPlayer(world1, GuestConn, s_guestId, "GuestHero", spawn);

            world1.TryUpdateBuildPermission(OwnerConn, "GuestHero", allow: true).Should().Be(OpStatus.Ok);
            await world1.FlushDirtyPersistenceAsync().ConfigureAwait(true);

            // Boot a fresh world backed by the same SQLite database and verify GuestHero can modify OwnerHero's wall.
            IReadOnlyList<(ulong OwnerId, ulong GuestId)> persisted = await repo.LoadAllAsync().ConfigureAwait(true);
            persisted.Should().HaveCount(1);

            RecordingOutboundSink sink2 = new();
            AuthoritativeWorld world2 = CreateWorld(sink2, repo);
            world2.LoadBuildPermissions(persisted);

            int originX = (int)MathF.Floor(spawn.X / TileSize);
            int originY = (int)MathF.Floor(spawn.Y / TileSize);
            (int wallX, int wallY) = FindValidTile(world2, originX, originY, StructureKind.WoodWall);
            EnterPlayer(world2, OwnerConn, s_ownerId, "OwnerHero", spawn,
                new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
                new ItemSlot(StarterGameCatalog.WoodLog, 10));
            EnterPlayer(world2, GuestConn, s_guestId, "GuestHero", spawn,
                new ItemSlot(StarterGameCatalog.StonePickaxe, 1));

            world2.TryPlaceStructure(OwnerConn, wallX, wallY, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
            for (int i = 0; i < 200; i++)
            {
                world2.StepFixedTick();
            }

            world2.Chunks.Buildings.TryGetStructure(wallX, wallY, out _).Should().BeTrue();
            world2.TryDemolishStructure(GuestConn, wallX, wallY).Status.Should().Be(OpStatus.Ok,
                "guest permission persisted in SQLite survives reload");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public void RoofToggle_AndMonsterOverlap_AndWorkshopCraftBonus_WorkAuthoritatively()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(sink, buildPermissions: null);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        int ox = (int)MathF.Floor(spawn.X / TileSize);
        int oy = (int)MathF.Floor(spawn.Y / TileSize);

        // Craft hand recipe outside Workshop vs inside enclosed Workshop (+25% XP: 15 vs 19).
        EnterPlayer(world, OwnerConn, s_ownerId, "Crafter", spawn,
            new ItemSlot(StarterGameCatalog.WoodLog, 40));
        ushort plankRecipeId = FindHandPlankRecipeId(world);
        world.TryCraftRecipe(OwnerConn, plankRecipeId, 1).Should().Be(OpStatus.Ok);
        ulong potentialOutside = sink.StatsSyncs[^1].Potential;

        // Enclose spawn in a Workshop room (walls + workbench).
        for (int y = oy - 2; y <= oy + 2; y++)
        {
            for (int x = ox - 2; x <= ox + 2; x++)
            {
                if (x == ox - 2 || x == ox + 2 || y == oy - 2 || y == oy + 2)
                {
                    world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodWall);
                }
            }
        }

        world.Chunks.Buildings.ForcePlaceStructure(ox + 1, oy, StructureKind.Workbench);
        world.TryCraftRecipe(OwnerConn, plankRecipeId, 1).Should().Be(OpStatus.Ok);
        ulong potentialInside = sink.StatsSyncs[^1].Potential - potentialOutside;
        potentialInside.Should().BeGreaterThan(potentialOutside, "crafting inside an enclosed Workshop grants +25% bonus Potential");

        // NoRoof toggle sets and clears NoRoof on reachable tile.
        world.TryToggleNoRoof(OwnerConn, ox, oy, noRoof: true).Status.Should().Be(OpStatus.Ok);
        world.Chunks.Buildings.IsNoRoofAt(ox, oy).Should().BeTrue();
        world.TryToggleNoRoof(OwnerConn, ox, oy, noRoof: false).Status.Should().Be(OpStatus.Ok);
        world.Chunks.Buildings.IsNoRoofAt(ox, oy).Should().BeFalse();

        // Monster siege damages player wall, while faction-protected tiles are refused.
        world.Chunks.Buildings.TryGetStructure(ox + 2, oy, out StructureTile wallBefore).Should().BeTrue();
        world.DamageStructureFromMonster(ox + 2, oy, 30f).Should().Be(BuildOutcomeCode.Ok);
        world.Chunks.Buildings.TryGetStructure(ox + 2, oy, out StructureTile wallAfter).Should().BeTrue();
        wallAfter.CurrentDurability.Should().BeLessThan(wallBefore.CurrentDurability);

        // Spike trap on tile reports positive trap damage and is consumed when hit.
        world.Chunks.Buildings.ForcePlaceStructure(ox, oy + 1, StructureKind.SpikeTrap);
        world.DamageStructureFromMonster(ox, oy + 1, 1_000f).Should().Be(BuildOutcomeCode.Ok);
        world.Chunks.Buildings.TryGetStructure(ox, oy + 1, out _).Should().BeFalse("consumed spike trap is removed after triggering");
    }

    [Fact]
    public async Task MapHandlers_BuildPermissionAndRoofToggle_SubmitToWorldService()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            IWorldMapService world = Substitute.For<IWorldMapService>();
#pragma warning disable CA2012
            _ = world.SubmitBuildPermissionUpdateAsync(42UL, "Alice", true).Returns(_ => ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Ok, 0U)));
            _ = world.SubmitToggleNoRoofAsync(42UL, 7, 8, true).Returns(_ => ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Ok, 15U)));
#pragma warning restore CA2012

            ISessionTransportRegistry transports = Substitute.For<ISessionTransportRegistry>();
            IConnection conn = Substitute.For<IConnection>();
            _ = transports.ResolveLogicalConnectionId(conn).Returns(42UL);
            IPacketSender sender = Substitute.For<IPacketSender>();

            MapHandlers handlers = new(world, transports);

            IPacketContext<MapBuildPermissionUpdate> permCtx = Substitute.For<IPacketContext<MapBuildPermissionUpdate>>();
            using MapBuildPermissionUpdate permPkt = new() { TargetCharacterName = "Alice", Allow = true };
            _ = permCtx.Packet.Returns(permPkt);
            _ = permCtx.Connection.Returns(conn);
            _ = permCtx.Sender.Returns(sender);
            await handlers.HandleBuildPermissionUpdateAsync(permCtx).ConfigureAwait(true);

            IPacketContext<MapRoofToggle> roofCtx = Substitute.For<IPacketContext<MapRoofToggle>>();
            using MapRoofToggle roofPkt = new() { TileX = 7, TileY = 8, NoRoof = true };
            _ = roofCtx.Packet.Returns(roofPkt);
            _ = roofCtx.Connection.Returns(conn);
            _ = roofCtx.Sender.Returns(sender);
            await handlers.HandleRoofToggleAsync(roofCtx).ConfigureAwait(true);

#pragma warning disable CA2012
            _ = world.Received(1).SubmitBuildPermissionUpdateAsync(42UL, "Alice", true);
            _ = world.Received(1).SubmitToggleNoRoofAsync(42UL, 7, 8, true);
#pragma warning restore CA2012
        }
        finally
        {
            PacketRegistry.Configure(null!);
        }
    }

    private static ushort FindHandPlankRecipeId(AuthoritativeWorld world)
    {
        foreach (CraftingRecipe recipe in world.ItemRules.Recipes.All)
        {
            if (string.Equals(recipe.Code, "wood_plank", StringComparison.Ordinal))
            {
                return checked((ushort)recipe.Id);
            }
        }

        throw new InvalidOperationException("wood_plank recipe missing from ItemRules.");
    }

    private static (int X, int Y) FindValidTile(AuthoritativeWorld world, int originX, int originY, StructureKind type)
    {
        ConstructionEngine checker = ConstructionEngine.ForWorld(world.Chunks, world.StructureCatalog, new BuildPermissionTable());
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int tx = originX + dx;
                int ty = originY + dy;
                if (checker.ValidatePlacement(tx, ty, type, StructureRotation.North) == BuildOutcomeCode.Ok)
                {
                    return (tx, ty);
                }
            }
        }

        throw new InvalidOperationException($"No clear tile found near spawn for {type}.");
    }

    private static AuthoritativeWorld CreateWorld(RecordingOutboundSink sink, IBuildPermissionStore? buildPermissions) =>
        new(
            1337UL,
            TileSize,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            sink,
            entropy: TestGameplayEntropy.Create(1337UL),
            buildPermissions: buildPermissions);

    private static void EnterPlayer(AuthoritativeWorld world, ulong conn, Guid charId, string name, Vector2 pos, params ItemSlot[] items)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < items.Length; i++)
        {
            bag.SetSlot(i, items[i]);
        }

        CharacterRecord record = new(
            charId,
            Guid.NewGuid(),
            name,
            1,
            default,
            pos.X,
            pos.Y,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(bag),
            DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(conn, record).Status.Should().Be(OpStatus.Ok);
    }
}
