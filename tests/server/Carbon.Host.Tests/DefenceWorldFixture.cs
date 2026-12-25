// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Defence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Creatures.Components;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>A real world on a throwaway SQLite store with players, their war horns and their bases, for ADR-096.</summary>
internal sealed class DefenceWorldFixture : IDisposable
{
    public const ulong Conn = 961UL;
    public const int TickRate = 30;
    public const float TileSize = 32f;
    public const ulong Seed = 1337UL;

    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    private readonly IWorldOutboundSink? _quietSink;
    private readonly TestDatabase _database;
    private readonly PersistenceStores _stores;
    private readonly bool _ownsDatabase;
    private readonly Dictionary<ulong, CharacterRecord> _records = [];

    private DefenceWorldFixture(TestDatabase database, bool ownsDatabase, PersistenceStores stores, GameEconomy economy, WorldKind kind, IWorldOutboundSink? sink)
    {
        _database = database;
        _ownsDatabase = ownsDatabase;
        _stores = stores;
        this.Economy = economy;
        _quietSink = sink;
        this.World = this.CreateWorld(kind);
    }

    public AuthoritativeWorld World { get; private set; }

    public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Sink { get; private set; } = new();

    public GameEconomy Economy { get; }

    /// <summary>Gets the clock the farm plots grow by.</summary>
    public FarmClock Clock { get; } = new();

