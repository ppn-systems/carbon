// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.World;
using Carbon.Creatures;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Maps.Weather;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Host.Tests;

/// <summary>
/// Steps a real <see cref="AuthoritativeWorld"/> (players + the monsters that populate around them) with a no-op
/// outbound sink and measures what one fixed tick costs: managed bytes allocated on the tick thread and wall time.
/// Used by the steady-state allocation guard and as a before/after harness for perf work (audit round 2, PERF-*).
/// </summary>
internal sealed class TickAllocationHarness : IDisposable
{
    /// <summary>
    /// Ticks the default clock runs before the world starts looking for the next boss's spot: 13:48 UTC, 120 s ahead of
    /// the warning at 13:50 (world_boss.json), at 30 ticks a second.
    /// </summary>
    internal const ulong DefaultClockTicks = 78 * 60 * 30;

    /// <summary>What the default clock reads at tick 0: a day without a festival, between two boss turns.</summary>
    internal static readonly DateTimeOffset DefaultClockStart = new(2026, 11, 3, 12, 30, 0, TimeSpan.Zero);

    private readonly string _dbPath;
    private readonly SqliteConnectionFactory _factory;
    private readonly ulong[] _connections;
    private uint _clientTick;

    private TickAllocationHarness(string dbPath, SqliteConnectionFactory factory, WorldDirectory directory, TimeProvider time, SqlCharacterStore characters, ulong[] connections)
    {
        this.Time = time;
        _dbPath = dbPath;
        _factory = factory;
        this.Directory = directory;
        this.World = directory.DefaultWorld;
        this.Characters = characters;
        _connections = connections;
    }

    public AuthoritativeWorld World { get; }

    /// <summary>Gets the directory of this one world, as the host has it.</summary>
    public WorldDirectory Directory { get; }

    /// <summary>Gets the wall clock the world reads.</summary>
    public TimeProvider Time { get; }

    /// <summary>Gets the character store the world saves to.</summary>
    public SqlCharacterStore Characters { get; }

    /// <summary>Gets the connection ids of the entered characters, in entry order.</summary>
    public IReadOnlyList<ulong> Connections => _connections;

    /// <summary>Gets the ids of the entered characters, in entry order.</summary>
    public List<Guid> CharacterIds { get; } = [];

    /// <summary>Creates a world on a temporary SQLite file and enters <paramref name="players"/> characters near spawn.</summary>
    /// <param name="players">Characters to enter near spawn.</param>
    /// <param name="sink">Outbound sink to observe; a no-op sink when <see langword="null"/>.</param>
    /// <param name="overrides">Developer overrides applied before anyone enters (for example status effects on entry).</param>
    /// <param name="economy">Economy (loot tables, items) the world runs with; none when <see langword="null"/>.</param>
    /// <param name="inventoryBlob">Serialized bag every character enters with; an empty bag when <see langword="null"/>.</param>
    /// <param name="logger">Logger the world writes to; none when <see langword="null"/>.</param>
    /// <param name="weather">Weather rules; the weather never changes by itself when <see langword="null"/>.</param>
    /// <param name="time">World clock; a <see cref="TickClock"/> from <see cref="DefaultClockStart"/> for <see cref="DefaultClockTicks"/> ticks when <see langword="null"/>.</param>
    /// <param name="offset">World offset from spawn for player <c>i</c>; the tight grid when <see langword="null"/>.</param>
    /// <param name="creatures">Creature content; the shipped content when <see langword="null"/>.</param>
    public static TickAllocationHarness Create(int players, WorldSinks? sink = null, WorldDebugOverrides? overrides = null, GameEconomy? economy = null, byte[]? inventoryBlob = null, ILogger? logger = null, Func<int, Vector2>? offset = null, WeatherRules? weather = null, TimeProvider? time = null, CreatureContent? creatures = null)
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-tick-alloc-{Guid.NewGuid():N}.db");
        SqliteConnectionFactory factory = new($"Data Source={dbPath}");
        new DatabaseSchema(factory).EnsureAsync().GetAwaiter().GetResult();
        SqlCharacterStore characters = new(new SqliteDatabase(factory));
        SqlAccountStore accounts = new(new SqliteDatabase(factory));
        AuthoritativeWorld? built = null;
        TimeProvider clock = time ?? new TickClock(DefaultClockStart, 30, () => built?.CurrentTick ?? 0UL, DefaultClockTicks);
        WorldDirectory directory = TestWorld.CreateDirectoryOfOne(sink ?? new TestSinks().ToWorldSinks(), d => (d with
        {
            ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
            CharacterStore = characters,
            WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(1337UL),
            Logger = logger ?? d.Logger,
            Weather = weather,
            Time = clock,
            Creatures = creatures ?? d.Creatures,
        }).WithBounties(new SqlBountyStore(new SqliteDatabase(factory))));
        AuthoritativeWorld world = directory.DefaultWorld;
        built = world;
        world.InitializeFromStoreAsync().GetAwaiter().GetResult();
        if (overrides is not null)
        {
            _ = world.ApplyDebugOverrides(overrides);
        }

        TickAllocationHarness harness = new(dbPath, factory, directory, clock, characters, new ulong[players]);

        ulong[] connections = harness._connections;
        DateTimeOffset createdAt = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        for (int i = 0; i < players; i++)
        {
            // By default a 4-wide grid two tiles apart, so every player sees the others and the same monsters.
            Vector2 position = world.DefaultSpawnWorldPosition + (offset?.Invoke(i) ?? (new Vector2(i % 4, i / 4) * 64f));
            Guid accountId = Guid.NewGuid();
            CharacterRecord hero = new(Guid.NewGuid(), accountId, $"Bench{i}", 1, default, position.X, position.Y, 100f, 100f, 0, inventoryBlob ?? [], createdAt);
            _ = accounts.TryCreateAsync(new AccountRecord(accountId, $"bench{i}", $"BENCH{i}", new PasswordVerifier(string.Empty), createdAt, false)).GetAwaiter().GetResult();
            _ = characters.TryCreateAsync(hero).GetAwaiter().GetResult();
            harness.CharacterIds.Add(hero.Id);
            connections[i] = 1_000UL + (ulong)i;
            OpStatus status = directory.TryEnterWorld(connections[i], hero).Status;
            if (status != OpStatus.Ok)
            {
                throw new InvalidOperationException($"player {i} could not enter the world: {status}");
            }
        }

        world.BountyBook.Loader.WaitForPendingAsync().GetAwaiter().GetResult();

        return harness;
    }

    /// <summary>Feeds every player a move input that walks a small circle (they stay inside loaded chunks), then ticks.</summary>
    public void Step()
    {
        _clientTick++;
        uint phase = _clientTick % 120U;
        float sign = phase < 60U ? 1f : -1f;
        uint stepInLeg = phase < 60U ? phase : 119U - phase;
        float angle = stepInLeg * 0.05f;
        for (int i = 0; i < _connections.Length; i++)
        {
            Vector2 direction = new Vector2(MathF.Cos(angle + i), MathF.Sin(angle + i)) * sign;
            this.World.EnqueueMoveInput(_connections[i], _clientTick, direction, sprint: false);
        }

        this.World.StepFixedTick();
    }

    /// <summary>
    /// Runs <paramref name="ticks"/> ticks twice through the shared probe (warm the world up first) and returns the first
    /// window; <see cref="AllocationResult.BytesPerIteration"/> is the bytes per tick.
    /// </summary>
    public AllocationResult Measure(int ticks) => AllocationProbe.Measure(ticks, warmupIterations: 0, i => this.Step());

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }
}
