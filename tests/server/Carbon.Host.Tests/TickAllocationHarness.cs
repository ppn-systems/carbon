// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Maps.Weather;
using Carbon.Testing;
using Microsoft.Extensions.Logging;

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

    private readonly CarbonDatabase _db;
    private readonly ulong[] _connections;
    private uint _clientTick;

    private TickAllocationHarness(CarbonDatabase db, WorldDirectory directory, TimeProvider time, CharacterStore characters, ulong[] connections)
    {
        this.Time = time;
        _db = db;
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
    public CharacterStore Characters { get; }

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
    /// <param name="underworld">Whether the world is the underworld rather than the surface.</param>
    public static TickAllocationHarness Create(int players, WorldSinks? sink = null, WorldDebugOverrides? overrides = null, GameEconomy? economy = null, byte[]? inventoryBlob = null, ILogger? logger = null, Func<int, Vector2>? offset = null, WeatherRules? weather = null, TimeProvider? time = null, CreatureContent? creatures = null, bool underworld = false)
    {
        CarbonDatabase db = CarbonDatabase.CreateInMemory();
        CharacterStore characters = db.Characters;
        AccountStore accounts = db.Accounts;
        AuthoritativeWorld? built = null;
        TimeProvider clock = time ?? new TickClock(DefaultClockStart, 30, () => built?.CurrentTick ?? 0UL, DefaultClockTicks);
        WorldDirectory directory = TestWorld.CreateDirectoryOfOne(sink ?? new TestSinks().ToWorldSinks(), d => (d with
        {
            ChunkDeltaStore = db.ChunkDeltas,
            CharacterStore = characters,
            WorldRows = db.WorldRows,
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(1337UL),
            Logger = logger ?? d.Logger,
            Weather = weather,
            Time = clock,
            Creatures = creatures ?? d.Creatures,
            GeneratorKind = underworld ? "underworld" : d.GeneratorKind,
            WorldKind = underworld ? WorldKind.Dungeon : d.WorldKind,
        }).WithBounties(db.Bounties));
        AuthoritativeWorld world = directory.DefaultWorld;
        built = world;
        world.InitializeFromStoreAsync().GetAwaiter().GetResult();
        if (overrides is not null)
        {
            _ = world.ApplyDebugOverrides(overrides);
        }

        TickAllocationHarness harness = new(db, directory, clock, characters, new ulong[players]);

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

    /// <summary>Feeds every player a move input that walks them on in a heading of their own, into new ground, then ticks.</summary>
    public void StepOnward()
    {
        _clientTick++;
        for (int i = 0; i < _connections.Length; i++)
        {
            this.World.EnqueueMoveInput(_connections[i], _clientTick, new Vector2(MathF.Cos(i), MathF.Sin(i)), sprint: false);
        }

        this.World.StepFixedTick();
    }

    /// <summary>
    /// Runs <paramref name="ticks"/> ticks twice through the shared probe (warm the world up first) and returns the first
    /// window; <see cref="AllocationResult.BytesPerIteration"/> is the bytes per tick.
    /// </summary>
    public AllocationResult Measure(int ticks) => AllocationProbe.Measure(ticks, warmupIterations: 0, i => this.Step());

    public void Dispose() => _db.Dispose();
}
