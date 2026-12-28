// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Fills a player's area: finds places in the ring around them (habitat, room, out of every view), chooses the species
/// and its elite variant and creates the monster. Rolls are keyed by the server secret (ADR-026), the player and the tick.
/// </summary>
internal sealed class MonsterPlacer
{
    private readonly MonsterCatalog _catalog;
    private readonly SpawningConfig _config;
    private readonly MonsterScaling _scaling;
    private readonly ISpawnSurface _surface;
    private readonly Vector2 _worldOrigin;
    private readonly IGameplayEntropy _entropy;
    private readonly SpeciesSpawnTables _species;
    private readonly AnchorIndex _index;
    private readonly SpawnBudgets _budgets;
    private readonly WanderingMonsters _monsters;

    /// <summary>Initializes a new instance of the <see cref="MonsterPlacer"/> class.</summary>
    public MonsterPlacer(
        MonsterCatalog catalog,
        SpawningConfig config,
        MonsterScaling scaling,
        ISpawnSurface surface,
        Vector2 worldOrigin,
        IGameplayEntropy entropy,
        SpeciesSpawnTables species,
        AnchorIndex index,
        SpawnBudgets budgets,
        WanderingMonsters monsters)
    {
        _catalog = catalog;
        _config = config;
        _scaling = scaling;
        _surface = surface;
        _worldOrigin = worldOrigin;
        _entropy = entropy;
        _species = species;
        _index = index;
        _budgets = budgets;
        _monsters = monsters;
    }

    /// <summary>
    /// Places up to <paramref name="allowed"/> monsters around one player, at the share <paramref name="fill"/> of what
    /// is missing, or all of them for a player who just entered.
    /// </summary>
    public void Fill(WorldSimulation world, Span<ScanAnchor> anchors, int a, int allowed, float fill, in Conditions now)
    {
        ref ScanAnchor anchor = ref anchors[a];
        int missing = anchor.Budget - anchor.Count;
        DeterministicRandom rng = _entropy.KeyAt(now.Tick).CreateRandom(GameplayDomain.Spawn, (uint)anchor.Player.Id, now.Tick);

        // A fraction of a monster spawns by chance, so a nearly full area still fills.
        int wanted = anchor.IsFirstFill ? allowed : Math.Min((int)((missing * fill) + rng.NextFloat()), allowed);
        int spawned = 0;
        for (int attempt = wanted * _config.PlacementAttempts; attempt > 0 && spawned < wanted && anchor.Count < anchor.Budget; attempt--)
        {
            spawned += this.TrySpawnAround(world, anchors, a, in now, ref rng);
        }
    }

    /// <summary>
    /// Brings a called pack out at <paramref name="places"/>, one monster for each slot of <paramref name="called"/>, of the
    /// species that live in the mine there (ADR-194 D9). They arrive in sight (ADR-134), are the spawner's own, pay what
    /// the area owes and count against the world's total.
    /// </summary>
    /// <returns>How many were written to <paramref name="called"/>.</returns>
    public int Call(
        WorldSimulation world, Span<ScanAnchor> anchors, ReadOnlySpan<Vector2> places, in Conditions now, Span<Entity> called)
    {
        if (places.IsEmpty)
        {
            return 0;
        }

        DeterministicRandom rng = _entropy.KeyAt(now.Tick).CreateRandom(
            GameplayDomain.Spawn, ((ulong)BitConverter.SingleToUInt32Bits(places[0].X) << 32) | BitConverter.SingleToUInt32Bits(places[0].Y), now.Tick);
        int count = 0;
        for (int i = 0; i < called.Length && (_config.WorldBudget <= 0 || _monsters.Count < _config.WorldBudget); i++)
        {
            Vector2 position = places[i % places.Length];
            float originDistance = Vector2.Distance(position, _worldOrigin);
            SpeciesSpawnTables.Table? table = _species.Mine(_surface.MineAt(position));
            int level = _scaling.LevelAt(originDistance, out _);
            if (table is not null &&
                table.TryPick(rng.NextFloat(), now.IsNight, now.IsBloodMoon, level, out ushort baseIndex, out bool nightOnly))
            {
                ushort monsterIndex = this.ResolveEliteVariant(baseIndex, level, in now, ref rng);
                called[count++] = this.Create(world, anchors, position, monsterIndex, originDistance, nightOnly, isSeen: true, in now, ref rng);
            }
        }

        return count;
    }

