// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets;

/// <summary>A warning pet points at the nearest monster, a prospecting one at the nearest ore (ADR-104 D4).</summary>
internal sealed class PetLookout
{
    private readonly Entity[] _scratch = new Entity[32];
    private readonly WorldSimulation _simulation;
    private readonly LivingMonsters _monsters;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly uint _monsterLayer;

    public PetLookout(WorldSimulation simulation, LivingMonsters monsters, ChunkWorld2D chunkWorld, float tileSize, uint monsterLayer)
    {
        _simulation = simulation;
        _monsters = monsters;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
    }

    public void WarnLocked(PetNews news, Vector2 ownerPosition) => this.Point(news, this.NearestMonster(ownerPosition));

    public void ProspectLocked(PetNews news, Vector2 ownerPosition) => this.Point(news, this.NearestOre(ownerPosition));

    // A hint that only drifted within a tile is the same hint.
    private void Point(PetNews news, Vector2? hint)
    {
        bool same = hint is { } next && news.Hint is { } last
            ? Vector2.DistanceSquared(next, last) <= _tileSize * _tileSize
            : hint is null && news.Hint is null;
        if (!same)
        {
            news.Point(hint);
        }
    }

    private Vector2? NearestMonster(Vector2 from)
    {
        _simulation.Overlaps.Circle(from, PetHabits.WarnTiles * _tileSize, _scratch, out int count, _monsterLayer);
        Vector2? best = null;
        float bestSq = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (!_monsters.Includes(_scratch[i]))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(_scratch[i]).Position;
            float distanceSq = Vector2.DistanceSquared(from, position);
            if (distanceSq < bestSq)
            {
                (best, bestSq) = (position, distanceSq);
            }
        }

        return best;
    }

    private Vector2? NearestOre(Vector2 from)
    {
        int centerX = (int)MathF.Floor(from.X / _tileSize);
        int centerY = (int)MathF.Floor(from.Y / _tileSize);
        Vector2? best = null;
        int bestSq = int.MaxValue;
        for (int dy = -PetHabits.ProspectTiles; dy <= PetHabits.ProspectTiles; dy++)
        {
            for (int dx = -PetHabits.ProspectTiles; dx <= PetHabits.ProspectTiles; dx++)
            {
                int distanceSq = (dx * dx) + (dy * dy);
                if (distanceSq < bestSq && _chunkWorld.Props.TryPeekPropAt(centerX + dx, centerY + dy, out MapProp prop) && IsOre(prop.Type))
                {
                    bestSq = distanceSq;
                    best = new Vector2((centerX + dx + 0.5f) * _tileSize, (centerY + dy + 0.5f) * _tileSize);
                }
            }
        }

        return best;
    }

    private static bool IsOre(MapPropKind prop) => prop is >= MapPropKind.CopperVein and <= MapPropKind.CrystalCluster;
}
