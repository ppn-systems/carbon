// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.AI.Components;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.Spatial;
using Carbon.Simulation.World;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Systems;

/// <summary>
/// Deterministic, biome-aware monster spawner. Every <see cref="SpawningConfig.ScanIntervalTicks"/> it visits the
/// density cells around each <see cref="SpawnAnchorComponent"/> entity and, per cell, spawns from the biome's weighted
/// table while the live count is below the (night-boosted) cap and the cell's spawn / respawn timer has elapsed.
/// Never spawns inside the safe zone around the world origin. Randomness is a keyed PRF of the server's secret roll key
/// and <c>(cell, attempt, tick)</c> (ADR-026), so the same key and anchor history always yields the same spawns while a
/// client that knows the world seed cannot predict elites or placements. Night (from <see cref="TimeOfDayHours"/>, an input
/// set by the host) raises stats, density, spawn rate, and elite chance. Runs in <see cref="SimulationPhase.PostUpdate"/>.
/// </summary>
public sealed class MonsterSpawnerSystem : ISimulationSystem
{
    private const int MaxAnchors = 64;

    private readonly MonsterCatalog _catalog;
    private readonly SpawningConfig _config;
    private readonly MonsterScaling _scaling;
    private readonly ISpawnSurface _surface;
    private readonly Vector2 _worldOrigin;
    private readonly IGameplayEntropy _entropy;
    private readonly SpawnTableData?[] _tables = new SpawnTableData?[byte.MaxValue + 1];
    private readonly SpawnTableData?[] _waterTables = new SpawnTableData?[(int)WaterDepthTier.Abyss + 1];
    private readonly Dictionary<CellCoord, CellState> _cells = new(256);
    private readonly HashSet<CellCoord> _visited = new(64);
    private readonly List<TrackedMonster> _tracked = new(256);
    private bool _scanRequested;

    /// <summary>
    /// Initializes a new instance of the <see cref="MonsterSpawnerSystem"/> class.
    /// </summary>
    /// <param name="catalog">Monster catalog.</param>
    /// <param name="config">Spawning configuration.</param>
    /// <param name="surface">Spawn surface (walkability + biome).</param>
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

    /// <summary>Gets the Blood Moon configuration.</summary>
    public BloodMoonConfig BloodMoon => _config.BloodMoon;

    /// <summary>Gets the scaling model used for spawned monsters.</summary>
    public MonsterScaling Scaling => _scaling;

    /// <summary>Gets the rank table, rank rolls and champion affixes.</summary>
    public MonsterRanksConfig Ranks => _config.Ranks;

    /// <summary>Gets the number of live monsters owned by this spawner.</summary>
    public int LiveMonsterCount => _tracked.Count;

    /// <summary>
    /// Requests a scan on the next tick regardless of <see cref="SpawningConfig.ScanIntervalTicks"/>
    /// (e.g. right after a player enters the world, so nearby cells populate immediately).
    /// </summary>
    public void RequestScan() => _scanRequested = true;

    /// <summary>
    /// Converts a world position to its spawner density cell.
    /// </summary>
    /// <param name="position">World position.</param>
    /// <returns>The density cell.</returns>
    public CellCoord GetCell(Vector2 position) =>
        new((int)MathF.Floor(position.X / _config.CellSize), (int)MathF.Floor(position.Y / _config.CellSize));

    /// <summary>
    /// Gets the current per-cell cap (night-boosted and Blood Moon-boosted).
    /// </summary>
    /// <returns>Maximum live monsters per cell.</returns>
    public int GetCellCap()
    {
        if (!this.IsNight)
        {
            return _config.BaseCellCap;
        }

        float density = this.IsBloodMoon
            ? MathF.Max(_config.Night.DensityMultiplier, _config.BloodMoon.DensityMultiplier)
            : _config.Night.DensityMultiplier;
        return (int)MathF.Ceiling(_config.BaseCellCap * density);
    }

