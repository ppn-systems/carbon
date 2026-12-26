// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Where art authored in <c>[0..32]</c> tile units lies in the ground: on one tile, mirrored or not, or over the
/// footprint of a structure, turned by quarter turns.
/// </summary>
internal readonly struct BakePlacement
{
    private const float TileUnits = 32f;

    private readonly Vector2 _origin;
    private readonly FootprintTurn _turn;
    private readonly bool _mirrorX;

    private BakePlacement(Vector2 origin, float tileSize, FootprintTurn turn, bool mirrorX, bool bends)
    {
        _origin = origin;
        _turn = turn;
        _mirrorX = mirrorX;
        this.Scale = tileSize / TileUnits;
        this.Bends = bends;
    }

    /// <summary>Gets the world units of one art unit.</summary>
    public float Scale { get; }

    /// <summary>Gets whether a shape that bends is marked to bend; what stands on a footprint does not.</summary>
    public bool Bends { get; }

    /// <summary>Places art on the tile whose corner is at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static BakePlacement OnTile(float x, float y, float tileSize, bool mirrorX) =>
        new(new Vector2(x, y), tileSize, default, mirrorX, bends: true);

    /// <summary>
    /// Places art authored over <paramref name="tilesWide"/> × <paramref name="tilesHigh"/> tiles at an anchor, turned by
    /// <paramref name="turns"/> clockwise quarter turns.
    /// </summary>
    public static BakePlacement OverFootprint(float x, float y, float tileSize, int tilesWide, int tilesHigh, int turns) =>
        new(new Vector2(x, y), tileSize, new FootprintTurn(tilesWide * TileUnits, tilesHigh * TileUnits, turns & 3), mirrorX: false, bends: false);

    /// <summary>Returns where the authored point <paramref name="authored"/> lies in the world.</summary>
    public Vector2 Map(Vector2 authored)
    {
        Vector2 r = _turn.Apply(_mirrorX ? new Vector2(TileUnits - authored.X, authored.Y) : authored);
        return new Vector2(_origin.X + (r.X * this.Scale), _origin.Y + (r.Y * this.Scale));
    }
}
