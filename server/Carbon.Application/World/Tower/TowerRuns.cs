// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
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
                entry = new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize);
                return true;
            }
        }

        entry = default;
        return false;
    }

    public void Free(TowerRun run) => _runs[run.Arena] = null;

    public bool TryGetArenaAt(Vector2 position, out int arena) =>
        TowerArenaLayout.TryGetArena((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize), out arena);
}
