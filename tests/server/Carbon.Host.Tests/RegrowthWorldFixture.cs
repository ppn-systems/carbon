// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Maps.Props.Growth;
using Carbon.Testing;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Host.Tests;

/// <summary>
/// An <see cref="AuthoritativeWorld"/> on a throwaway SQLite store with one hero next to a prop, for the ADR-040 regrowth
/// tests: strike the prop, step the clock, read its replicated state and restart the server on the same store.
/// </summary>
internal sealed class RegrowthWorldFixture : IDisposable
{
    public const ulong Seed = 1337UL;
    public const ulong Conn = 951UL;
    public const int TickRate = 30;
    public const float TileSize = 32f;

    private readonly TestDatabase _database;
    private readonly PersistenceStores _stores;
    private readonly bool _ownsDatabase;
    private readonly PropRegrowthRules _rules;
    private readonly CharacterRecord _hero;
    private readonly Dictionary<uint, int> _baseline = [];

    private RegrowthWorldFixture(TestDatabase database, bool ownsDatabase, PersistenceStores stores, PropRegrowthRules rules, CharacterRecord hero, AuthoritativeWorld world, RecordingOutboundSink sink)
    {
        _database = database;
        _ownsDatabase = ownsDatabase;
        _stores = stores;
        _rules = rules;
        _hero = hero;
        this.World = world;
        this.Sink = sink;
    }

    public AuthoritativeWorld World { get; }

    public RecordingOutboundSink Sink { get; }

    /// <summary>Creates the world and enters a hero 40 px east of the prop (or on its tile) with <paramref name="tool"/> held.</summary>
    public static async Task<RegrowthWorldFixture> CreateAsync(
        PropRegrowthRules rules,
        int propX,
        int propY,
        ItemSlot tool,
        bool standOnTile = false,
        float stamina = 100f,
        TestDatabase? database = null)
    {
        bool ownsDatabase = database is null;
        database ??= TestDatabase.Create(DatabaseProvider.Sqlite);
        PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        IAccountStore accounts = database.Accounts;
        ICharacterStore characters = database.Characters;
        DateTimeOffset now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
        Guid accountId = Guid.NewGuid();
        _ = await accounts.TryCreateAsync(new AccountRecord(accountId, "grower", "GROWER", new PasswordVerifier(string.Empty), now, false)).ConfigureAwait(false);

        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(stores, database, rules, sink);
        await world.InitializeFromStoreAsync().ConfigureAwait(false);

        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        if (!tool.IsEmpty)
        {
            inv.SetSlot(0, in tool);
        }

        CharacterRecord hero = new(
            Guid.NewGuid(),
            accountId,
            "Grower",
            Power: 99_000UL,
            Look: default,
            PositionX: ((propX + 0.5f) * TileSize) + (standOnTile ? 0f : 40f),
            PositionY: (propY + 0.5f) * TileSize,
            CurrentHealth: 100f,
            MaxHealth: 100f,
            SelectedHotbarSlot: 0,
            InventoryBlob: InventoryBinaryCodec.Serialize(inv),
            UpdatedAtUtc: now,
            CurrentStamina: stamina,
            Flags: CharacterTraits.StarterLoadoutGranted);
        _ = await characters.TryCreateAsync(hero).ConfigureAwait(false);
        world.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        return new RegrowthWorldFixture(database, ownsDatabase, stores, rules, hero, world, sink);
    }

