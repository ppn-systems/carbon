// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>One drawn layout of a ruin, read from rows of signs of odd size with the ruin's tile in the middle.</summary>
internal sealed class RuinLayout
{
    private readonly RuinPiece[] _pieces;

    public RuinLayout(params string[] rows)
    {
        this.HalfWidth = rows[0].Length / 2;
        this.HalfHeight = rows.Length / 2;
        List<RuinPiece> pieces = [];
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] != '.')
                {
                    pieces.Add(new RuinPiece(x - this.HalfWidth, y - this.HalfHeight, KindOf(rows[y][x])));
                }
            }
        }

        _pieces = [.. pieces];
    }

    public int HalfWidth { get; }

    public int HalfHeight { get; }

    public ReadOnlySpan<RuinPiece> Pieces => _pieces;

    private static StructureKind KindOf(char sign) => sign switch
    {
        'W' => StructureKind.RuinedWall,
        'u' => StructureKind.Rubble,
        'R' => StructureKind.RunedStone,
        'H' => StructureKind.OldChest,
        'M' => StructureKind.MinerCache,
        'C' => StructureKind.SupplyCrates,
        'c' => StructureKind.Campfire,
        't' => StructureKind.WoodTable,
        'h' => StructureKind.Chair,
        's' => StructureKind.WoodShelf,
        'r' => StructureKind.RugSmall,
        'v' => StructureKind.FlowerVase,
        'p' => StructureKind.RoofPillar,
        'A' => StructureKind.AltarSlab,
        'T' => StructureKind.StandingTorch,
        _ => throw new ArgumentException($"Unknown ruin sign '{sign}'.", nameof(sign)),
    };
}
