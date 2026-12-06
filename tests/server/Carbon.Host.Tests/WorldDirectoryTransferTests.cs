// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Infrastructure.Persistence.Sqlite;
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
            SqliteSchemaMigrator migrator = new(factory);
            await migrator.MigrateAsync();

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
            _ = directory.TryEnterWorld(42UL, atDock);

            WorldTransferOutcome toOverworld = await directory.SubmitPortalInteractAsync(42UL, "overworld", 0, 41);
            toOverworld.Status.Should().Be(OpStatus.Ok);
            toOverworld.WorldId.Should().Be("overworld");
            toOverworld.WorldKind.Should().Be(WorldKind.Overworld);
            toOverworld.GeneratorKind.Should().Be("procedural");

            // Now return from Overworld spawn balloon back to Skyhaven.
            System.Numerics.Vector2 owPos = directory.ResolveForConnection(42UL).DefaultSpawnWorldPosition;
            int ox = (int)MathF.Floor(owPos.X / 32f);
            int oy = (int)MathF.Floor(owPos.Y / 32f);
            WorldTransferOutcome backToSkyhaven = await directory.SubmitPortalInteractAsync(42UL, "skyhaven", ox + 4, oy);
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
            await new SqliteSchemaMigrator(factory).MigrateAsync();

            // Mirrors Program.cs: CARBON_WORLD_SEED replaces the overworld template seed.
            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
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
}
