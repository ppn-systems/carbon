// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Spawning;

/// <summary>Where a monster may appear as the players stand: away from the safe zone and their views, and in an area with room.</summary>
internal sealed class SpawnClearance
{
    private readonly SpawningConfig _config;
    private readonly Vector2 _worldOrigin;
    private readonly AnchorIndex _index;

    /// <summary>Initializes a new instance of the <see cref="SpawnClearance"/> class.</summary>
    public SpawnClearance(SpawningConfig config, Vector2 worldOrigin, AnchorIndex index)
    {
        _config = config;
        _worldOrigin = worldOrigin;
        _index = index;
    }

    /// <summary>
    /// Whether a position is outside the safe zone and outside every player's view. While a newly entered player is filled,
    /// newly entered players keep only the first-fill distance, or nothing could appear around players who entered together.
    /// </summary>
    public bool IsClearOfPlayers(ReadOnlySpan<ScanAnchor> anchors, Vector2 position, bool firstFill, float sight)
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

    /// <summary>Whether a player whose area is not yet full is close enough to count a monster there.</summary>
    public bool HasRoom(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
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
}