    public int SpawnX => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / TileSize);

    public int SpawnY => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / TileSize);

    /// <summary>Gets the guard post tile of the first player's base.</summary>
    public (int X, int Y) Post => (this.SpawnX + 2, this.SpawnY);

    public uint Horn => this.Economy.Items.ResolveId("war_horn");

    public DefenceBattle Battle => this.World.Defence.Battles.Single();

    public static async Task<DefenceWorldFixture> CreateAsync(WorldKind kind = WorldKind.Overworld, IWorldOutboundSink? sink = null, TestDatabase? database = null)
    {
        bool ownsDatabase = database is null;
        database ??= TestDatabase.Create(DatabaseProvider.Sqlite);
        PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        DefenceWorldFixture fixture = new(database, ownsDatabase, stores, GameEconomy.LoadFromDirectory(s_configDir), kind, sink);
        await fixture.World.InitializeFromStoreAsync().ConfigureAwait(false);
        return fixture;
    }

    /// <summary>Enters a character holding <paramref name="horns"/> war horns in the first hotbar slot.</summary>
    public async Task<Guid> EnterAsync(ulong connectionId, Vector2? position = null, int horns = 3, ulong power = 100UL)
    {
        Guid accountId = Guid.NewGuid();
        IAccountStore accounts = _database.Accounts;
        _ = await accounts.TryCreateAsync(new AccountRecord(accountId, $"d{connectionId}", $"D{connectionId}", new PasswordVerifier(string.Empty), DateTimeOffset.UtcNow, false)).ConfigureAwait(false);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (horns > 0)
        {
            bag.SetSlot(0, new ItemSlot(this.Horn, horns));
        }

        Vector2 at = position ?? this.World.DefaultSpawnWorldPosition;
        CharacterRecord hero = new(
            Guid.NewGuid(),
            accountId,
            $"Keeper{connectionId}",
            Power: power,
            Look: default,
            PositionX: at.X,
            PositionY: at.Y,
            CurrentHealth: 100_000f,
            MaxHealth: 100_000f,
            SelectedHotbarSlot: 0,
            InventoryBlob: InventoryBinaryCodec.Serialize(bag),
            UpdatedAtUtc: DateTimeOffset.UtcNow,
            Flags: CharacterTraits.StarterLoadoutGranted);
        (await _database.Characters.TryCreateAsync(hero).ConfigureAwait(false)).Should().BeTrue();
        _records[connectionId] = hero;
        this.World.TryEnterWorld(connectionId, hero).Status.Should().Be(OpStatus.Ok);
        this.Step(2);
        return hero.Id;
    }

    /// <summary>Enters a saved character again, after a restart.</summary>
    public void Reenter(ulong connectionId, InventoryContainer bag)
    {
        CharacterRecord hero = _records[connectionId] with { InventoryBlob = InventoryBinaryCodec.Serialize(bag) };
        this.World.TryEnterWorld(connectionId, hero).Status.Should().Be(OpStatus.Ok);
    }

    public void Place(Guid owner, int x, int y, StructureKind type, StructureRotation rotation = StructureRotation.North) =>
        this.World.PlaceOwnedStructure(owner, x, y, type, rotation).Should().Be(BuildOutcomeCode.Ok, $"{type} fits at ({x},{y})");

    /// <summary>Enters the first player with a guard post beside them.</summary>
    public async Task<Guid> EnterWithPostAsync(int horns = 3)
    {
        Guid owner = await this.EnterAsync(Conn, horns: horns).ConfigureAwait(false);
        this.Place(owner, this.Post.X, this.Post.Y, StructureKind.GuardPost);
        return owner;
    }

    /// <summary>Enters a guest who stands out of the monsters' sight and keeps the battle defended.</summary>
    public async Task EnterDistantGuardAsync(Guid owner)
    {
        Vector2 at = this.World.DefaultSpawnWorldPosition - new Vector2(36f * TileSize, 0f);
        Guid guard = await this.EnterAsync(Conn + 1, at, horns: 0).ConfigureAwait(false);
        this.World.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner), StructureOwners.OwnerIdOf(guard))]);
    }

    /// <summary>Makes <paramref name="guest"/> a building guest of <paramref name="owner"/> (one way).</summary>
    public void Grant(Guid owner, Guid guest) =>
        this.World.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner), StructureOwners.OwnerIdOf(guest))]);

    public Vector2 At(int x, int y) => new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

    /// <summary>Keeps every battle monster on a tile for <paramref name="seconds"/>.</summary>
    public void HoldMonstersAt(int x, int y, int seconds)
    {
        Vector2 at = new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);
        for (int tick = 0; tick < seconds * TickRate; tick++)
        {
            foreach (Carbon.Simulation.ECS.Entity monster in this.Battle.Monsters)
            {
                this.World.Simulation.Entities.GetTransform(monster).Position = at;
            }

            this.Step(1);
        }
    }

    /// <summary>Uses the war horn in the hotbar and runs the tick that resolves it.</summary>
    public void Blow(ulong connectionId = Conn)
    {
        this.Step(TickRate); // The action lock of an earlier use has run out.
        this.World.EnqueueAttackInput(connectionId, 0UL, this.World.DefaultSpawnWorldPosition, 0);
        this.Step(1);
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    /// <summary>Kills each wave as it appears until the battle ends.</summary>
    public void Win(ulong connectionId = Conn)
    {
        for (int second = 0; second < 60 && this.World.Defence.Battles.Count > 0; second++)
        {
            this.World.SlayBattleMonsters(connectionId);
            this.Step(TickRate);
        }

        this.World.Defence.Battles.Should().BeEmpty("five slain waves end the battle");
    }

    public Vector2[] MonsterPositions() =>
        [.. this.Battle.Monsters.Select(m => this.World.Simulation.Entities.GetTransform(m).Position)];

    public MonsterRank[] MonsterRanks() =>
        [.. this.Battle.Monsters.Select(m => this.World.Simulation.Entities.GetComponent<MonsterComponent>(m).Rank)];

    public StructureTile Structure(int x, int y)
    {
        this.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile).Should().BeTrue($"a structure stands at ({x},{y})");
        return tile;
    }

    public StructureRecord Record(int x, int y)
    {
        this.World.Chunks.Construction.TryGetRecord(x, y, out StructureRecord record).Should().BeTrue($"({x},{y}) has an owner");
        return record;
    }

    public void SetFurnace(int x, int y, in FurnaceState state)
    {
        this.Delta(x, y).SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in state);
        this.World.Furnaces.RebuildLocked();
    }

    public FurnaceState Furnace(int x, int y)
    {
        _ = this.Delta(x, y).TryGetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out FurnaceState state);
        return state;
    }

    /// <summary>Finds a world position beside the nearest village or shrine.</summary>
    public Vector2 FindSpotNearVillage()
    {
        PointOfInterestResolver landmarks = this.World.Chunks.Generator.Landmarks!;
        for (int radius = 0; radius < 4_000; radius += 8)
        {
            for (int step = -radius; step <= radius; step += 8)
            {
                foreach ((int x, int y) in ((int, int)[])[(this.SpawnX + step, this.SpawnY - radius), (this.SpawnX + step, this.SpawnY + radius), (this.SpawnX - radius, this.SpawnY + step), (this.SpawnX + radius, this.SpawnY + step)])
                {
                    if (landmarks.IsNearAny(x, y, 0))
                    {
                        return new Vector2((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);
                    }
                }
            }
        }

        throw new InvalidOperationException("the test seed has no village within reach");
    }

    private ChunkDelta Delta(int x, int y)
    {
        this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        return delta!;
    }

    /// <summary>Steps <paramref name="seconds"/> while the guard post is rebuilt each second, so only the clock matters.</summary>
    public void StepKeepingThePost(int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            this.World.Chunks.Buildings.ForcePlaceStructure(this.Post.X, this.Post.Y, StructureKind.GuardPost);
            this.Step(TickRate);
        }
    }

    /// <summary>Finds the <paramref name="index"/>-th tile near spawn where a guard post fits beside it, ten tiles apart.</summary>
    public (int X, int Y) FindOpenSpot(int index)
    {
        List<(int X, int Y)> found = [];
        for (int row = 0; row < 12 && found.Count <= index; row++)
        {
            for (int column = -4; column <= 4 && found.Count <= index; column++)
            {
                int x = this.SpawnX + (column * 10);
                int y = this.SpawnY + (row * 10);
                if (this.World.PlaceOwnedStructure(Guid.Empty, x + 2, y, StructureKind.WoodFloor, StructureRotation.North) == BuildOutcomeCode.Ok &&
                    !this.World.Chunks.TryGetPropAt(x, y, out _) && !this.World.Chunks.TryGetPropAt(x + 2, y, out _))
                {
                    found.Add((x, y));
                }
            }
        }

        return found[index];
    }

    public void Break(int x, int y) => _ = this.World.Building.DamageStructureFromMonster(x, y, 1_000_000f);

    public int Count(uint itemId, ulong connectionId = Conn)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        this.World.TryGetInventorySnapshot(connectionId, slots).Should().BeTrue();
        return slots.Where(s => s.Slot.ItemId == itemId).Sum(s => s.Slot.Quantity);
    }

    /// <summary>Gets the statuses of one phase sent to a connection.</summary>
    public DefenceSnapshot[] Statuses(DefencePhase phase, ulong connectionId = Conn) =>
        [.. this.Sink.DefenceStatuses.Where(s => s.ConnectionId == connectionId && s.Status.Phase == phase).Select(s => s.Status)];

    /// <summary>Gets the distinct ground drops ever shown to a connection.</summary>
    public int Drops(ulong connectionId = Conn) =>
        this.Sink.Spawns.Where(s => s.ConnectionId == connectionId && s.Snapshot.Kind == EntityKind.LootDrop)
            .Select(s => s.Snapshot.NetworkId).Distinct().Count();

    /// <summary>Stops the world and starts the next one in the order of the host: the build rights, then the stored state.</summary>
    public async Task RestartAsync((ulong OwnerId, ulong GuestId)[]? grants = null)
    {
        await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        this.Sink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink();
        this.World = this.CreateWorld(WorldKind.Overworld);
        this.World.LoadBuildPermissions(grants ?? []);
        await this.World.InitializeFromStoreAsync().ConfigureAwait(false);
    }

    public void Dispose()
    {
        _stores.Dispose();
        if (_ownsDatabase)
        {
            _database.Dispose();
        }
    }

    private AuthoritativeWorld CreateWorld(WorldKind kind) => new(new AuthoritativeWorldDependencies
    {
        WorldSeed = Seed,
        TileSize = TileSize,
        Frequency = 0.0008f,
        TickRate = TickRate,
        WorldKind = kind,
        ChunkDeltaStore = _stores.ChunkDeltas,
        CharacterStore = _database.Characters,
        OutboundSink = _quietSink ?? this.Sink,
        Economy = this.Economy,
        Entropy = TestGameplayEntropy.Create(Seed),
        Time = this.Clock,
        Creatures = TestCreatures.WithoutWanderers(),
        FarmPlots = _stores.FarmPlots,
        Farming = FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(s_configDir, "farming.json"))),
        FarmingOdds = FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(s_configDir, "farming_odds.json"))),
    });

    public sealed class FarmClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => this.Now;
    }
}
