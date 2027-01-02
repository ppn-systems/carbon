// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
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
public sealed class MonsterSpawnerSystem : ISimulationSystem
{
    private readonly SpawningConfig _config;
    private bool _isBloodMoon;
    private readonly MonsterScaling _scaling;
    private readonly ISpawnSurface _surface;
    private readonly Vector2 _worldOrigin;
    private readonly SpeciesSpawnTables _species;
    private readonly AnchorIndex _index = new();
    private readonly SpawnBudgets _budgets;
    private readonly WanderingMonsters _monsters;
    private readonly MonsterPlacer _placer;
    private ScanAnchor[] _anchors = new ScanAnchor[64];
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

        _config = config;
        _scaling = new MonsterScaling(config);
        _surface = surface;
        _worldOrigin = worldOrigin;
        _species = new SpeciesSpawnTables(catalog, config);
        _budgets = new SpawnBudgets(config, _index);
        _monsters = new WanderingMonsters(config, entropy, _index, _budgets);
        _placer = new MonsterPlacer(
            catalog,
            config,
            entropy,
            new SpawnHabitats(surface, _species),
            new SpawnClearance(config, worldOrigin, _index),
            new MonsterBringer(catalog, config, _scaling, worldOrigin, _budgets, _monsters));
    }

    /// <inheritdoc/>
    public SimulationPhase Phase => SimulationPhase.PostUpdate;

    /// <summary>Gets or sets the authoritative time of day in hours (<c>0..24</c>), supplied by the host each tick.</summary>
    public float TimeOfDayHours { get; set; } = 12f;

    /// <summary>Gets a value indicating whether <see cref="TimeOfDayHours"/> is inside the configured night window.</summary>
    public bool IsNight => _config.Night.IsNight(this.TimeOfDayHours);

    /// <summary>Gets or sets whether a Blood Moon nocturnal event is currently active (ADR-068).</summary>
    public bool IsBloodMoon
    {
        get => _isBloodMoon;
        set => _isBloodMoon = value && _config.HasBloodMoon;
    }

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

    /// <summary>Gets what a kill in this world pays in experience for each one on the surface.</summary>
    public float ExperienceMultiplier => _config.ExperienceMultiplier;

    /// <summary>Gets the number of live monsters owned by this spawner.</summary>
    public int LiveMonsterCount => _monsters.Count;

    /// <summary>Gets the number of players the spawner holds state for.</summary>
    internal int PlayerStateCount => _budgets.PlayerCount;

    /// <summary>Gets the number of places whose unreplaced kills are still remembered.</summary>
    internal int DepartedDebtCount => _budgets.DepartedDebtCount;

    /// <summary>
    /// Requests a scan on the next tick regardless of <see cref="SpawningConfig.ScanIntervalTicks"/>
    /// (e.g. right after a player enters the world, so their surroundings fill immediately).
    /// </summary>
    public void RequestScan() => _scanRequested = true;

    /// <summary>Gets the current budget of a lone player (night-boosted and Blood Moon-boosted).</summary>
    public int GetBudget() => (int)MathF.Ceiling(_config.PlayerBudget * this.DensityMultiplier());

    /// <summary>Gets the pack a motherlode calls (ADR-194 D9).</summary>
    public MotherlodePackConfig MotherlodePack => _config.MotherlodePack;

    /// <summary>
    /// Brings a pack out at <paramref name="places"/> at once, outside the pace of the scans but by the spawner's rules,
    /// one monster for each slot of <paramref name="called"/>.
    /// </summary>
    /// <returns>How many came.</returns>
    public int CallPack(WorldSimulation world, ReadOnlySpan<Vector2> places, ulong tick, Span<Entity> called)
    {
        ArgumentNullException.ThrowIfNull(world);
        SpawnConditions conditions = new(tick, this.IsNight, this.IsNight && this.IsBloodMoon, this.ViewHalfExtent);
        return _placer.Call(world, _anchors.AsSpan(0, _anchorCount), places, in conditions, called);
    }

    /// <summary>
    /// Takes over a monster that another one called: it leaves as the spawner's own do when nobody is near, and counts
    /// for no budget.
    /// </summary>
    public void TrackCalled(Entity monster) => _monsters.AddCalled(monster);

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
            _species.Land(biome) is { } table &&
            table.TryPick(roll, this.IsNight, this.IsNight && this.IsBloodMoon, _scaling.LevelAt(originDistance, out _), out monsterIndex, out _);
    }

    /// <summary>
    /// Picks a species of the area level at <paramref name="position"/> from any biome, whatever the ground there: for a
    /// group that must exist where nothing lives.
    /// </summary>
    /// <returns><see langword="false"/> when no table has a species of that level.</returns>
    public bool TryPickAnySpecies(Vector2 position, float roll, out ushort monsterIndex, out float originDistance)
    {
        originDistance = Vector2.Distance(position, _worldOrigin);
        return _species.TryPickAnyLand(roll, this.IsNight, this.IsNight && this.IsBloodMoon, _scaling.LevelAt(originDistance, out _), out monsterIndex);
    }

    /// <summary>Gets how far <paramref name="position"/> is from the world origin, which gives a monster its stage.</summary>
    public float OriginDistance(Vector2 position) => Vector2.Distance(position, _worldOrigin);

    /// <summary>Gets how far from a village nothing spawns, in tiles.</summary>
    public int VillageSafeMarginTiles => _config.VillageSafeMarginTiles;

    /// <summary>Gets the area level at <paramref name="position"/> (distance from the world origin).</summary>
    public int GetAreaLevel(Vector2 position) => _scaling.LevelAt(Vector2.Distance(position, _worldOrigin), out _);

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
        _monsters.Sweep(world, anchors, now, elapsed, _scan, this.IsNight, this.ViewHalfExtent);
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

    // Fills what each player's area is missing (ADR-118 D1-D3): shares the budgets, settles the debts, then places.
    private void Populate(WorldSimulation world, Span<ScanAnchor> anchors, ulong now, uint elapsed)
    {
        float fill = 1f - MathF.Pow(0.5f, elapsed / (float)_config.FillHalfTicks);
        _budgets.Share(anchors, this.GetBudget());
        _budgets.Settle(anchors, world.Clock.TickRate, now, elapsed);
        SpawnConditions conditions = new(now, this.IsNight, this.IsNight && this.IsBloodMoon, this.ViewHalfExtent);
        for (int a = 0; a < anchors.Length; a++)
        {
            int missing = anchors[a].Budget - anchors[a].Count;
            if (missing <= 0)
            {
                continue;
            }

            int allowed = _budgets.Allowed(anchors[a].Player, missing);
            if (allowed > 0)
            {
                _placer.Fill(world, anchors, a, allowed, fill, in conditions);
            }
        }
    }

    // Reads where every player stands; the budgets keep one state per player and drop those of players who are gone.
    private void CollectAnchors(WorldSimulation world, ulong now)
    {
        EntityRegistry entities = world.Entities;
        ComponentPool<SpawnAnchorComponent> pool = entities.GetPool<SpawnAnchorComponent>();
        ReadOnlySpan<int> slots = pool.EntitySlots;
        if (_anchors.Length < slots.Length)
        {
            _anchors = new ScanAnchor[slots.Length * 2];
        }

        _anchorCount = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            Entity player = entities.GetEntity(slots[i]);
            if (!player.IsValid || !entities.HasTransform(player))
            {
                continue;
            }

            ref ScanAnchor anchor = ref _anchors[_anchorCount++];
            anchor = new ScanAnchor
            {
                Player = player,
                Position = entities.GetTransform(player).Position,
                GroupMultiplier = 1f,
            };
            _budgets.Attend(ref anchor, _scan);
        }

        _budgets.ForgetAbsent(_scan, _anchorCount, world.Clock.TickRate, now);
    }
}
