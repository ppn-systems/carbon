// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;

namespace Carbon.App.Hud.Minimap.Markers;

/// <summary>
/// The mark of a keeper's lair: made where the keeper of the Root Fire is first seen, and kept. Allocates nothing once marked.
/// </summary>
internal static class KeeperSightings
{
    /// <summary>The distance in tiles within which a keeper seen again is the keeper of a lair already marked.</summary>
    public const int SameLairTiles = 96;

    /// <summary>Marks the lair of a keeper among <paramref name="entities"/> that has no mark yet.</summary>
    /// <returns><see langword="true"/> when a mark was made.</returns>
    public static bool Look(IReadOnlyList<RemoteEntityView> entities, float tileSize, ExploredChunks explored)
    {
        bool marked = false;
        for (int i = 0; i < entities.Count; i++)
        {
            RemoteEntityView entity = entities[i];
            if (entity.Kind != EntityKind.Monster || entity.ArchetypeId != RootFireKeeper.ArchetypeId)
            {
                continue;
            }

            float size = MathF.Max(1f, tileSize);
            int x = (int)MathF.Floor(entity.Position.X / size);
            int y = (int)MathF.Floor(entity.Position.Y / size);
            if (!IsMarked(explored.Landmarks, x, y))
            {
                marked |= explored.Mark(x, y, MapLandmarkKind.KeeperLair);
            }
        }

        return marked;
    }

    private static bool IsMarked(IReadOnlyList<MapLandmark> seen, int x, int y)
    {
        for (int i = 0; i < seen.Count; i++)
        {
            MapLandmark place = seen[i];
            if (place.Type == MapLandmarkKind.KeeperLair &&
                Math.Abs((long)place.TileX - x) <= SameLairTiles && Math.Abs((long)place.TileY - y) <= SameLairTiles)
            {
                return true;
            }
        }

        return false;
    }
}