    /// <summary>
    /// Picks a species that lives at <paramref name="position"/> at its area level, for a group the world spawns and owns
    /// itself (treasure guards, ADR-088 D2). The spawner does not track, cap or despawn it.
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

    private bool TryPickAtLevel(SpawnTableData table, float roll, float originDistance, out ushort monsterIndex)
    {
        int level = (int)MathF.Floor(_scaling.EvaluateLevel(originDistance, out _));
        return table.TryPick(roll, this.IsNight, this.IsNight && this.IsBloodMoon, level, out monsterIndex);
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

        EntityRegistry entities = world.Entities;
        ComponentPool<SpawnAnchorComponent> anchorPool = entities.GetPool<SpawnAnchorComponent>();
        ReadOnlySpan<int> anchorSlots = anchorPool.EntitySlots;
        Span<Vector2> anchors = stackalloc Vector2[MaxAnchors];
        int anchorCount = 0;
        for (int i = 0; i < anchorSlots.Length && anchorCount < MaxAnchors; i++)
        {
            Entity anchor = entities.GetEntity(anchorSlots[i]);
            if (anchor.IsValid && entities.HasTransform(anchor))
            {
                anchors[anchorCount++] = entities.GetTransform(anchor).Position;
            }
        }

        this.ReapDeadAndDistant(world, anchors[..anchorCount], tick.TickIndex);

        if (anchorCount == 0)
        {
            return;
        }

        bool isNight = this.IsNight;
        int cap = this.GetCellCap();
        int radius = _config.ActivationRadiusCells;
        _visited.Clear();

        for (int a = 0; a < anchorCount; a++)
        {
            CellCoord center = this.GetCell(anchors[a]);
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    CellCoord cell = new(center.X + dx, center.Y + dy);
                    if (_visited.Add(cell))
                    {
                        this.TrySpawnInCell(world, cell, anchors[..anchorCount], tick.TickIndex, isNight, cap);
                    }
                }
            }
        }
    }

    private void TrySpawnInCell(
        WorldSimulation world,
        CellCoord cell,
        ReadOnlySpan<Vector2> anchors,
        ulong tickIndex,
        bool isNight,
        int cap)
    {
        float maxDist = _config.MaxSpawnDistanceFromAnchor;
        if (maxDist > 0f && !IsCellWithinMaxDistance(cell, _config.CellSize, anchors, maxDist * maxDist))
        {
            return;
        }

        ref CellState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_cells, cell, out _);
        if (state.Alive >= cap || tickIndex < state.NextSpawnTick)
        {
            return;
        }

        float densityRate = !isNight
            ? 1f
            : this.IsBloodMoon
                ? MathF.Max(_config.Night.DensityMultiplier, _config.BloodMoon.DensityMultiplier)
                : _config.Night.DensityMultiplier;
        state.NextSpawnTick = tickIndex + Math.Max(1UL, (ulong)(_config.SpawnIntervalTicks / densityRate));

        // A rejected candidate (safe zone, too close to a player, blocked tile, no eligible monster) retries at once
        // instead of waiting a whole spawn interval, so cells around a player populate on the first scan.
        int candidates = Math.Max(1, _config.PlacementAttempts);
        for (int c = 0; c < candidates; c++)
        {
            DeterministicRandom rng = _entropy.KeyAt(tickIndex).CreateRandom(
                GameplayDomain.Spawn,
                ((ulong)(uint)cell.X << 32) | (uint)cell.Y,
                state.Attempts,
                tickIndex);
            state.Attempts++;
            if (this.TrySpawnCandidate(world, cell, anchors, tickIndex, isNight, cap, ref rng))
            {
                return;
            }
        }
    }

    private bool TrySpawnCandidate(
        WorldSimulation world,
        CellCoord cell,
        ReadOnlySpan<Vector2> anchors,
        ulong tickIndex,
        bool isNight,
        int cap,
        ref DeterministicRandom rng)
    {
        float size = _config.CellSize;
        Vector2 position = new((cell.X + rng.NextFloat()) * size, (cell.Y + rng.NextFloat()) * size);
        float originDistance = Vector2.Distance(position, _worldOrigin);
        if (originDistance < _config.SafeZoneRadius || !this.IsWithinAnchorRing(position, anchors))
        {
            return false;
        }

        bool isLand;
        SpawnTableData? table;
        if (_surface.TrySampleSpawnBiome(position, out BiomeKind biome))
        {
            isLand = true;
            table = _tables[(byte)biome];
        }
        else if (biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater &&
                 _surface.TrySampleSpawnWater(position, out WaterDepthTier tier))
        {
            isLand = false;
            table = _waterTables[(int)tier]; // ADR-032 D14: water creatures of that depth tier
        }
        else
        {
            return false;
        }

        // Level depends only on distance from the origin; monsters spawn only inside their level range (loot bands).
        int level = (int)MathF.Floor(_scaling.EvaluateLevel(originDistance, out _));
        bool isBloodMoon = isNight && this.IsBloodMoon;
        if (table is null || !table.TryPick(rng.NextFloat(), isNight, isBloodMoon, level, out ushort baseMonsterIndex))
        {
            return false;
        }

        ushort monsterIndex = this.ResolveEliteVariant(baseMonsterIndex, level, isNight, ref rng);
        this.SpawnTrackedMonster(world, cell, position, monsterIndex, originDistance, isNight, ref rng);

        MonsterDefinition baseDef = _catalog.GetDefinition(baseMonsterIndex);
        if (!baseDef.IsBoss &&
            !string.IsNullOrEmpty(baseDef.Behavior.Pack) &&
            _config.MaxPackExtra > 0 &&
            _config.PackSpawnChance > 0f &&
            rng.NextFloat() < _config.PackSpawnChance)
        {
            this.TrySpawnPackMates(world, cell, position, isLand, baseMonsterIndex, anchors, tickIndex, isNight, cap, ref rng);
        }

        return true;
    }

    private ushort ResolveEliteVariant(ushort baseIndex, int level, bool isNight, ref DeterministicRandom rng)
    {
        float eliteChance = !isNight
            ? _config.DayEliteChance
            : this.IsBloodMoon
                ? MathF.Max(_config.Night.EliteChance, _config.BloodMoon.EliteChance)
                : _config.Night.EliteChance;
        if (rng.NextFloat() < eliteChance &&
            _catalog.TryGetEliteVariant(baseIndex, out ushort eliteIndex) &&
            _catalog.GetDefinition(eliteIndex).IsSpawnableAt(level))
        {
            return eliteIndex;
        }

        return baseIndex;
    }

    /// <summary>
    /// Takes over a monster that another one called: it leaves as the spawner's own do when nobody is near, and counts
    /// for no cell's limit.
    /// </summary>
    public void TrackCalled(Entity monster) => _tracked.Add(new TrackedMonster { Entity = monster, Called = true });

    private void SpawnTrackedMonster(
        WorldSimulation world,
        CellCoord cell,
        Vector2 position,
        ushort monsterIndex,
        float originDistance,
        bool isNight,
        ref DeterministicRandom rng)
    {
        MonsterDefinition pickedDef = _catalog.GetDefinition(monsterIndex);
        MonsterRanksConfig ranks = _config.Ranks;
        MonsterRank rolledRank = MonsterRankPolicy.RollRank(ranks, pickedDef.IsBoss, pickedDef.IsElite, originDistance, isNight, rng.NextFloat());
        byte affixMask = MonsterRankPolicy.RollAffixes(ranks, rolledRank, ref rng);
        MonsterTraits traits = pickedDef.RareProc is { SpawnChance: > 0f } rareProc && rng.NextFloat() < rareProc.SpawnChance
            ? MonsterTraits.RareProc
            : MonsterTraits.None;
        ScaledMonsterStats baseStats = _scaling.Compute(originDistance, isNight, pickedDef, isNight && this.IsBloodMoon);
        ScaledMonsterStats rankedStats = MonsterRankPolicy.ApplyRank(ranks, in baseStats, rolledRank);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyAffixes(ranks, in rankedStats, affixMask);
        Entity monster = MonsterFactory.Spawn(
            world,
            _catalog,
            monsterIndex,
            position,
            in stats,
            _config.MonsterLayer,
            _config.TargetLayerMask,
            cell,
            rolledRank,
            affixMask,
            traits);

        ref CellState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_cells, cell, out _);
        state.Alive++;
        _tracked.Add(new TrackedMonster { Entity = monster, Cell = cell });
    }

    private void TrySpawnPackMates(
        WorldSimulation world,
        CellCoord leaderCell,
        Vector2 leaderPosition,
        bool isLand,
        ushort baseMonsterIndex,
        ReadOnlySpan<Vector2> anchors,
        ulong tickIndex,
        bool isNight,
        int cap,
        ref DeterministicRandom rng)
    {
        int extraCount = rng.NextInt(1, _config.MaxPackExtra + 1);
        float radiusSpan = _config.PackMaxRadius - _config.PackMinRadius;
        MonsterDefinition baseDef = _catalog.GetDefinition(baseMonsterIndex);
        for (int p = 0; p < extraCount; p++)
        {
            float angle = rng.NextFloat() * MathF.Tau;
            float dist = _config.PackMinRadius + (rng.NextFloat() * radiusSpan);
            Vector2 matePos = leaderPosition + new Vector2(MathF.Cos(angle) * dist, MathF.Sin(angle) * dist);
            float mateOriginDist = Vector2.Distance(matePos, _worldOrigin);
            if (mateOriginDist < _config.SafeZoneRadius || !this.IsWithinAnchorRing(matePos, anchors))
            {
                continue;
            }

            if (isLand)
            {
                if (!_surface.TrySampleSpawnBiome(matePos, out _))
                {
                    continue;
                }
            }
            else if (!_surface.TrySampleSpawnWater(matePos, out WaterDepthTier mateTier) ||
                     baseDef.Habitat is not { } habitat ||
                     !habitat.Contains(mateTier))
            {
                continue;
            }

            int mateLevel = (int)MathF.Floor(_scaling.EvaluateLevel(mateOriginDist, out _));
            if (!baseDef.IsSpawnableAt(mateLevel))
            {
                continue;
            }

            CellCoord mateCell = this.GetCell(matePos);
            ref CellState mateState = ref CollectionsMarshal.GetValueRefOrAddDefault(_cells, mateCell, out _);
            if (mateState.Alive >= cap || (mateCell != leaderCell && tickIndex < mateState.NextSpawnTick))
            {
                continue;
            }

            ushort mateIndex = this.ResolveEliteVariant(baseMonsterIndex, mateLevel, isNight, ref rng);
            this.SpawnTrackedMonster(world, mateCell, matePos, mateIndex, mateOriginDist, isNight, ref rng);
        }
    }

    private bool IsWithinAnchorRing(Vector2 position, ReadOnlySpan<Vector2> anchors)
    {
        float minSq = _config.MinSpawnDistanceFromAnchor * _config.MinSpawnDistanceFromAnchor;
        float maxDist = _config.MaxSpawnDistanceFromAnchor;
        float maxSq = maxDist > 0f ? maxDist * maxDist : 0f;
        bool withinMax = maxSq <= 0f;

        for (int i = 0; i < anchors.Length; i++)
        {
            float dSq = Vector2.DistanceSquared(position, anchors[i]);
            if (dSq < minSq)
            {
                return false;
            }

            if (!withinMax && dSq <= maxSq)
            {
                withinMax = true;
            }
        }

        return withinMax;
    }

    private static bool IsCellWithinMaxDistance(CellCoord cell, float cellSize, ReadOnlySpan<Vector2> anchors, float maxDistSq)
    {
        float minX = cell.X * cellSize;
        float minY = cell.Y * cellSize;
        float maxX = minX + cellSize;
        float maxY = minY + cellSize;
        for (int i = 0; i < anchors.Length; i++)
        {
            Vector2 a = anchors[i];
            float cx = Math.Clamp(a.X, minX, maxX);
            float cy = Math.Clamp(a.Y, minY, maxY);
            float dx = a.X - cx;
            float dy = a.Y - cy;
            if ((dx * dx) + (dy * dy) <= maxDistSq)
            {
                return true;
            }
        }

        return false;
    }

    private static float NearestAnchorDistanceSq(Vector2 position, ReadOnlySpan<Vector2> anchors)
    {
        float best = float.MaxValue;
        for (int i = 0; i < anchors.Length; i++)
        {
            float dSq = Vector2.DistanceSquared(position, anchors[i]);
            if (dSq < best)
            {
                best = dSq;
            }
        }

        return best;
    }

    // A land table (no tier) may hold only land monsters, and a water table only creatures living in its tier.
    private static void RequireHabitat(MonsterCatalog catalog, IReadOnlyList<SpawnTableEntry> entries, string table, WaterDepthTier? tier)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            _ = catalog.TryGetIndex(entries[i].Monster, out ushort index);
            if (catalog.GetDefinition(index).IsBoss)
            {
                throw new ArgumentException($"Spawn table '{table}' lists the boss '{entries[i].Monster}', which rises only at its lair.");
            }

            WaterHabitat? habitat = catalog.GetDefinition(index).Habitat;
            bool fits = tier is { } waterTier ? habitat is { } h && h.Contains(waterTier) : habitat is null;
            if (!fits)
            {
                throw new ArgumentException($"Spawn table '{table}' lists '{entries[i].Monster}', which does not live there.");
            }
        }
    }

    private void ReapDeadAndDistant(WorldSimulation world, ReadOnlySpan<Vector2> anchors, ulong tickIndex)
    {
        EntityRegistry entities = world.Entities;
        float despawnDistSq = _config.DespawnDistanceFromAnchor * _config.DespawnDistanceFromAnchor;
        bool checkDespawn = anchors.Length > 0 && _config.DespawnDistanceFromAnchor > 0f;

        for (int i = _tracked.Count - 1; i >= 0; i--)
        {
            TrackedMonster tracked = _tracked[i];
            bool alive = entities.IsAlive(tracked.Entity) &&
                         (!entities.HasHealth(tracked.Entity) || !entities.GetHealth(tracked.Entity).IsDead);
            if (!alive)
            {
                ref CellState state = ref this.CellOf(in tracked);
                if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref state))
                {
                    state.Alive = Math.Max(0, state.Alive - 1);
                    state.NextSpawnTick = Math.Max(state.NextSpawnTick, tickIndex + _config.RespawnDelayTicks);
                }

                _tracked[i] = _tracked[^1];
                _tracked.RemoveAt(_tracked.Count - 1);
                continue;
            }

            if (checkDespawn && entities.HasTransform(tracked.Entity))
            {
                Vector2 pos = entities.GetTransform(tracked.Entity).Position;
                float nearestSq = NearestAnchorDistanceSq(pos, anchors);
                bool engaged = entities.TryGetComponent(tracked.Entity, out AiBrainComponent brain) &&
                               (brain.State == AiState.Chase || brain.State == AiState.Attack);
                if (nearestSq > despawnDistSq && !engaged)
                {
                    if (tracked.FarSinceTick == 0UL)
                    {
                        tracked.FarSinceTick = tickIndex == 0UL ? 1UL : tickIndex;
                        _tracked[i] = tracked;
                    }
                    else if (tickIndex - tracked.FarSinceTick >= _config.DespawnIdleTicks)
                    {
                        world.DespawnEntity(tracked.Entity);
                        ref CellState state = ref this.CellOf(in tracked);
                        if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref state))
                        {
                            state.Alive = Math.Max(0, state.Alive - 1);
                        }

                        _tracked[i] = _tracked[^1];
                        _tracked.RemoveAt(_tracked.Count - 1);
                    }
                }
                else if (tracked.FarSinceTick != 0UL)
                {
                    tracked.FarSinceTick = 0UL;
                    _tracked[i] = tracked;
                }
            }
        }
    }

    // The count this monster is part of: none for a called one.
    private ref CellState CellOf(in TrackedMonster tracked) =>
        ref tracked.Called
            ? ref System.Runtime.CompilerServices.Unsafe.NullRef<CellState>()
            : ref CollectionsMarshal.GetValueRefOrNullRef(_cells, tracked.Cell);

    private struct CellState
    {
        public int Alive;
        public ulong NextSpawnTick;
        public uint Attempts;
    }

    private struct TrackedMonster
    {
        public Entity Entity;
        public CellCoord Cell;
        public ulong FarSinceTick;
        public bool Called;
    }

    private sealed class SpawnTableData
    {
        private readonly ushort[] _monsters;
        private readonly float[] _dayWeights;
        private readonly float[] _nightWeights;
        private readonly float[] _bloodMoonWeights;
        private readonly int[] _minLevels;
        private readonly int[] _maxLevels;

        private SpawnTableData(ushort[] monsters, float[] dayWeights, float[] nightWeights, float[] bloodMoonWeights, int[] minLevels, int[] maxLevels)
        {
            _monsters = monsters;
            _dayWeights = dayWeights;
            _nightWeights = nightWeights;
            _bloodMoonWeights = bloodMoonWeights;
            _minLevels = minLevels;
            _maxLevels = maxLevels;
        }

        public static SpawnTableData Create(MonsterCatalog catalog, IReadOnlyList<SpawnTableEntry> entries, string name)
        {
            int count = entries.Count;
            ushort[] monsters = new ushort[count];
            float[] day = new float[count];
            float[] night = new float[count];
            float[] bloodMoon = new float[count];
            int[] minLevels = new int[count];
            int[] maxLevels = new int[count];
            for (int i = 0; i < count; i++)
            {
                SpawnTableEntry entry = entries[i];
                if (!catalog.TryGetIndex(entry.Monster, out monsters[i]))
                {
                    throw new ArgumentException($"Spawn table '{name}' references unknown monster '{entry.Monster}'.", nameof(entries));
                }

                MonsterDefinition def = catalog.GetDefinition(monsters[i]);
                day[i] = entry.Weight;
                night[i] = entry.NightWeight ?? entry.Weight;
                bloodMoon[i] = night[i] > day[i] ? night[i] * 1.5f : night[i];
                minLevels[i] = def.MinLevel;
                maxLevels[i] = def.MaxLevel;
            }

            return new SpawnTableData(monsters, day, night, bloodMoon, minLevels, maxLevels);
        }

        /// <summary>Weighted pick among entries whose monster level range contains <paramref name="level"/>.</summary>
        public bool TryPick(float roll, bool isNight, bool isBloodMoon, int level, out ushort monsterIndex)
        {
            float[] weights = !isNight ? _dayWeights : isBloodMoon ? _bloodMoonWeights : _nightWeights;
            monsterIndex = 0;
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                if (this.IsEligible(i, level))
                {
                    total += weights[i];
                }
            }

            if (total <= 0f)
            {
                return false;
            }

            float threshold = roll * total;
            int last = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                if (!this.IsEligible(i, level) || weights[i] <= 0f)
                {
                    continue;
                }

                last = i;
                threshold -= weights[i];
                if (threshold < 0f)
                {
                    monsterIndex = _monsters[i];
                    return true;
                }
            }

            monsterIndex = _monsters[last];
            return true;
        }

        private bool IsEligible(int i, int level) => level >= _minLevels[i] && level <= _maxLevels[i];
    }
}
