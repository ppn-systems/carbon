// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

public sealed partial class MonsterSpawnerSystem
{
    // Fills what each player's area is missing (ADR-118 D1-D3).
    private void Populate(WorldSimulation world, Span<ScanAnchor> anchors, ulong now, uint elapsed)
    {
        float fill = 1f - MathF.Pow(0.5f, elapsed / (float)_config.FillHalfTicks);
        this.ShareBudgets(anchors);
        this.SettleDebts(world, anchors, now, elapsed);
        for (int a = 0; a < anchors.Length; a++)
        {
            this.Fill(world, anchors, a, fill, now);
        }
    }

    // A budget for every player, more where they stand together, and all of them scaled by one factor when the world
    // total does not cover what they ask for, so nobody is served before anybody else (ADR-118 D9).
    private void ShareBudgets(Span<ScanAnchor> anchors)
    {
        int baseBudget = this.GetBudget();
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        float share = _config.GroupBudgetShare;
        float asked = 0f; // monsters all areas want together: a shared area is counted once, not once per player in it

        for (int a = 0; a < anchors.Length; a++)
        {
            ref ScanAnchor anchor = ref anchors[a];
            int others = 0;
            foreach (ref readonly AnchorIndex.Entry entry in _index.Around(anchor.Position))
            {
                if (entry.Anchor != a && Vector2.DistanceSquared(entry.Position, anchor.Position) <= radiusSq)
                {
                    others++;
                }
            }

            anchor.GroupMultiplier = MathF.Min(1f + (share * others), _config.GroupBudgetMaxMultiplier);
            asked += baseBudget * anchor.GroupMultiplier / (1 + others);
        }

        float factor = _config.WorldBudget > 0 && asked > _config.WorldBudget ? _config.WorldBudget / asked : 1f;
        for (int a = 0; a < anchors.Length; a++)
        {
            ref ScanAnchor anchor = ref anchors[a];
            anchor.Budget = (int)MathF.Round(baseBudget * anchor.GroupMultiplier * factor);
            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, _anchorEntities[a]);
            state.Budget = anchor.Budget;
            state.IsOver = factor < 1f && anchor.Count > anchor.Budget;
        }
    }

    private void SettleDebts(WorldSimulation world, ReadOnlySpan<ScanAnchor> anchors, ulong now, uint elapsed)
    {
        int tickRate = world.Clock.TickRate;
        float refill = _config.RefillPerMinute * elapsed / (60f * tickRate);
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        for (int a = 0; a < anchors.Length; a++)
        {
            ref readonly ScanAnchor anchor = ref anchors[a];
            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, _anchorEntities[a]);
            if (state.Debt > 0 && Vector2.DistanceSquared(state.Ground, anchor.Position) > radiusSq)
            {
                this.Remember(in state, now);
                state.Debt = 0;
            }

            if (state.Debt == 0 && _departed.Count > 0)
            {
                this.TakeOverDebt(ref state, anchor.Position, tickRate, now);
            }

            state.Debt = Math.Min(state.Debt, anchor.Budget);
            state.Tokens = MathF.Min(_config.RefillBurst * anchor.GroupMultiplier, state.Tokens + (refill * anchor.GroupMultiplier));
        }
    }

    private void Fill(WorldSimulation world, Span<ScanAnchor> anchors, int a, float fill, ulong now)
    {
        ref ScanAnchor anchor = ref anchors[a];
        int missing = anchor.Budget - anchor.Count;
        if (missing <= 0)
        {
            return;
        }

        // What was never killed comes at the fill pace; a replacement needs a token as well.
        ref readonly PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, _anchorEntities[a]);
        int allowed = Math.Max(0, missing - state.Debt) + Math.Max(0, Math.Min(Math.Min(state.Debt, (int)state.Tokens), missing));
        if (allowed <= 0)
        {
            return;
        }

        DeterministicRandom rng = _entropy.KeyAt(now).CreateRandom(GameplayDomain.Spawn, anchor.Id, now);

        // A fraction of a monster spawns by chance, so a nearly full area still fills.
        int wanted = anchor.IsFirstFill ? allowed : Math.Min((int)((missing * fill) + rng.NextFloat()), allowed);
        int spawned = 0;
        for (int attempt = wanted * _config.PlacementAttempts; attempt > 0 && spawned < wanted && anchor.Count < anchor.Budget; attempt--)
        {
            spawned += this.TrySpawnAround(world, anchors, a, ref rng);
        }
    }

    // A new monster is a replacement for every player around it who is missing no more than they are owed.
    private void PayDebts(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            ref readonly ScanAnchor anchor = ref anchors[entry.Anchor];
            if (Vector2.DistanceSquared(anchor.Position, position) > radiusSq)
            {
                continue;
            }

            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, _anchorEntities[entry.Anchor]);
            if (state.Debt > 0 && anchor.Budget - anchor.Count <= state.Debt)
            {
                state.Debt--;
                state.Tokens -= 1f; // a pack may overdraw: the next refills pay for it
            }
        }
    }

    // Tries one position around the player and returns how many monsters appeared there: none, one or a pack.
    private int TrySpawnAround(WorldSimulation world, Span<ScanAnchor> anchors, int a, ref DeterministicRandom rng)
    {
        bool first = anchors[a].IsFirstFill;
        float min = first ? _config.FirstFillMinDistance : MathF.Min(this.ViewHalfExtent, _config.SpawnRadius);
        float max = _config.SpawnRadius;

        // Uniform over the ring's area.
        float distance = MathF.Sqrt((min * min) + (rng.NextFloat() * ((max * max) - (min * min))));
        float angle = rng.NextFloat() * MathF.Tau;
        Vector2 position = anchors[a].Position + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
        if (!this.IsClearOfPlayers(anchors, position, first))
        {
            return 0;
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
            return 0;
        }

        // Level depends only on distance from the origin; monsters spawn only inside their level range (loot bands).
        float originDistance = Vector2.Distance(position, _worldOrigin);
        int level = (int)MathF.Floor(_scaling.EvaluateLevel(originDistance, out _));
        bool isNight = this.IsNight;
        if (table is null ||
            !table.TryPick(rng.NextFloat(), isNight, isNight && this.IsBloodMoon, level, out ushort baseIndex, out bool nightOnly))
        {
            return 0;
        }

        ushort monsterIndex = this.ResolveEliteVariant(baseIndex, level, isNight, ref rng);
        this.SpawnTracked(world, anchors, position, monsterIndex, originDistance, nightOnly, ref rng);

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
            int mateLevel = (int)MathF.Floor(_scaling.EvaluateLevel(mateOrigin, out _));
            if (Vector2.DistanceSquared(mate, anchors[a].Position) > max * max ||
                !this.IsClearOfPlayers(anchors, mate, first) ||
                !this.HasRoom(anchors, mate) ||
                !baseDef.IsSpawnableAt(mateLevel) ||
                !this.CanHold(mate, isLand, baseDef))
            {
                continue;
            }

            ushort mateIndex = this.ResolveEliteVariant(baseIndex, mateLevel, isNight, ref rng);
            this.SpawnTracked(world, anchors, mate, mateIndex, mateOrigin, nightOnly, ref rng);
            spawned++;
        }

        return spawned;
    }

    private bool CanHold(Vector2 position, bool isLand, MonsterDefinition def) => isLand
        ? _surface.TrySampleSpawnBiome(position, out _)
        : _surface.TrySampleSpawnWater(position, out WaterDepthTier tier) && def.Habitat is { } habitat && habitat.Contains(tier);

    // Outside the safe zone and outside every player's view. While a newly entered player is filled, newly entered
    // players keep only the first-fill distance, or nothing could appear around players who entered together.
    private bool IsClearOfPlayers(ReadOnlySpan<ScanAnchor> anchors, Vector2 position, bool firstFill)
    {
        if (Vector2.DistanceSquared(position, _worldOrigin) < _config.SafeZoneRadius * _config.SafeZoneRadius)
        {
            return false;
        }

        float sight = this.ViewHalfExtent;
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

    private void SpawnTracked(
        WorldSimulation world,
        Span<ScanAnchor> anchors,
        Vector2 position,
        ushort monsterIndex,
        float originDistance,
        bool nightOnly,
        ref DeterministicRandom rng)
    {
        bool isNight = this.IsNight;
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
            rolledRank,
            affixMask,
            traits);

        TrackedMonster tracked = new()
        {
            Entity = monster,
            Position = position,
            Health = stats.MaxHealth,
            NightOnly = nightOnly,
            Notice = this.NoticeRange(pickedDef),
        };
        this.PayDebts(anchors, position);
        if (!this.Tally(anchors, position, 1, this.ViewHalfExtent + tracked.Notice, out _).Near)
        {
            Rest(world, ref tracked);
        }
        _tracked.Add(tracked);
    }
}
