// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Tower;

namespace Carbon.Application.World.Tower;

/// <summary>Which run holds which arena. Call under the tower world's lock.</summary>
internal sealed class TowerRuns(float tileSize)
{
    private readonly TowerRun?[] _runs = new TowerRun?[TowerArenaLayout.ArenaCount];

    public int Count => _runs.Length;

    public TowerRun? this[int arena] => _runs[arena];

    public TowerRun? Find(Guid characterId)
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i] is { } run && run.CharacterId == characterId)
            {
                return run;
            }
        }

        return null;
    }

    /// <summary>Takes a free arena for a climber who has not arrived yet.</summary>
    public bool TryTake(Guid characterId, int floor, out Vector2 entry)
    {
        for (int arena = 0; arena < _runs.Length; arena++)
        {
            if (_runs[arena] is null)
            {
                _runs[arena] = new TowerRun(characterId, arena, floor);
                (int x, int y) = TowerArenaLayout.GetEntryTile(arena);
                entry = TileSpace.Middle(x, y, tileSize);
                return true;
            }
        }

        entry = default;
        return false;
    }

    public void Free(TowerRun run) => _runs[run.Arena] = null;

    public bool TryGetArenaAt(Vector2 position, out int arena) =>
        TowerArenaLayout.TryGetArena(TileSpace.TileOf(position.X, tileSize), TileSpace.TileOf(position.Y, tileSize), out arena);
}
