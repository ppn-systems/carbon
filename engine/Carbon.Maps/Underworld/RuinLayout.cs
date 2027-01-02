// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Maps.Underworld;

/// <summary>One drawn layout of a ruin, read from rows of signs of odd size with the ruin's tile in the middle.</summary>
internal sealed class RuinLayout
{
    private readonly RuinPiece[] _pieces;
    private readonly RuinPiece[] _mirrored;
    private readonly bool[] _floor;

    public RuinLayout(params string[] rows)
    {
        this.HalfWidth = rows[0].Length / 2;
        this.HalfHeight = rows.Length / 2;
        List<RuinPiece> pieces = [];
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                char sign = rows[y][x];
                if (sign is '.' or ' ')
                {
                    continue;
                }

                // A small letter carries on the piece of the capital before it.
                int part = sign is 'g' or 'b' or 'l' ? pieces[^1].Part + 1 : 0;
                pieces.Add(new RuinPiece(x - this.HalfWidth, y - this.HalfHeight, KindOf(sign), part));
            }
        }

        _pieces = [.. pieces];
        this.Opening = (0, this.HalfHeight);
        _floor = FloorOf(rows);
        this.Focus = FocusOf(rows, this.HalfWidth, this.HalfHeight);

        // Positions are mirrored, pictures never: the anchor of a wide piece becomes what was its other end.
        _mirrored = new RuinPiece[_pieces.Length];
        for (int i = 0; i < _pieces.Length; i++)
        {
            RuinPiece piece = _pieces[i];
            _mirrored[i] = piece with { X = -piece.X, Part = WidthOf(piece.Kind) - 1 - piece.Part };
        }

        Array.Sort(_mirrored, static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
    }

    public int HalfWidth { get; }

    public int HalfHeight { get; }

    /// <summary>Gets the tile the floor runs towards, from the middle.</summary>
    public (int X, int Y) Focus { get; init; }

    /// <summary>Gets the tile of the opening, from the middle.</summary>
    public (int X, int Y) Opening { get; init; }

    /// <summary>Gets the side the building fell to.</summary>
    public RuinSide Fallen { get; init; } = RuinSide.East;

    public ReadOnlySpan<RuinPiece> Pieces(bool mirrored) => mirrored ? _mirrored : _pieces;

    /// <summary>Gets whether the tile, from the middle, lies within the plan's walls; a blank in the rows is outside.</summary>
    public bool HasFloor(int x, int y, bool mirrored)
    {
        int column = (mirrored ? -x : x) + this.HalfWidth;
        int row = y + this.HalfHeight;
        int width = (2 * this.HalfWidth) + 1;
        return column >= 0 && column < width && row >= 0 && row < (2 * this.HalfHeight) + 1 && _floor[(row * width) + column];
    }

    // Every sign lies on the floor but a blank, which is outside the walls.
    private static bool[] FloorOf(string[] rows)
    {
        int width = rows[0].Length;
        bool[] floor = new bool[width * rows.Length];
        for (int i = 0; i < floor.Length; i++)
        {
            floor[i] = rows[i / width][i % width] != ' ';
        }

        return floor;
    }

    // The fire: the middle of the hearth or of the bowl, else the campfire, else the middle of the plan.
    private static (int X, int Y) FocusOf(string[] rows, int halfWidth, int halfHeight)
    {
        for (int y = 0; y < rows.Length; y++)
        {
            int wide = rows[y].IndexOfAny(['G', 'B']);
            int fire = wide >= 0 ? wide + 1 : rows[y].IndexOf('c', StringComparison.Ordinal);
            if (fire >= 0)
            {
                return (fire - halfWidth, y - halfHeight);
            }
        }

        return default;
    }

    /// <summary>Gets how many tiles wide a piece of this kind is.</summary>
    public static int WidthOf(StructureKind kind) =>
        kind is StructureKind.HomeHearth or StructureKind.EmberBowl or StructureKind.MinersShelter ? 3 : 1;

    private static StructureKind KindOf(char sign) => sign switch
    {
        'W' => StructureKind.RuinedWall,
        'G' or 'g' => StructureKind.HomeHearth,
        'B' or 'b' => StructureKind.EmberBowl,
        'L' or 'l' => StructureKind.MinersShelter,
        'S' => StructureKind.RootColumn,
        'K' => StructureKind.KneelingFigure,
        'x' => StructureKind.LeftThing,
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
