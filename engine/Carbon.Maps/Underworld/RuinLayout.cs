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
    private readonly RuinPiece[] _walls;
    private readonly RuinPiece[] _mirroredWalls;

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
                if (sign == '.')
                {
                    continue;
                }

                // A small letter carries on the piece of the capital before it.
                int part = sign is 'g' or 'b' or 'l' ? pieces[^1].Part + 1 : 0;
                pieces.Add(new RuinPiece(x - this.HalfWidth, y - this.HalfHeight, KindOf(sign), part));
            }
        }

        _pieces = [.. pieces];

        // Positions are mirrored, pictures never: the anchor of a wide piece becomes what was its other end.
        _mirrored = new RuinPiece[_pieces.Length];
        for (int i = 0; i < _pieces.Length; i++)
        {
            RuinPiece piece = _pieces[i];
            _mirrored[i] = piece with { X = -piece.X, Part = WidthOf(piece.Kind) - 1 - piece.Part };
        }

        Array.Sort(_mirrored, static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        _walls = RoundTheMiddle(_pieces);
        _mirroredWalls = RoundTheMiddle(_mirrored);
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

    /// <summary>
    /// Gets the walls in the order they are met going once round the middle. For a layout whose walls are one ring, as a
    /// great temple's are, neighbours here are neighbours in the ring.
    /// </summary>
    public ReadOnlySpan<RuinPiece> Walls(bool mirrored) => mirrored ? _mirroredWalls : _walls;

    /// <summary>Gets how many tiles wide a piece of this kind is.</summary>
    public static int WidthOf(StructureKind kind) =>
        kind is StructureKind.HomeHearth or StructureKind.EmberBowl or StructureKind.MinersShelter ? 3 : 1;

    // Whole numbers throughout, so client and server order a ring alike.
    private static RuinPiece[] RoundTheMiddle(RuinPiece[] pieces)
    {
        RuinPiece[] walls = Array.FindAll(pieces, static piece => piece.Kind == StructureKind.RuinedWall);
        Array.Sort(walls, static (a, b) =>
        {
            int half = LowerHalf(a).CompareTo(LowerHalf(b));
            if (half != 0)
            {
                return half;
            }

            int turn = (a.Y * b.X) - (a.X * b.Y);
            return turn != 0 ? turn : ((a.X * a.X) + (a.Y * a.Y)).CompareTo((b.X * b.X) + (b.Y * b.Y));
        });
        return walls;
    }

    // Whether a piece is met in the second half of the turn, which starts due east.
    private static bool LowerHalf(RuinPiece piece) => piece.Y < 0 || (piece.Y == 0 && piece.X < 0);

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
        _ => throw new ArgumentException($"Unknown ruin sign '{sign}'.", nameof(sign)),
    };
}
