// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Audio.Environment;

/// <summary>
/// Remembers how the doors near the hero stood at the last look and answers with those that moved since. A door that
/// comes into reach, leaves it, is built or is broken did not move, and neither did any door at the first look in a
/// world. A door held open is open. Allocation-free after construction.
/// </summary>
public sealed class DoorSounds
{
    /// <summary>Tiles around the hero in which a door is heard.</summary>
    public const int RadiusTiles = 4;

    private const int Capacity = ((2 * RadiusTiles) + 1) * ((2 * RadiusTiles) + 1);

    private readonly DoorMove[] _moved = new DoorMove[Capacity];
    private (int X, int Y, bool Open)[] _before = new (int X, int Y, bool Open)[Capacity];
    private (int X, int Y, bool Open)[] _now = new (int X, int Y, bool Open)[Capacity];
    private int _beforeCount;
    private string _worldId = string.Empty;

    /// <summary>Looks at the doors around the hero.</summary>
    /// <param name="buildings">Structures of the world.</param>
    /// <param name="heroTileX">Hero tile X.</param>
    /// <param name="heroTileY">Hero tile Y.</param>
    /// <param name="tileSize">Size of a tile in world pixels.</param>
    /// <param name="worldId">The world the hero is in.</param>
    /// <returns>The doors that moved, valid until the next look.</returns>
    public ReadOnlyMemory<DoorMove> Look(BuildingGrid buildings, int heroTileX, int heroTileY, float tileSize, string worldId)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        if (!string.Equals(worldId, _worldId, StringComparison.Ordinal))
        {
            _worldId = worldId;
            _beforeCount = 0;
        }

        int count = 0;
        int moved = 0;
        for (int y = heroTileY - RadiusTiles; y <= heroTileY + RadiusTiles; y++)
        {
            for (int x = heroTileX - RadiusTiles; x <= heroTileX + RadiusTiles; x++)
            {
                if (!buildings.TryGetStructure(x, y, out StructureTile door) || door.Category != StructureCategory.Door || door.IsDestroyed)
                {
                    continue;
                }

                bool open = door.DoorState != DoorState.Closed;
                _now[count++] = (x, y, open);
                if (this.StoodOtherwise(x, y, open))
                {
                    _moved[moved++] = new DoorMove(new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize), open);
                }
            }
        }

        (_before, _now) = (_now, _before);
        _beforeCount = count;
        return _moved.AsMemory(0, moved);
    }

    private bool StoodOtherwise(int x, int y, bool open)
    {
        for (int i = 0; i < _beforeCount; i++)
        {
            if (_before[i].X == x && _before[i].Y == y)
            {
                return _before[i].Open != open;
            }
        }

        return false;
    }
}
