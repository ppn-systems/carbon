// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Creatures.Components;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

/// <summary>
/// Spawns wandering monsters by a budget around each <see cref="SpawnAnchorComponent"/> entity (ADR-118). Every
/// <see cref="SpawningConfig.ScanIntervalTicks"/> it lets monsters leave, counts those around each player and fills what
/// is missing, faster the emptier the area, outside what any player sees and outside light. Randomness is a keyed PRF of
/// the server's secret roll key (ADR-026), so the same key and history give the same spawns while a client that knows the
/// world seed cannot predict them. Night (from <see cref="TimeOfDayHours"/>, an input set by the host) raises stats,
/// budget and elite chance. Runs in <see cref="SimulationPhase.PostUpdate"/>.
/// </summary>
public sealed partial class MonsterSpawnerSystem : ISimulationSystem
{
    private readonly MonsterCatalog _catalog;
    private readonly SpawningConfig _config;
    private readonly MonsterScaling _scaling;
    private readonly ISpawnSurface _surface;
    private readonly Vector2 _worldOrigin;
    private readonly IGameplayEntropy _entropy;
    private readonly SpawnTableData?[] _tables = new SpawnTableData?[byte.MaxValue + 1];
    private readonly SpawnTableData?[] _waterTables = new SpawnTableData?[(int)WaterDepthTier.Abyss + 1];
    private readonly Dictionary<Entity, PlayerSpawnState> _players = new(64);
    private readonly AnchorIndex _index = new();
    private readonly List<DepartedDebt> _departed = new(64);
    private ScanAnchor[] _anchors = new ScanAnchor[64];
    private Entity[] _anchorEntities = new Entity[64];
    private int _anchorCount;
    private ulong _scan;
    private ulong _lastScanTick;
    private bool _scanRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="MonsterSpawnerSystem"/> class.
    /// </summary>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="config">Spawning configuration.</param>
    /// <param name="surface">Spawn surface (walkability, light and biome).</param>
    /// <param name="worldOrigin">World origin / first player spawn point; distance from it drives monster level.</param>
    /// <param name="entropy">Secret roll key source for spawn placement, species and elite rolls (ADR-026; never the world seed).</param>
    /// <exception cref="ArgumentException">Thrown when a spawn table references an unknown monster.</exception>
    public MonsterSpawnerSystem(MonsterCatalog catalog, SpawningConfig config, ISpawnSurface surface, Vector2 worldOrigin, IGameplayEntropy entropy)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(entropy);

        _catalog = catalog;
        _config = config;
        _scaling = new MonsterScaling(config);
        _surface = surface;
        _worldOrigin = worldOrigin;
        _entropy = entropy;

        for (int t = 0; t < config.SpawnTables.Count; t++)
        {
            SpawnTable table = config.SpawnTables[t];
            if (_tables[(byte)table.Biome] is not null)
            {
                throw new ArgumentException($"Duplicate spawn table for biome '{table.Biome}'.", nameof(config));
            }

            _tables[(byte)table.Biome] = SpawnTableData.Create(catalog, table.Entries, table.Biome.ToString());
            RequireHabitat(catalog, table.Entries, table.Biome.ToString(), tier: null);
        }

