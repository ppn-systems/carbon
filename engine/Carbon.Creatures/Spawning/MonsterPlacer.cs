// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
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
    // Enough to find a lake that is there: most samples miss, and a miss reads one tile.
    private const int LakeAttempts = 96;

    private readonly MonsterCatalog _catalog;
    private readonly SpawningConfig _config;
    private readonly IGameplayEntropy _entropy;
    private readonly SpawnHabitats _habitats;
    private readonly SpawnClearance _clearance;
    private readonly MonsterBringer _bringer;

    /// <summary>Initializes a new instance of the <see cref="MonsterPlacer"/> class.</summary>
    public MonsterPlacer(
        MonsterCatalog catalog,
        SpawningConfig config,
        IGameplayEntropy entropy,
        SpawnHabitats habitats,
        SpawnClearance clearance,
        MonsterBringer bringer)
    {
        _catalog = catalog;
        _config = config;
        _entropy = entropy;
        _habitats = habitats;
        _clearance = clearance;
        _bringer = bringer;
    }

    /// <summary>
    /// Places up to <paramref name="allowed"/> monsters around one player, at the share <paramref name="fill"/> of what
    /// is missing, or all of them for a player who just entered.
    /// </summary>
    public void Fill(WorldSimulation world, Span<ScanAnchor> anchors, int a, int allowed, float fill, in SpawnConditions now)
    {
        ref ScanAnchor anchor = ref anchors[a];
        int missing = anchor.Budget - anchor.Count;
        DeterministicRandom rng = _entropy.KeyAt(now.Tick).CreateRandom(GameplayDomain.Spawn, (uint)anchor.Player.Id, now.Tick);

        // A fraction of a monster spawns by chance, so a nearly full area still fills.
        int wanted = anchor.IsFirstFill ? allowed : Math.Min((int)((missing * fill) + rng.NextFloat()), allowed);
        // The lakes are asked first: deep lava is a small part of the ground, and the land around it would fill the budget.
        int spawned = wanted > 0 && _config.LavaLake is { } lake ? this.FillLake(world, anchors, a, lake, in now, ref rng) : 0;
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
        WorldSimulation world, Span<ScanAnchor> anchors, ReadOnlySpan<Vector2> places, in SpawnConditions now, Span<Entity> called)
    {
        if (places.IsEmpty)
        {
            return 0;
        }

        DeterministicRandom rng = _entropy.KeyAt(now.Tick).CreateRandom(
            GameplayDomain.Spawn, ((ulong)BitConverter.SingleToUInt32Bits(places[0].X) << 32) | BitConverter.SingleToUInt32Bits(places[0].Y), now.Tick);
        int count = 0;
        for (int i = 0; i < called.Length && _bringer.HasWorldRoom; i++)
        {
            Vector2 position = places[i % places.Length];
            SpeciesSpawnTables.Table? table = _habitats.Mine(position);
            int level = _bringer.LevelAt(position, out float originDistance);
            if (table is not null &&
                table.TryPick(rng.NextFloat(), now.IsNight, now.IsBloodMoon, level, out ushort baseIndex, out bool nightOnly))
            {
                ushort monsterIndex = _bringer.ResolveEliteVariant(baseIndex, level, in now, ref rng);
                PickedMonster picked = new(position, monsterIndex, originDistance, NightOnly: nightOnly, IsSeen: true);
                called[count++] = _bringer.Create(world, anchors, in picked, in now, ref rng);
            }
        }

        return count;
    }

    // At most one a fill, and one to a lake or to a stretch of a long one.
    private int FillLake(
        WorldSimulation world, Span<ScanAnchor> anchors, int a, LavaLakeConfig lake, in SpawnConditions now, ref DeterministicRandom rng)
    {
        bool first = anchors[a].IsFirstFill;
        float min = first ? _config.FirstFillMinDistance : MathF.Min(now.Sight, _config.SpawnRadius);
        for (int attempt = 0; attempt < LakeAttempts; attempt++)
        {
            Vector2 position = Around(anchors[a].Position, min, _config.SpawnRadius, ref rng);
            if (_habitats.Lake(position, lake) is not { } table ||
                !_clearance.IsClearOfPlayers(anchors, position, first, now.Sight) ||
                _bringer.HasLurkerWithin(position, lake.ApartDistance))
            {
                continue;
            }

            int level = _bringer.LevelAt(position, out float originDistance);
            if (table.TryPick(rng.NextFloat(), now.IsNight, now.IsBloodMoon, level, out ushort index, out bool nightOnly))
            {
                PickedMonster picked = new(position, index, originDistance, NightOnly: nightOnly, IsSeen: false);
                _ = _bringer.Create(world, anchors, in picked, in now, ref rng);
                return 1;
            }
        }

        return 0;
    }

    // Uniform over the ring's area.
    private static Vector2 Around(Vector2 middle, float min, float max, ref DeterministicRandom rng)
    {
        float distance = MathF.Sqrt((min * min) + (rng.NextFloat() * ((max * max) - (min * min))));
        float angle = rng.NextFloat() * MathF.Tau;
        return middle + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
    }

    // Tries one position around the player and returns how many monsters appeared there: none, one or a pack.
    private int TrySpawnAround(WorldSimulation world, Span<ScanAnchor> anchors, int a, in SpawnConditions now, ref DeterministicRandom rng)
    {
        bool first = anchors[a].IsFirstFill;
        float min = first ? _config.FirstFillMinDistance : MathF.Min(now.Sight, _config.SpawnRadius);
        float max = _config.SpawnRadius;

        Vector2 position = Around(anchors[a].Position, min, max, ref rng);
        if (!_clearance.IsClearOfPlayers(anchors, position, first, now.Sight))
        {
            return 0;
        }

        if (!_habitats.TryFind(position, out bool isLand, out SpeciesSpawnTables.Table? table))
        {
            return 0;
        }

        // Level depends only on distance from the origin; monsters spawn only inside their level range (loot bands).
        int level = _bringer.LevelAt(position, out float originDistance);
        if (table is null ||
            !table.TryPick(rng.NextFloat(), now.IsNight, now.IsBloodMoon, level, out ushort baseIndex, out bool nightOnly))
        {
            return 0;
        }

        ushort monsterIndex = _bringer.ResolveEliteVariant(baseIndex, level, in now, ref rng);
        PickedMonster picked = new(position, monsterIndex, originDistance, NightOnly: nightOnly, IsSeen: false);
        _ = _bringer.Create(world, anchors, in picked, in now, ref rng);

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
            int mateLevel = _bringer.LevelAt(mate, out float mateOrigin);
            if (Vector2.DistanceSquared(mate, anchors[a].Position) > max * max ||
                !_clearance.IsClearOfPlayers(anchors, mate, first, now.Sight) ||
                !_clearance.HasRoom(anchors, mate) ||
                !baseDef.IsSpawnableAt(mateLevel) ||
                !_habitats.CanHold(mate, isLand, baseDef))
            {
                continue;
            }

            ushort mateIndex = _bringer.ResolveEliteVariant(baseIndex, mateLevel, in now, ref rng);
            PickedMonster follower = new(mate, mateIndex, mateOrigin, NightOnly: nightOnly, IsSeen: false);
            _ = _bringer.Create(world, anchors, in follower, in now, ref rng);
            spawned++;
        }

        return spawned;
    }
}
