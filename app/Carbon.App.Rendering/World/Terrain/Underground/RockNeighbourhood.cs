// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>Which tiles around the one being baked are solid rock or lava, read from the chunk's tiles and their border.</summary>
internal readonly struct RockNeighbourhood(ChunkGroundSampler tiles, int lx, int ly)
{
    /// <summary>Gets the neighbourhood of the tile this far south.</summary>
    public RockNeighbourhood South(int rows) => new(tiles, lx, ly + rows);

    /// <summary>Gets whether the tile this far east and south of the one baked is rock.</summary>
    public bool Rock(int dx, int dy) => CavernRock.IsRock(in tiles.Tile(lx + dx, ly + dy));

    /// <summary>Gets whether the tile this far east and south of the one baked is lava.</summary>
    public bool Lava(int dx, int dy) => BiomeLand.IsLava(in tiles.Tile(lx + dx, ly + dy));

    /// <summary>
    /// Gets how deep in the rock the tile this far off lies: 1 beside a floor, 2 one further, 3 where nothing shows.
    /// </summary>
    public int Depth(int dx = 0, int dy = 0)
    {
        for (int ring = 1; ring <= 2; ring++)
        {
            for (int i = -ring; i <= ring; i++)
            {
                if (!this.Rock(dx + i, dy - ring) || !this.Rock(dx + i, dy + ring) ||
                    !this.Rock(dx - ring, dy + i) || !this.Rock(dx + ring, dy + i))
                {
                    return ring;
                }
            }
        }

        return 3;
    }
}
