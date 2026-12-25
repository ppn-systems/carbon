// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps.S2C;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class WorldDirectoryTransferTests
{
    [Fact]
    public async Task PortalInteract_TransfersPlayerBetweenSkyhavenAndOverworldAndPreservesReturnPosition()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon_world_dir_{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            SqliteSchema schema = new(factory);
            await schema.EnsureAsync();

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunkDeltas = new(factory);

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "skyuser",
                "SKYUSER",
                Bytes32.Zero,
                [1, 2, 3, 4],
                DateTimeOffset.UtcNow,
                false));

            Guid charId = Guid.NewGuid();
            CharacterRecord starter = new(
                charId,
                accountId,
                "SkyTraveler",
                1,
                new CharacterLook(1, 0, []),
                0f,
                0f,
                100f,
                100f,
                0,
                [],
                DateTimeOffset.UtcNow,
                WorldId: "skyhaven");
            _ = await characters.TryCreateAsync(starter);

            WorldTemplateCatalog catalog = WorldTemplateCatalog.LoadEmbedded();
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
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
            });

            await directory.InitializeAllFromStoreAsync();

            EnterWorldOutcome entered = directory.TryEnterWorld(42UL, starter);
            entered.Status.Should().Be(OpStatus.Ok);
            entered.WorldId.Should().Be("skyhaven");
            entered.WorldKind.Should().Be(WorldKind.TownHub);
            entered.GeneratorKind.Should().Be("skyhaven");

            // Out of range from plaza (0,0) to dock (0,41) must be rejected.
            WorldTransferOutcome tooFar = await directory.SubmitPortalInteractAsync(42UL, "overworld", 0, 41);
            tooFar.Status.Should().Be(OpStatus.OutOfRange);

            // Re-enter at dock (0, 41) to simulate walking up to the Skyhaven Airship Dock.
            CharacterRecord atDock = starter with { PositionX = 16f, PositionY = 41f * 32f };
            // A live character wins over the record offered, so the move is made between two sessions.
            _ = directory.LeaveWorld(42UL);
            await directory.FlushDirtyPersistenceAsync();
            _ = directory.TryEnterWorld(42UL, atDock);

            WorldTransferOutcome toOverworld = await directory.SubmitPortalInteractAsync(42UL, "overworld", 0, 41);
            toOverworld.Status.Should().Be(OpStatus.Ok);
            toOverworld.WorldId.Should().Be("overworld");
            toOverworld.WorldKind.Should().Be(WorldKind.Overworld);
            toOverworld.GeneratorKind.Should().Be("procedural");

            // Now return from Overworld spawn balloon back to Skyhaven.
            (int bx, int by) = OverworldBalloon.WalkTo(directory.ResolveForConnection(42UL), 42UL);
            WorldTransferOutcome backToSkyhaven = await directory.SubmitPortalInteractAsync(42UL, "skyhaven", bx, by);
            backToSkyhaven.Status.Should().Be(OpStatus.Ok);
            backToSkyhaven.WorldId.Should().Be("skyhaven");
            backToSkyhaven.WorldKind.Should().Be(WorldKind.TownHub);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task Constructor_FactoryOverridesTemplateSeed_WorldUsesFactorySeed()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon_world_seed_{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync();

            // Mirrors Program.cs: CARBON_WORLD_SEED replaces the overworld template seed.
            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
                RiftStore = new InMemoryRiftStore(),
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                WorldSeed = template.WorldId == "overworld" ? 42UL : template.WorldSeed,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                TickRate = 30,
                ChunkDeltaStore = new SqliteChunkDeltaStore(factory),
                CharacterStore = new SqliteCharacterStore(factory),
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
            });

            directory.TryGetWorld("overworld", out AuthoritativeWorld? overworld).Should().BeTrue();
            overworld!.WorldSeed.Should().Be(42UL);
            directory.TryGetWorld("skyhaven", out AuthoritativeWorld? skyhaven).Should().BeTrue();
            skyhaven!.WorldSeed.Should().Be(50501UL);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task PortalInteract_CaveEntranceAndExit_TransfersBetweenOverworldAndCaverns_AndDeathRespawnsAtSkyhaven()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon_world_cave_{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync();

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunkDeltas = new(factory);

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "caveuser",
                "CAVEUSER",
                Bytes32.Zero,
                [1, 2, 3, 4],
                DateTimeOffset.UtcNow,
                false));

            Guid charId = Guid.NewGuid();
            CharacterRecord starter = new(
                charId,
                accountId,
                "CaveExplorer",
                1,
                new CharacterLook(1, 0, []),
                0f,
                0f,
                1f,
                100f,
                0,
                [],
                DateTimeOffset.UtcNow,
                WorldId: "overworld");
            _ = await characters.TryCreateAsync(starter);

            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
                RiftStore = new InMemoryRiftStore(),
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                WorldSeed = template.WorldSeed,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                TickRate = 30,
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
            });

            await directory.InitializeAllFromStoreAsync();

            CaveEntranceSite site = default;
            CaveEntranceResolver caves = new ProceduralWorldGenerator(1337UL).Caves;
            for (int cy = -5; cy <= 5 && !site.Exists; cy++)
            {
                for (int cx = -5; cx <= 5 && !site.Exists; cx++)
                {
                    site = caves.GetCell(cx, cy);
                }
            }

            site.Exists.Should().BeTrue();

            CharacterRecord atEntrance = starter with
            {
                PositionX = (site.TileX + 0.5f) * 32f,
                PositionY = (site.TileY + 1.25f) * 32f,
            };
            _ = directory.LeaveWorld(42UL);
            await directory.FlushDirtyPersistenceAsync();
            _ = directory.TryEnterWorld(88UL, atEntrance).Status.Should().Be(OpStatus.Ok);

            WorldTransferOutcome toCaverns = await directory.SubmitPortalInteractAsync(88UL, "caverns", site.TileX, site.TileY);
            toCaverns.Status.Should().Be(OpStatus.Ok);
            toCaverns.WorldId.Should().Be("caverns");
            toCaverns.WorldKind.Should().Be(WorldKind.Dungeon);
            toCaverns.GeneratorKind.Should().Be("cavern");

            WorldTransferOutcome backToOverworld = await directory.SubmitPortalInteractAsync(88UL, "overworld", site.TileX, site.TileY);
            backToOverworld.Status.Should().Be(OpStatus.Ok);
            backToOverworld.WorldId.Should().Be("overworld");
            backToOverworld.WorldKind.Should().Be(WorldKind.Overworld);

            // Re-enter caverns, die to a summoned monster, and verify Sanctuary respawn returns to Skyhaven.
            WorldTransferOutcome reenterCaverns = await directory.SubmitPortalInteractAsync(88UL, "caverns", site.TileX, site.TileY);
            reenterCaverns.Status.Should().Be(OpStatus.Ok);

            AuthoritativeWorld cavernWorld = directory.ResolveForConnection(88UL);
            cavernWorld.WorldKind.Should().Be(WorldKind.Dungeon);
            ValueTask<WorldAdminOutcome> killTask = cavernWorld.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.KillTarget, ActorConnectionId: 88UL, TargetConnectionId: 88UL));
            for (int tick = 0; tick < 5 && !killTask.IsCompleted; tick++)
            {
                directory.StepFixedTick();
            }

            (await killTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            cavernWorld.IsPlayerDead(88UL).Should().BeTrue("admin kill in cavern must kill the player");

            ValueTask<WorldMutationOutcome> respawnTask = directory.SubmitRespawnAsync(88UL, RespawnMode.Sanctuary);
            for (int tick = 0; tick < 5 && !respawnTask.IsCompleted; tick++)
            {
                directory.StepFixedTick();
            }

            (await respawnTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            AuthoritativeWorld afterRespawn = directory.ResolveForConnection(88UL);
            afterRespawn.WorldId.Should().Be("skyhaven");
            afterRespawn.WorldKind.Should().Be(WorldKind.TownHub);
            afterRespawn.IsPlayerDead(88UL).Should().BeFalse();

            // Descending from Skyhaven dock returns to Overworld (not back into the dungeon).
            await directory.FlushDirtyPersistenceAsync();
            CharacterRecord? revived = await characters.FindByIdAsync(charId);
            revived.Should().NotBeNull();
            revived!.WorldId.Should().Be("skyhaven");
            revived.ReturnWorldId.Should().Be("overworld");
            revived.HasReturnPosition.Should().BeTrue();

            _ = directory.LeaveWorld(88UL);
            await directory.FlushDirtyPersistenceAsync();
            _ = directory.TryEnterWorld(88UL, revived with { PositionX = 16f, PositionY = 41f * 32f });
            WorldTransferOutcome descend = await directory.SubmitPortalInteractAsync(88UL, "overworld", 0, 41);
            descend.Status.Should().Be(OpStatus.Ok);
            descend.WorldId.Should().Be("overworld");

            // /locate Cavern & /locate CaveEntrance on Overworld, direct /zone caverns landing on walkable CaveExit pad, and /locate CaveExit underground.
            WorldAdminOutcome locateCavern = await directory.ResolveForConnection(88UL).SubmitAdminActionAsync(
                new Carbon.Abstractions.World.Admin.WorldAdminRequest(Carbon.Abstractions.World.Admin.WorldAdminActionKind.LocatePoi, 88UL, StringArg0: "Cavern"));
            locateCavern.Status.Should().Be(OpStatus.Ok);
            locateCavern.Arg0.Should().Be("CaveEntrance");

            WorldTransferOutcome zoneCaverns = await directory.SubmitAdminWorldTransferAsync(88UL, "caverns");
            zoneCaverns.Status.Should().Be(OpStatus.Ok);
            int landedTx = (int)MathF.Floor(zoneCaverns.PositionX / zoneCaverns.TileSize);
            int landedTy = (int)MathF.Floor(zoneCaverns.PositionY / zoneCaverns.TileSize);
            directory.ResolveForConnection(88UL).Generator.SampleTile(landedTx, landedTy).IsSolid.Should().BeFalse("direct /zone caverns must land on a walkable CaveExit pad");

            WorldAdminOutcome locateExit = await directory.ResolveForConnection(88UL).SubmitAdminActionAsync(
                new Carbon.Abstractions.World.Admin.WorldAdminRequest(Carbon.Abstractions.World.Admin.WorldAdminActionKind.LocatePoi, 88UL, StringArg0: "CaveExit"));
            locateExit.Status.Should().Be(OpStatus.Ok);
            locateExit.Arg0.Should().Be("CaveExit");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task LocateAndTeleportToCaveEntrance_ImmediatelyServesChunkDeltaWithCavePortalStructures()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon_world_cave_tp_{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync();

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunkDeltas = new(factory);

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "tpuser",
                "TPUSER",
                Bytes32.Zero,
                [1, 2, 3, 4],
                DateTimeOffset.UtcNow,
                false));

            Guid charId = Guid.NewGuid();
            CharacterRecord starter = new(
                charId,
                accountId,
                "CaveTeleport",
                1,
                new CharacterLook(1, 0, []),
                0f,
                0f,
                100f,
                100f,
                0,
                [],
                DateTimeOffset.UtcNow,
                WorldId: "overworld");
            _ = await characters.TryCreateAsync(starter);

            WorldTemplateCatalog catalog = WorldTemplateCatalog.LoadEmbedded();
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
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
            });

            await directory.InitializeAllFromStoreAsync();
            directory.TryEnterWorld(99UL, starter).Status.Should().Be(OpStatus.Ok);

            AuthoritativeWorld overworld = directory.ResolveForConnection(99UL);
            WorldAdminOutcome locate = await overworld.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.LocatePoi, 99UL, StringArg0: "Cavern"));
            locate.Status.Should().Be(OpStatus.Ok);
            int targetX = int.Parse(locate.Arg1, System.Globalization.CultureInfo.InvariantCulture);
            int targetY = int.Parse(locate.Arg2, System.Globalization.CultureInfo.InvariantCulture);

            ValueTask<WorldAdminOutcome> tpTask = overworld.SubmitAdminActionAsync(
                new WorldAdminRequest(
                    WorldAdminActionKind.TeleportToCoords,
                    ActorConnectionId: 99UL,
                    TargetConnectionId: 99UL,
                    FloatArg0: targetX,
                    FloatArg1: targetY + 1));
            for (int tick = 0; tick < 3 && !tpTask.IsCompleted; tick++)
            {
                directory.StepFixedTick();
            }

            (await tpTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

            int cx = Chunk2D.ToChunkCoord(targetX);
            int cy = Chunk2D.ToChunkCoord(targetY);
            using MapChunkDelta packet = new();
            overworld.TryPopulateChunkDeltaPacket(99UL, cx, cy, knownRevision: 0U, packet).Should().BeTrue();
            packet.StructureTypes.ToArray().Should().Contain((byte)StructureKind.CaveEntrance);
            packet.StructureTypes.ToArray().Should().NotContain((byte)StructureKind.StoneFloor);

            // RefreshPlayerVisibility resets AoI tracking so nearby actors re-emit EntitySpawn on next tick.
            directory.RefreshPlayerVisibility(99UL);
            directory.StepFixedTick();
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