        for (int t = 0; t < config.WaterSpawnTables.Count; t++)
        {
            WaterSpawnTable table = config.WaterSpawnTables[t];
            if (_waterTables[(int)table.Tier] is not null)
            {
                throw new ArgumentException($"Duplicate water spawn table for tier '{table.Tier}'.", nameof(config));
            }

            _waterTables[(int)table.Tier] = SpawnTableData.Create(catalog, table.Entries, table.Tier.ToString());
            RequireHabitat(catalog, table.Entries, table.Tier.ToString(), table.Tier);
        }
    }

    /// <inheritdoc/>
    public SimulationPhase Phase => SimulationPhase.PostUpdate;

    /// <summary>Gets or sets the authoritative time of day in hours (<c>0..24</c>), supplied by the host each tick.</summary>
    public float TimeOfDayHours { get; set; } = 12f;

    /// <summary>Gets a value indicating whether <see cref="TimeOfDayHours"/> is inside the configured night window.</summary>
    public bool IsNight => _config.Night.IsNight(this.TimeOfDayHours);

    /// <summary>Gets or sets whether a Blood Moon nocturnal event is currently active (ADR-068).</summary>
    public bool IsBloodMoon { get; set; }

    /// <summary>
    /// Gets or sets how far on each axis the host sends entities to a player, exit margin included. No monster appears or
    /// leaves within it of any player.
    /// </summary>
    public float ViewHalfExtent { get; set; } = SpawningConfig.SentHalfExtent;

    /// <summary>Gets the Blood Moon configuration.</summary>
    public BloodMoonConfig BloodMoon => _config.BloodMoon;

    /// <summary>Gets the scaling model used for spawned monsters.</summary>
    public MonsterScaling Scaling => _scaling;

    /// <summary>Gets the rank table, rank rolls and champion affixes.</summary>
    public MonsterRanksConfig Ranks => _config.Ranks;

    /// <summary>Gets the number of live monsters owned by this spawner.</summary>
    public int LiveMonsterCount => _tracked.Count;

    /// <summary>Gets the number of players the spawner holds state for.</summary>
    internal int PlayerStateCount => _players.Count;

    /// <summary>Gets the number of places whose unreplaced kills are still remembered.</summary>
    internal int DepartedDebtCount => _departed.Count;

    /// <summary>
    /// Requests a scan on the next tick regardless of <see cref="SpawningConfig.ScanIntervalTicks"/>
    /// (e.g. right after a player enters the world, so their surroundings fill immediately).
    /// </summary>
    public void RequestScan() => _scanRequested = true;

    /// <summary>Gets the current budget of a lone player (night-boosted and Blood Moon-boosted).</summary>
    public int GetBudget() => (int)MathF.Ceiling(_config.PlayerBudget * this.DensityMultiplier());

    /// <summary>
    /// Takes over a monster that another one called: it leaves as the spawner's own do when nobody is near, and counts
    /// for no budget.
    /// </summary>
    public void TrackCalled(Entity monster) => _tracked.Add(new TrackedMonster { Entity = monster, Called = true });

    /// <summary>
    /// Picks a species that lives at <paramref name="position"/> at its area level, for a group the world spawns and owns
    /// itself (treasure guards, ADR-088 D2). The spawner does not track, count or despawn it.
    /// </summary>
    /// <returns><see langword="false"/> when nothing spawns there.</returns>
    public bool TryPickForGroup(Vector2 position, float roll, out ushort monsterIndex, out float originDistance)
    {
        originDistance = Vector2.Distance(position, _worldOrigin);
        monsterIndex = 0;
        return _surface.TrySampleGroupBiome(position, out BiomeKind biome) &&
            _tables[(byte)biome] is { } table &&
            this.TryPickAtLevel(table, roll, originDistance, out monsterIndex);
    }

    /// <summary>
    /// Picks a species of the area level at <paramref name="position"/> from any biome, whatever the ground there: for a
    /// group that must exist where nothing lives.
    /// </summary>
    /// <returns><see langword="false"/> when no table has a species of that level.</returns>
    public bool TryPickAnySpecies(Vector2 position, float roll, out ushort monsterIndex, out float originDistance)
    {
        originDistance = Vector2.Distance(position, _worldOrigin);
        for (int i = 0; i < _tables.Length; i++)
        {
            if (_tables[i] is { } table && this.TryPickAtLevel(table, roll, originDistance, out monsterIndex))
            {
                return true;
            }
        }

        monsterIndex = 0;
        return false;
    }

    /// <summary>Gets how far from a village nothing spawns, in tiles.</summary>
    public int VillageSafeMarginTiles => _config.VillageSafeMarginTiles;

    /// <summary>Gets the area level at <paramref name="position"/> (distance from the world origin).</summary>
    public int GetAreaLevel(Vector2 position) => (int)MathF.Floor(_scaling.EvaluateLevel(Vector2.Distance(position, _worldOrigin), out _));

    /// <inheritdoc/>
    public void Update(WorldSimulation world, FixedTickArgs tick)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!_scanRequested && tick.TickIndex % _config.ScanIntervalTicks != 0)
        {
            return;
        }

        _scanRequested = false;
        ulong now = tick.TickIndex;
        uint elapsed = (uint)Math.Min(now - _lastScanTick, _config.ScanIntervalTicks);
        _lastScanTick = now;
        _scan++;

        this.CollectAnchors(world, now);
        Span<ScanAnchor> anchors = _anchors.AsSpan(0, _anchorCount);
        float reach = MathF.Max(MathF.Max(_config.DespawnFarDistance, _config.SpawnRadius), this.ViewHalfExtent);
        _index.Build(anchors, reach);
        this.SweepMonsters(world, anchors, now, elapsed);
        if (_config.PlayerBudget > 0)
        {
            this.Populate(world, anchors, now, elapsed);
        }
    }

    private float DensityMultiplier() => !this.IsNight
        ? 1f
        : this.IsBloodMoon
            ? MathF.Max(_config.Night.DensityMultiplier, _config.BloodMoon.DensityMultiplier)
            : _config.Night.DensityMultiplier;

    private bool TryPickAtLevel(SpawnTableData table, float roll, float originDistance, out ushort monsterIndex)
    {
        int level = (int)MathF.Floor(_scaling.EvaluateLevel(originDistance, out _));
        return table.TryPick(roll, this.IsNight, this.IsNight && this.IsBloodMoon, level, out monsterIndex, out _);
    }

    // Reads where every player stands and keeps one state per player, dropping those of players who are gone.
    private void CollectAnchors(WorldSimulation world, ulong now)
    {
        EntityRegistry entities = world.Entities;
        ComponentPool<SpawnAnchorComponent> pool = entities.GetPool<SpawnAnchorComponent>();
        ReadOnlySpan<int> slots = pool.EntitySlots;
        if (_anchors.Length < slots.Length)
        {
            _anchors = new ScanAnchor[slots.Length * 2];
            _anchorEntities = new Entity[slots.Length * 2];
        }

        _anchorCount = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            Entity player = entities.GetEntity(slots[i]);
            if (!player.IsValid || !entities.HasTransform(player))
            {
                continue;
            }

            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_players, player, out bool known);
            state.SeenScan = _scan;
            if (!known)
            {
                state.Tokens = _config.RefillBurst;
            }

            _anchorEntities[_anchorCount] = player;
            _anchors[_anchorCount++] = new ScanAnchor
            {
                Id = (uint)player.Id,
                Position = entities.GetTransform(player).Position,
                IsFirstFill = !known,
                IsOver = state.IsOver,
                GroupMultiplier = 1f,
            };
        }

        this.ForgetRepaidDebts(world.Clock.TickRate, now);
        if (_players.Count == _anchorCount)
        {
            return;
        }

        foreach (KeyValuePair<Entity, PlayerSpawnState> pair in _players)
        {
            if (pair.Value.SeenScan != _scan)
            {
                this.Remember(pair.Value, now);
                _ = _players.Remove(pair.Key);
            }
        }
    }

    private struct PlayerSpawnState
    {
        // Kills not yet replaced, at most the budget (ADR-118 D3).
        public int Debt;

        // Replacements that may be made now, at most the burst; refilled at the refill rate.
        public float Tokens;

        // Where the first of those kills happened: walking a spawn radius away leaves the debt there.
        public Vector2 Ground;

        public int Budget;
        public bool IsOver;
        public ulong SeenScan;
    }
}
