// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// How one lighthouse lies (ADR-210 D2): where its pier starts, which way it runs out, how long it is and on which side
/// of it the tower stands. Offsets are told along the pier, <c>u</c> tiles seaward of its first tile, and across it,
/// <c>v</c> tiles from that tile; the pier itself is <c>v</c> 0 and 1.
/// </summary>
/// <param name="FootX">Tile X of the first tile of the pier, on the sand.</param>
/// <param name="FootY">Tile Y of it.</param>
/// <param name="Way">The way out to sea: 0 north, 1 east, 2 south, 3 west.</param>
/// <param name="Length">How many tiles the pier runs.</param>
/// <param name="TowerAside">Whether the tower stands on the side of growing <c>v</c>.</param>
public readonly record struct LighthousePlan(int FootX, int FootY, int Way, int Length, bool TowerAside)
{
    /// <summary>The shortest and the longest pier.</summary>
    public const int ShortestPier = 8;

    /// <summary>The longest pier.</summary>
    public const int LongestPier = 14;

    /// <summary>How far the wide head of a pier runs back from its end, and how far it stands out on each side.</summary>
    public const int HeadLength = 3;

    /// <summary>How many tiles at the end of a pier stand in water a boat floats on.</summary>
    public const int AfloatTiles = 4;

    /// <summary>How far the head stands out on each side.</summary>
    public const int HeadAside = 1;

    /// <summary>Tiles of the tower's foot, west to east and north to south.</summary>
    public const int TowerWidth = 3;

    /// <summary>Tiles of the tower's foot from north to south.</summary>
    public const int TowerDepth = 2;

    /// <summary>Gets whether the pier runs north or south.</summary>
    public bool RunsNorthSouth => (this.Way & 1) == 0;

    /// <summary>Gets the tile the old angler stands on, on the head of the pier.</summary>
    public (int X, int Y) Angler => this.At(this.Length - 2, 1);

    /// <summary>Gets the post the boats tie up at, on the corner of the pier's end; it carries the lamp.</summary>
    public (int X, int Y) Post => this.At(this.Length - 1, -HeadAside);

    /// <summary>Gets the barrels of the day's catch, on the other corner of the head.</summary>
    public (int X, int Y) Barrels => this.At(this.Length - HeadLength, -HeadAside);

    /// <summary>Gets the west tile of the rack the net dries on, ashore across the pier from the tower.</summary>
    public (int X, int Y) Net
    {
        get
        {
            (int x, int y) = this.At(-2, this.TowerAside ? -3 : 4);
            return (x - (this.RunsNorthSouth ? 0 : 1), y);
        }
    }

    /// <summary>Gets the north-west tile of the tower's foot.</summary>
    public (int X, int Y) Tower
    {
        get
        {
            (int x, int y) = this.At(-5, this.TowerAside ? 5 : -4);
            return (x - (TowerWidth / 2), y - (TowerDepth / 2));
        }
    }

    /// <summary>Gets the tile <paramref name="u"/> tiles out along the pier and <paramref name="v"/> across it.</summary>
    public (int X, int Y) At(int u, int v) => this.Way switch
    {
        0 => (this.FootX + v, this.FootY - u),
        1 => (this.FootX + u, this.FootY + v),
        2 => (this.FootX + v, this.FootY + u),
        _ => (this.FootX - u, this.FootY + v),
    };

    /// <summary>Gets how many tiles a tile lies seaward of the pier's first; less than one is the landward side.</summary>
    public int Seaward(int tileX, int tileY) => this.Way switch
    {
        0 => this.FootY - tileY,
        1 => tileX - this.FootX,
        2 => tileY - this.FootY,
        _ => this.FootX - tileX,
    };

    /// <summary>Gets whether the pier has a plank at this offset.</summary>
    public bool IsDeck(int u, int v) =>
        u >= 0 && u < this.Length &&
        (v is 0 or 1 || (u >= this.Length - HeadLength && v >= -HeadAside && v <= 1 + HeadAside));

    /// <summary>Appends every piece: the planks, then what stands on them and ashore.</summary>
    public void Expand(List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        (int X, int Y) post = this.Post;
        (int X, int Y) barrels = this.Barrels;
        for (int u = 0; u < this.Length; u++)
        {
            for (int v = -HeadAside; v <= 1 + HeadAside; v++)
            {
                if (!this.IsDeck(u, v))
                {
                    continue;
                }

                (int x, int y) = this.At(u, v);
                if ((x, y) != post && (x, y) != barrels)
                {
                    output.Add(new VillagePlacement(x, y, StructureKind.PierDeck, StructureRotation.North, x, y, StructureKind.None));
                }
            }
        }

        Stand(output, StructureKind.MooringPost, post, 1, 1, StructureKind.PierDeck);
        Stand(output, StructureKind.FishBarrels, barrels, 1, 1, StructureKind.PierDeck);
        Stand(output, StructureKind.DryingNet, this.Net, 2, 1, StructureKind.None);
        Stand(output, StructureKind.Lighthouse, this.Tower, TowerWidth, TowerDepth, StructureKind.None);
    }

    private static void Stand(
        List<VillagePlacement> output, StructureKind type, (int X, int Y) anchor, int width, int depth, StructureKind beneath)
    {
        for (int y = 0; y < depth; y++)
        {
            for (int x = 0; x < width; x++)
            {
                output.Add(new VillagePlacement(anchor.X + x, anchor.Y + y, type, StructureRotation.North, anchor.X, anchor.Y, beneath));
            }
        }
    }
}
