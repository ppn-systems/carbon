// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns;

/// <summary>One floor tile of a pocket, as the placers of its props see it.</summary>
/// <param name="LocalX">Tile across the pocket.</param>
/// <param name="LocalY">Tile down the pocket.</param>
/// <param name="WorldX">World tile X.</param>
/// <param name="WorldY">World tile Y.</param>
/// <param name="NearWall">Whether rock is within two tiles.</param>
/// <param name="Chamber">The chamber the tile is of.</param>
internal readonly record struct CavernSpot(
    int LocalX, int LocalY, int WorldX, int WorldY, bool NearWall, CavernChamberKind Chamber)
{
    public int DistanceSqFromLadder
    {
        get
        {
            int dx = this.LocalX - CavernPocketPlan.HalfExtent;
            int dy = this.LocalY - CavernPocketPlan.HalfExtent;
            return (dx * dx) + (dy * dy);
        }
    }

    public bool IsHallOrGrotto => this.Chamber is CavernChamberKind.GrandHall or CavernChamberKind.MidGrotto;
}

/// <summary>Where a prop of a tile stands and how large it is drawn.</summary>
internal readonly record struct CavernStance(float X, float Y, float Scale)
{
    public static CavernStance Draw(in CavernSpot spot, float tileSize, ref DeterministicRandom rng)
    {
        float ox = rng.NextFloat(tileSize * 0.28f, tileSize * 0.72f);
        float oy = rng.NextFloat(tileSize * 0.28f, tileSize * 0.72f);
        float scale = rng.NextFloat(0.92f, 1.15f);
        return new CavernStance((spot.WorldX * tileSize) + ox, (spot.WorldY * tileSize) + oy, scale);
    }

    public CavernPropEntry Put(in CavernSpot spot, MapPropKind kind, bool isSolid) =>
        CavernPropLook.Of(kind).Put(spot.WorldX, spot.WorldY, kind, this.X, this.Y, this.Scale, isSolid);
}
