// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Rendering.Rigs;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Where art authored in <c>[0..32]</c> tile units lies in the ground: on one tile, mirrored or not, or over the
/// footprint of a structure, turned by quarter turns.
/// </summary>
internal readonly struct BakePlacement
{
    private const float TileUnits = 32f;

    // The placement as one affine map, so a point costs no branch: offset + along X * x + along Y * y.
    private readonly Vector2 _offset;
    private readonly Vector2 _alongX;
    private readonly Vector2 _alongY;

    private BakePlacement(Vector2 origin, float tileSize, FootprintTurn turn, bool mirrorX, bool bends, bool inWind)
    {
        float scale = tileSize / TileUnits;
        Vector2 zero = turn.Apply(new Vector2(mirrorX ? TileUnits : 0f, 0f));
        _offset = origin + (zero * scale);
        _alongX = (turn.Apply(new Vector2(mirrorX ? TileUnits - 1f : 1f, 0f)) - zero) * scale;
        _alongY = (turn.Apply(new Vector2(mirrorX ? TileUnits : 0f, 1f)) - zero) * scale;
        this.Scale = scale;
        this.Bends = bends;
        this.InWind = inWind;
    }

    /// <summary>Gets the world units of one art unit.</summary>
    public float Scale { get; }

    /// <summary>Gets whether a shape that bends is marked to bend; what stands on a footprint does not.</summary>
    public bool Bends { get; }

    /// <summary>Gets whether the wind reaches what is placed here, so that a shape that hangs is marked to hang.</summary>
    public bool InWind { get; }

    /// <summary>Places art on the tile whose corner is at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static BakePlacement OnTile(float x, float y, float tileSize, bool mirrorX, bool inWind = false) =>
        new(new Vector2(x, y), tileSize, default, mirrorX, bends: true, inWind);

    /// <summary>
    /// Places art authored over <paramref name="tilesWide"/> × <paramref name="tilesHigh"/> tiles at an anchor, turned by
    /// <paramref name="turns"/> clockwise quarter turns.
    /// </summary>
    public static BakePlacement OverFootprint(float x, float y, float tileSize, int tilesWide, int tilesHigh, int turns, bool inWind = false)
    {
        FootprintTurn turn = new(tilesWide * TileUnits, tilesHigh * TileUnits, turns & 3);
        return new BakePlacement(new Vector2(x, y), tileSize, turn, mirrorX: false, bends: false, inWind);
    }

    /// <summary>Returns where the authored point <paramref name="authored"/> lies in the world.</summary>
    public Vector2 Map(Vector2 authored) => _offset + this.Turn(authored);

    /// <summary>Returns how far in the world the authored offset <paramref name="authored"/> reaches.</summary>
    public Vector2 Turn(Vector2 authored) => (_alongX * authored.X) + (_alongY * authored.Y);
}