    // Tries one position around the player and returns how many monsters appeared there: none, one or a pack.
    private int TrySpawnAround(WorldSimulation world, Span<ScanAnchor> anchors, int a, in Conditions now, ref DeterministicRandom rng)
    {
        bool first = anchors[a].IsFirstFill;
        float min = first ? _config.FirstFillMinDistance : MathF.Min(now.Sight, _config.SpawnRadius);
        float max = _config.SpawnRadius;

        // Uniform over the ring's area.
        float distance = MathF.Sqrt((min * min) + (rng.NextFloat() * ((max * max) - (min * min))));
        float angle = rng.NextFloat() * MathF.Tau;
        Vector2 position = anchors[a].Position + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
        if (!this.IsClearOfPlayers(anchors, position, first, now.Sight))
        {
            return 0;
        }

        bool isLand;
        SpeciesSpawnTables.Table? table;
        if (_surface.TrySampleSpawnBiome(position, out BiomeKind biome))
        {
            isLand = true;
            table = biome == BiomeKind.Cavern ? _species.Mine(_surface.MineAt(position)) : _species.Land(biome);
        }
        else if (biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater &&
                 _surface.TrySampleSpawnWater(position, out WaterDepthTier tier))
        {
            isLand = false;
            table = _species.Water(tier); // ADR-032 D14: water creatures of that depth tier
        }
        else
        {
            return 0;
        }

        // Level depends only on distance from the origin; monsters spawn only inside their level range (loot bands).
        float originDistance = Vector2.Distance(position, _worldOrigin);
        int level = _scaling.LevelAt(originDistance, out _);
        if (table is null ||
            !table.TryPick(rng.NextFloat(), now.IsNight, now.IsBloodMoon, level, out ushort baseIndex, out bool nightOnly))
        {
            return 0;
        }

        ushort monsterIndex = this.ResolveEliteVariant(baseIndex, level, in now, ref rng);
        _ = this.Create(world, anchors, position, monsterIndex, originDistance, nightOnly, isSeen: false, in now, ref rng);

        MonsterDefinition baseDef = _catalog.GetDefinition(baseIndex);
        if (baseDef.IsBoss ||
            string.IsNullOrEmpty(baseDef.Behavior.Pack) ||
            _config.MaxPackExtra <= 0 ||
            _config.PackSpawnChance <= 0f ||
            rng.NextFloat() >= _config.PackSpawnChance)
        {
            return 1;
        }

        int spawned = 1;
        int extra = rng.NextInt(1, _config.MaxPackExtra + 1);
        float span = _config.PackMaxRadius - _config.PackMinRadius;
        for (int p = 0; p < extra; p++)
        {
            float mateAngle = rng.NextFloat() * MathF.Tau;
            float offset = _config.PackMinRadius + (rng.NextFloat() * span);
            Vector2 mate = position + (new Vector2(MathF.Cos(mateAngle), MathF.Sin(mateAngle)) * offset);
            float mateOrigin = Vector2.Distance(mate, _worldOrigin);
            int mateLevel = _scaling.LevelAt(mateOrigin, out _);
            if (Vector2.DistanceSquared(mate, anchors[a].Position) > max * max ||
                !this.IsClearOfPlayers(anchors, mate, first, now.Sight) ||
                !this.HasRoom(anchors, mate) ||
                !baseDef.IsSpawnableAt(mateLevel) ||
                !this.CanHold(mate, isLand, baseDef))
            {
                continue;
            }

            ushort mateIndex = this.ResolveEliteVariant(baseIndex, mateLevel, in now, ref rng);
            _ = this.Create(world, anchors, mate, mateIndex, mateOrigin, nightOnly, isSeen: false, in now, ref rng);
            spawned++;
        }

        return spawned;
    }

