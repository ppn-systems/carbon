// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks.Balloons;

/// <summary>
/// Says whether the ground at a spot can hold a moored balloon and its camp (ADR-187 D11): a flat dry pad, and ways out
/// of it on foot. Reads the pure terrain only.
/// </summary>
internal sealed class BalloonPadJudge(ITileSource tiles)
{
    /// <summary>Tiles of flat dry ground around the balloon in every direction.</summary>
    public const int PadReach = 3;

    // One must be able to walk off: this many of the eight straight ways stay walkable this far.
    private const int WayLength = 24;
    private const int WaysNeeded = 3;

    /// <summary>Gets whether the spot is fit.</summary>
    public bool Fits(int tileX, int tileY)
    {
        MapTile centre = tiles.SampleTile(tileX, tileY);
        return IsDryGround(centre) && this.IsFlat(tileX, tileY, centre.HeightLevel) && this.LeadsAway(tileX, tileY, centre.HeightLevel);
    }

    private static bool IsDryGround(in MapTile tile) =>
        !tile.IsSolid &&
        tile.Biome is not (BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.SkyAbyss or BiomeKind.Cavern);

    private bool IsFlat(int tileX, int tileY, byte level)
    {
        // Ring by ring from outside, where a spot that does not fit fails soonest.
        for (int ring = PadReach; ring >= 1; ring--)
        {
            for (int step = -ring; step < ring; step++)
            {
                if (!this.IsLevel(tileX + step, tileY - ring, level) ||
                    !this.IsLevel(tileX + ring, tileY + step, level) ||
                    !this.IsLevel(tileX - step, tileY + ring, level) ||
                    !this.IsLevel(tileX - ring, tileY - step, level))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsLevel(int tileX, int tileY, byte level)
    {
        MapTile tile = tiles.SampleTile(tileX, tileY);
        return tile.HeightLevel == level && IsDryGround(tile);
    }

    private bool LeadsAway(int tileX, int tileY, byte level)
    {
        int ways = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && this.IsWalkable(tileX, tileY, dx, dy, level))
                {
                    ways++;
                }
            }
        }

        return ways >= WaysNeeded;
    }

    // A step climbs or drops at most one level, as a hero does without a bridge or a ladder.
    private bool IsWalkable(int tileX, int tileY, int dx, int dy, byte level)
    {
        int last = level;
        for (int step = PadReach + 1; step <= WayLength; step++)
        {
            MapTile tile = tiles.SampleTile(tileX + (dx * step), tileY + (dy * step));
            if (!IsDryGround(tile) || System.Math.Abs(tile.HeightLevel - last) > 1)
            {
                return false;
            }

            last = tile.HeightLevel;
        }

        return true;
    }
}
