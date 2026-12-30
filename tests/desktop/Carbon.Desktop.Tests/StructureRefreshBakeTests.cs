// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Abstractions.World.Sinks;
using Carbon.Desktop.Networking.Core;
using Carbon.Simulation.Clock;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Networking.Session;
using Carbon.Host.Networking;
using Carbon.Host.Configuration;
using Carbon.Host.Configuration.Reload;
using Carbon.Host.Configuration.Snapshots;
using Carbon.Host.Launch;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Host.Security;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using Xunit;
using Carbon.Host.Tests;

namespace Carbon.Desktop.Tests;

/// <summary>A structure push, the chunk request it causes and the answer, over a real server.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class StructureRefreshBakeTests
{
    [Fact]
    public async Task StructurePush_ThenItsAnswer_BakesOnlyTheChunksTheChangedTilesReach()
    {
        string root = Path.Combine(Path.GetTempPath(), $"carbon-refresh-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(root);
        try
        {
            using SqliteConnectionFactory database = new($"Data Source={Path.Combine(root, "world.db")}");
            await new DatabaseSchema(database).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(database));
            using TestAccounts auth = new(new SqlAccountStore(new SqliteDatabase(database)), characters, new Pbkdf2PasswordHasher());
            SessionTransportRegistry registry = new();
            WorldSinks sink = global::Carbon.Host.Composition.WireStep.CreateSinks(new StreamSender(registry, NullLogger<StreamSender>.Instance), NullLogger.Instance);
            ushort tcpPort = FreeTcpPort();
            HostRuntimeOptions file = new();
            ListenerSettings listeners = new() { WebSocketPort = 0, TcpPort = tcpPort, UdpPort = FreeUdpPort() };
            WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(sink, d => d with
            {
                WorldSeed = file.WorldSeed,
                TickRate = FixedTickClock.WorldTickRate,
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(database)),
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(database))),
            });
            AuthoritativeWorld world = worlds.DefaultWorld;
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            NetworkApplication app = new TestHostNetwork(listeners, auth.Services, worlds, registry) { Config = GameConfigStore.Load(Carbon.Economy.GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!) }.Build();
            await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
            MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort }, new PathOptions { ConfigCacheDirectory = Path.Combine(root, "cache") });
            try
            {
                (await client.RegisterAsync("127.0.0.1", tcpPort, "baker", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
                (await client.CreateCharacterAsync("baker", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true)).Succeeded.Should().BeTrue();
                Guid hero = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
                (await client.EnterWorldAsync(hero).ConfigureAwait(true)).Succeeded.Should().BeTrue();

                List<(int, int)> maps = [];
                List<(int, int)> meshes = [];
                List<(int, int)> tiles = [];
                List<(int, int)> whole = [];
                void Frame()
                {
                    client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
                    world.StepFixedTick();
                    client.ChunkChanges.DrainChangedChunks(maps, meshes, tiles);
                    client.ChunkChanges.DrainDirtyChunks(whole);
                }

                // Lets the chunks around the hero arrive: forty frames in a row without a new one.
                int quiet = 0;
                await Eventually.UntilAsync(
                    () => quiet >= 40,
                    "the chunks around the hero stop arriving",
                    () =>
                    {
                        int before = whole.Count;
                        Frame();
                        quiet = whole.Count == before && before > 0 ? quiet + 1 : 0;
                    }).ConfigureAwait(true);

                Vector2 hereAt = client.LocalPlayerInterpolatedPosition;
                int cx = Chunk2D.ToChunkCoord((int)MathF.Floor(hereAt.X / 32f));
                int cy = Chunk2D.ToChunkCoord((int)MathF.Floor(hereAt.Y / 32f));
                int toldX = (cx * Chunk2D.Size) + 16;
                int toldY = (cy * Chunk2D.Size) + 16;
                int silentX = (cx * Chunk2D.Size) + Chunk2D.Size - 1;
                world.Chunks.Buildings.TryGetStructure(toldX, toldY, out _).Should().BeFalse();
                world.Chunks.Buildings.TryGetStructure(silentX, toldY, out _).Should().BeFalse();
                meshes.Clear();
                tiles.Clear();
                whole.Clear();

                world.Chunks.Buildings.ForcePlaceStructure(toldX, toldY, StructureKind.WoodWall);
                world.Chunks.Buildings.ForcePlaceStructure(silentX, toldY, StructureKind.WoodWall); // on the border, never pushed
                client.ReplicatedWorld.Post(WorldInboxEvent.ForStructureChanged(toldX, toldY, (byte)StructureKind.WoodWall, 0));

                Frame(); // applies the push and asks
                meshes.Should().Equal((cx, cy));
                tiles.Should().Equal((cx, cy));
                meshes.Clear();
                tiles.Clear();

                _ = await Eventually.HoldsAsync(() => client.ChunkWorld!.Buildings.TryGetStructure(silentX, toldY, out _), Frame).ConfigureAwait(true);

                client.ChunkWorld!.Buildings.TryGetStructure(silentX, toldY, out _).Should().BeTrue("the answer arrived");
                meshes.Should().BeEquivalentTo([(cx, cy), (cx + 1, cy)]);
                whole.Should().BeEmpty("no chunk is baked together with all its neighbours");

                // A refused blow answers with what already stands: no chunk is asked for again.
                world.Chunks.Buildings.ForcePlaceStructure(silentX - 1, toldY + 2, StructureKind.WoodWall);
                client.ReplicatedWorld.Post(WorldInboxEvent.ForStructureChanged(toldX, toldY, (byte)StructureKind.WoodWall, 0));
                int later = 0;
                await Eventually.UntilAsync(
                    () => later >= 60,
                    "sixty frames pass, time enough for an answer that was asked for",
                    () =>
                    {
                        Frame();
                        later++;
                    }).ConfigureAwait(true);

                client.ChunkWorld!.Buildings.TryGetStructure(silentX - 1, toldY + 2, out _).Should().BeFalse();

                // A wall site on the border, seen and then cancelled: a door across the border turns with it.
                foreach (ConstructionStage stage in new[] { ConstructionStage.Blueprint, ConstructionStage.Complete })
                {
                    meshes.Clear();
                    client.ReplicatedWorld.Post(WorldInboxEvent.ForConstructionMarker(new ConstructionMarker(
                        silentX, toldY + 4, 1, 1, StructureKind.WoodWall, StructureRotation.North, stage, 0f, false)));
                    Frame();
                    meshes.Should().BeEquivalentTo([(cx, cy), (cx + 1, cy)]);
                }
            }
            finally
            {
                await client.DisposeAsync().ConfigureAwait(true);
                await app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
                await app.DisposeAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}
