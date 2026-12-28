// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// One drawn layout of an outpost, read from rows of signs with the banner in the middle. <c>X</c> the banner, <c>L</c>
/// the leader, <c>g</c> a guard, <c>H</c>
/// the hidden chest, <c>.</c> open ground.
/// </summary>
public sealed class OutpostLayout
{
    private readonly OutpostSpot[] _pieces;
    private readonly OutpostSpot[] _guards;

    internal OutpostLayout(params string[] rows)
    {
        List<OutpostSpot> pieces = [];
        List<OutpostSpot> guards = [];
        int middle = rows.Length / 2;
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                char sign = rows[y][x];
                int dx = x - middle;
                int dy = y - middle;
                if (sign == 'L')
                {
                    this.Leader = new OutpostSpot(dx, dy, StructureKind.None);
                }
                else if (sign == 'H')
                {
                    this.Chest = new OutpostSpot(dx, dy, StructureKind.OldChest);
                }
                else if (sign == 'g')
                {
                    guards.Add(new OutpostSpot(dx, dy, StructureKind.None));
                }
                else if (sign != '.')
                {
                    pieces.Add(new OutpostSpot(dx, dy, PieceOf(sign)));
                }
            }
        }

        this.Reach = middle;
        _pieces = [.. pieces];
        _guards = [.. guards];
    }

    /// <summary>Gets the tiles from the banner to the layout's edge.</summary>
    public int Reach { get; }

    /// <summary>Gets the pieces, the banner among them.</summary>
    public ReadOnlySpan<OutpostSpot> Pieces => _pieces;

    /// <summary>Gets where the guards stand.</summary>
    public ReadOnlySpan<OutpostSpot> Guards => _guards;

    /// <summary>Gets where the leader stands.</summary>
    public OutpostSpot Leader { get; }

    /// <summary>Gets where the old chest lies hidden until the banner falls (ADR-205 D9).</summary>
    public OutpostSpot Chest { get; }

    /// <summary>Turns and mirrors an offset as <see cref="OutpostSite.Orientation"/> says.</summary>
    public static (int X, int Y) Orient(int x, int y, byte orientation)
    {
        if ((orientation & 4) != 0)
        {
            x = -x;
        }

        return (orientation & 3) switch
        {
            1 => (-y, x),
            2 => (-x, -y),
            3 => (y, -x),
            _ => (x, y),
        };
    }

    private static StructureKind PieceOf(char sign) => sign switch
    {
        'X' => StructureKind.WarBanner,
        'S' => StructureKind.SharpStake,
        'T' => StructureKind.GnollTent,
        'C' => StructureKind.SupplyCrates,
        'c' => StructureKind.Campfire,
        't' => StructureKind.StandingTorch,
        'W' => StructureKind.RuinedWall,
        'u' => StructureKind.Rubble,
        'p' => StructureKind.RoofPillar,
        'R' => StructureKind.RunedStone,
        'A' => StructureKind.AltarSlab,
        _ => throw new ArgumentException($"Unknown outpost sign '{sign}'.", nameof(sign)),
    };
}