    /// <summary>Builds a <c>props.json</c> with short delays for tests; trees grow stump 6 s, sapling 4 s, young 20 s.</summary>
    public static PropRegrowthRules Rules(int unseenWithinTiles = 8, int deferWithinTiles = 0, float matureSaplingChance = 0.2f, float stumpSaplingChance = 0.5f, int bushSeconds = 600) =>
        PropRegrowthRules.LoadFromJson(
            $$"""
            {
              "unseenWithinTiles": {{unseenWithinTiles}},
              "blockedRetrySeconds": 2,
              "regrowSeconds": { "bush": {{bushSeconds}} },
              "trees": {
                "deferWithinTiles": {{deferWithinTiles}},
                "stump": { "seconds": 6, "durability": 30, "yield": 1, "saplingChance": {{stumpSaplingChance.ToString(System.Globalization.CultureInfo.InvariantCulture)}} },
                "sapling": { "seconds": 4, "durability": 10, "yield": 0 },
                "young": { "seconds": 20, "durabilityShare": 0.5, "yield": 2 },
                "mature": { "yield": 3, "saplingChance": {{matureSaplingChance.ToString(System.Globalization.CultureInfo.InvariantCulture)}} },
                "dig": { "bareHandDamage": 4, "axeEfficiency": 0.5 }
              }
            }
            """);

    /// <summary>Finds a destructible prop near the spawn, inside or outside the spawn clearing.</summary>
    public static (int X, int Y) FindProp(Func<MapProp, bool> match, bool outsideClearing)
    {
        ChunkWorld2D mirror = new(new ProceduralWorldGenerator(Seed), TileSize, 0.0008f);
        (int sx, int sy) = mirror.SpawnTile;
        for (int r = 0; r <= 80; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = sx + dx;
                    int y = sy + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r &&
                        SpawnClearingStage.IsInClearing((sx, sy), x, y) != outsideClearing &&
                        mirror.Props.TryGetPropAt(x, y, out MapProp prop) && prop.Destructibility.IsDestructible && match(prop))
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("the test seed has no such prop near spawn");
    }

    /// <summary>Reads the replicated state of the prop on a tile: destroyed and growth stage (mature when unchanged).</summary>
    public static (bool Destroyed, TreeGrowthStage Stage) Probe(AuthoritativeWorld world, ulong connectionId, int x, int y)
    {
        // No packet: the chunk has no recorded changes, so the prop stands as generated.
        using FetchMapChunkReply? packet = Recorded(world, connectionId, x, y);
        if (packet is null)
        {
            return (false, TreeGrowthStage.Mature);
        }

        int local = (Chunk2D.ToLocalCoord(y) * Chunk2D.Size) + Chunk2D.ToLocalCoord(x);
        int index = packet.PropIndices.Span.IndexOf((ushort)local);
        return index < 0 ? (false, TreeGrowthStage.Mature) : (packet.PropDestroyed.Span[index], (TreeGrowthStage)packet.PropGrowthStages.Span[index]);
    }

    public static bool IsDestroyed(AuthoritativeWorld world, ulong connectionId, int x, int y) => Probe(world, connectionId, x, y).Destroyed;

    /// <summary>Gets whether the chunk delta records a tree a player planted on the tile (ADR-040).</summary>
    public static bool IsPlanted(AuthoritativeWorld world, ulong connectionId, int x, int y)
    {
        using FetchMapChunkReply? packet = Recorded(world, connectionId, x, y);
        return packet is not null &&
            packet.PlantedIndices.Span.IndexOf((ushort)((Chunk2D.ToLocalCoord(y) * Chunk2D.Size) + Chunk2D.ToLocalCoord(x))) >= 0;
    }

    // The chunk as the server sends it to a hero in the world; null when nothing in it has changed.
    private static FetchMapChunkReply? Recorded(AuthoritativeWorld world, ulong connectionId, int x, int y)
    {
        world.Players.TryGetByConnection(connectionId, out _).Should().BeTrue("a chunk is served only to a hero in the world");
        _ = ChunkAsk.Try(world, connectionId, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out FetchMapChunkReply? packet);
        return packet;
    }

    public (bool Destroyed, TreeGrowthStage Stage) Probe(int x, int y) => Probe(this.World, Conn, x, y);

    public bool IsDestroyed(int x, int y) => IsDestroyed(this.World, Conn, x, y);