    private bool CanHold(Vector2 position, bool isLand, MonsterDefinition def) => isLand
        ? _surface.TrySampleSpawnBiome(position, out _)
        : _surface.TrySampleSpawnWater(position, out WaterDepthTier tier) && def.Habitat is { } habitat && habitat.Contains(tier);

    // Outside the safe zone and outside every player's view. While a newly entered player is filled, newly entered
    // players keep only the first-fill distance, or nothing could appear around players who entered together.
    private bool IsClearOfPlayers(ReadOnlySpan<ScanAnchor> anchors, Vector2 position, bool firstFill, float sight)
    {
        if (Vector2.DistanceSquared(position, _worldOrigin) < _config.SafeZoneRadius * _config.SafeZoneRadius)
        {
            return false;
        }

        float nearSq = _config.FirstFillMinDistance * _config.FirstFillMinDistance;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            Vector2 offset = entry.Position - position;
            if (firstFill && anchors[entry.Anchor].IsFirstFill
                ? offset.LengthSquared() < nearSq
                : MathF.Abs(offset.X) <= sight && MathF.Abs(offset.Y) <= sight)
            {
                return false;
            }
        }

        return true;
    }

    private bool HasRoom(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            ref readonly ScanAnchor anchor = ref anchors[entry.Anchor];
            if (anchor.Count < anchor.Budget && Vector2.DistanceSquared(anchor.Position, position) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    private ushort ResolveEliteVariant(ushort baseIndex, int level, in Conditions now, ref DeterministicRandom rng)
    {
        float eliteChance = !now.IsNight
            ? _config.DayEliteChance
            : now.IsBloodMoon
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

    private Entity Create(
        WorldSimulation world,
        Span<ScanAnchor> anchors,
        Vector2 position,
        ushort monsterIndex,
        float originDistance,
        bool nightOnly,
        bool isSeen,
        in Conditions now,
        ref DeterministicRandom rng)
    {
        MonsterDefinition pickedDef = _catalog.GetDefinition(monsterIndex);
        MonsterRanksConfig ranks = _config.Ranks;
        MonsterRank rolledRank = MonsterRankPolicy.RollRank(ranks, pickedDef.IsBoss, pickedDef.IsElite, originDistance, now.IsNight, rng.NextFloat());
        byte affixMask = MonsterRankPolicy.RollAffixes(ranks, rolledRank, ref rng);
        MonsterTraits traits = pickedDef.RareProc is { SpawnChance: > 0f } rareProc && rng.NextFloat() < rareProc.SpawnChance
            ? MonsterTraits.RareProc
            : MonsterTraits.None;
        ScaledMonsterStats baseStats = _scaling.Compute(originDistance, now.IsNight, pickedDef, now.IsBloodMoon);
        ScaledMonsterStats rankedStats = MonsterRankPolicy.ApplyRank(ranks, in baseStats, rolledRank);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyAffixes(ranks, in rankedStats, affixMask);
        MonsterBirth birth = new(monsterIndex, position, stats, _config.MonsterLayer, _config.TargetLayerMask)
        {
            Rank = rolledRank,
            AffixMask = affixMask,
            Traits = traits,
            IsSeen = isSeen,
        };
        Entity monster = MonsterFactory.Spawn(world, _catalog, in birth);

        _budgets.Pay(anchors, position);
        _monsters.Add(world, anchors, monster, pickedDef, position, world.Entities.GetHealth(monster).Max, nightOnly, now.Sight);
        return monster;
    }

    /// <summary>What a scan places by.</summary>
    /// <param name="Tick">The tick of the scan, which keys the rolls.</param>
    /// <param name="IsNight">Whether it is night.</param>
    /// <param name="IsBloodMoon">Whether it is a night under a Blood Moon.</param>
    /// <param name="Sight">Half extent, on each axis, of what a player sees.</param>
    public readonly record struct Conditions(ulong Tick, bool IsNight, bool IsBloodMoon, float Sight);
}
