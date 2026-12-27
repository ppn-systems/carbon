// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-092 D3 on the authoritative world: the room around the player sets rest recovery and mood.</summary>
public sealed class RoomComfortTests
{
    private const ulong Connection = 71UL;

    [Fact]
    public async Task DecoratedRoom_GivesRestAndMood_UntilThePlayerLeavesOrAWallOpens()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-comfort-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            Guid accountId = Guid.NewGuid();
            (await new SqlAccountStore(new SqliteDatabase(factory)).TryCreateAsync(new AccountRecord(accountId, "comfy", "COMFY", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true)).Should().BeTrue();
            CharacterRecord record = new(
                Guid.NewGuid(), accountId, "Comfy", 1, default,
                world.DefaultSpawnWorldPosition.X, world.DefaultSpawnWorldPosition.Y,
                100f, 100f, 0, [], ManualClock.DefaultStart, NeedsRest: 50f);
            (await characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            world.TryEnterWorld(Connection, record).Status.Should().Be(OpStatus.Ok);

            int cx = (int)MathF.Floor(world.DefaultSpawnWorldPosition.X / 32f);
            int cy = (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / 32f);
            for (int i = -3; i <= 3; i++)
            {
                world.Chunks.Buildings.ForcePlaceStructure(cx + i, cy - 3, StructureKind.WoodWall);
                world.Chunks.Buildings.ForcePlaceStructure(cx + i, cy + 3, StructureKind.WoodWall);
                world.Chunks.Buildings.ForcePlaceStructure(cx - 3, cy + i, StructureKind.WoodWall);
                world.Chunks.Buildings.ForcePlaceStructure(cx + 3, cy + i, StructureKind.WoodWall);
            }

            Step(world, 12);
            float plainMood = Needs(sink).Mood;

            // 5 + 5 + 4 + 3 = 17 points: cosy (+10 % rest, +4 mood).
            StructureKind[] pieces = [StructureKind.Chandelier, StructureKind.FishTank, StructureKind.Fireplace, StructureKind.Painting];
            for (int i = 0; i < pieces.Length; i++)
            {
                world.Chunks.Buildings.ForcePlaceStructure(cx - 2 + i, cy - 2, pieces[i]);
            }

            world.TrySetResting(Connection, rest: true).Should().Be(OpStatus.Ok);
            Step(world, 12);
            PlayerNeedsSnapshot start = Needs(sink);
            start.Mood.Should().BeApproximately(plainMood + 4f, 0.01f);
            Step(world, 1800);
            float decorated = Needs(sink).Rest - start.Rest;
            decorated.Should().BeApproximately(3.3f, 0.02f, "sitting gives 3 rest per minute, 10 % more in a cosy room");

            world.Chunks.Buildings.TryDemolishStructure(cx + 3, cy).Should().BeTrue();
            Step(world, 12);
            PlayerNeedsSnapshot opened = Needs(sink);
            opened.Mood.Should().BeApproximately(plainMood, 0.01f, "an open wall ends the room");
            Step(world, 1800);
            (Needs(sink).Rest - opened.Rest).Should().BeApproximately(3f, 0.02f);

            world.Chunks.Buildings.ForcePlaceStructure(cx + 3, cy, StructureKind.WoodWall);
            Step(world, 12);
            Needs(sink).Mood.Should().BeApproximately(plainMood + 4f, 0.01f);

            // Out through an open door.
            world.Chunks.Buildings.TryDemolishStructure(cx, cy + 3).Should().BeTrue();
            world.Chunks.Buildings.ForcePlaceStructure(cx, cy + 3, StructureKind.WoodDoor);
            world.Chunks.Buildings.SetDoorState(cx, cy + 3, DoorState.Open, out _).Should().BeTrue();
            for (uint tick = 1; tick <= 90; tick++)
            {
                world.EnqueueMoveInput(Connection, tick, new Vector2(0f, 1f), sprint: false);
                world.StepFixedTick();
            }

            world.EnqueueMoveInput(Connection, 91U, Vector2.Zero, sprint: false);
            Step(world, 12);
            sink.SelfPositions[Connection].Y.Should().BeGreaterThan((cy + 4) * 32f, "the player walked out of the door");
            Needs(sink).Mood.Should().BeApproximately(plainMood, 0.01f, "leaving the room ends the bonus");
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

    private static void Step(AuthoritativeWorld world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.StepFixedTick();
        }
    }

    private static PlayerNeedsSnapshot Needs(RecordingOutboundSink sink) =>
        sink.NeedsSyncs.Last(n => n.ConnectionId == Connection).Needs;
}