    /// <summary>Starts the server again on the same store and lets the hero back in.</summary>
    public async Task<AuthoritativeWorld> RestartAsync()
    {
        AuthoritativeWorld world = CreateWorld(_stores, _database, _rules, new RecordingOutboundSink());
        await world.InitializeFromStoreAsync().ConfigureAwait(false);
        world.TryEnterWorld(Conn, _hero).Status.Should().Be(OpStatus.Ok);
        return world;
    }

    /// <summary>Strikes the prop until <paramref name="done"/> holds; returns the strikes that landed.</summary>
    public int StrikeUntil(int x, int y, Func<(bool Destroyed, TreeGrowthStage Stage), bool> done)
    {
        int landed = 0;
        for (int attempt = 0; attempt < 4000 && !done(this.Probe(x, y)); attempt++)
        {
            ulong tick = this.World.CurrentTick;
            OpStatus status = this.World.TryHarvestProp(Conn, x, y).Status;
            status.Should().BeOneOf([OpStatus.Ok, OpStatus.RateLimited], $"the prop at ({x},{y}) does not resist the strike");
            if (status == OpStatus.Ok)
            {
                landed++;
                this.LastStrikeTick = tick;
            }

            this.World.StepFixedTick();
        }

        done(this.Probe(x, y)).Should().BeTrue($"the prop at ({x},{y}) reaches the expected state");
        return landed;
    }

    /// <summary>Puts the hero <paramref name="tiles"/> tiles east of the world tile.</summary>
    public static void Stand(AuthoritativeWorld world, int x, int y, int tiles)
    {
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        world.Simulation.Entities.SetTransform(
            hero!.Entity, new Transform2D(new Vector2((x + tiles + 0.5f) * TileSize, (y + 0.5f) * TileSize)));
    }

    public void Stand(int x, int y, int tiles) => Stand(this.World, x, y, tiles);

    /// <summary>Gets the world tick of the last strike that landed (the tick its drops were rolled on).</summary>
    public ulong LastStrikeTick { get; private set; }

    public void StrikeUntilGone(int x, int y) => _ = this.StrikeUntil(x, y, p => p.Destroyed);

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    /// <summary>
    /// Gets how much of an item lies on the ground now beyond what lay there at the last <see cref="ClearDrops"/>. A
    /// drop that merges into a stack already there re-sends that stack's snapshot, so each stack counts at its latest size.
    /// </summary>
    public int DroppedQuantity(uint itemId) => this.GroundQuantity(itemId) - _baseline.GetValueOrDefault(itemId);

    /// <summary>Takes the ground as it is now as the baseline of <see cref="DroppedQuantity"/>.</summary>
    public void ClearDrops()
    {
        _baseline.Clear();
        foreach ((ulong _, EntitySpawnSnapshot snapshot) in this.Sink.Spawns)
        {
            if (snapshot.Kind == EntityKind.LootDrop)
            {
                _baseline[snapshot.ArchetypeId] = this.GroundQuantity(snapshot.ArchetypeId);
            }
        }
    }

    private int GroundQuantity(uint itemId) =>
        this.Sink.Spawns
            .Where(s => s.ConnectionId == Conn && s.Snapshot.Kind == EntityKind.LootDrop && s.Snapshot.ArchetypeId == itemId)
            .GroupBy(s => s.Snapshot.NetworkId)
            .Sum(g => g.Last().Snapshot.LootCount);

    public void Dispose()
    {
        _stores.Dispose();
        if (_ownsDatabase)
        {
            _database.Dispose();
        }
    }

    private static AuthoritativeWorld CreateWorld(PersistenceStores stores, TestDatabase database, PropRegrowthRules rules, RecordingOutboundSink sink) =>
        TestWorld.Create(sink, d => d with
        {
            WorldSeed = Seed,
            TileSize = TileSize,
            TickRate = TickRate,
            ChunkDeltaStore = stores.ChunkDeltas,
            CharacterStore = database.Characters,
            WorldRows = new InMemoryWorldRowsStore(characters: database.Characters, chunks: stores.ChunkDeltas),
            Entropy = TestGameplayEntropy.Create(Seed),
            PropRegrowth = rules,
        });
}
