// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The house of a wayfarer inn and its yard (ADR-212 D2), drawn as a village building is: the door on the south wall,
/// the fire, the board and the sign before it. Each of the four variants has two or three beds, as drawn or mirrored.
/// </summary>
internal static class InnLayouts
{
    public const int Width = 11;

    /// <summary>The column of the door.</summary>
    public const int DoorX = 5;

    /// <summary>The row in front of the door, where a visitor stands to enter.</summary>
    public const int DoorstepY = 8;

    /// <summary>Where the innkeeper stands, behind the counter, as drawn.</summary>
    private const int KeeperX = 8;
    private const int KeeperY = 2;

    // The house with a low wall between the beds and the kitchen, a step before the door, and ground for the fire.
    private static readonly string[] s_rows =
    [
        "WWWWWWWWWWW",
        "W.....W...W",
        "W.....W...W",
        "W.........W",
        "W.........W",
        "W.........W",
        "W.........W",
        "WWWWWDWWWWW",
        "   ppppp   ",
        "   ppppp   ",
        "           ",
        "           ",
    ];

    private static readonly VillageBuildingTemplate[] s_variants = [Build(0), Build(1), Build(2), Build(3)];

    public static int Height => s_rows.Length;

    public static VillageBuildingTemplate Of(byte variant) => s_variants[variant & 3];

    private static VillageBuildingTemplate Build(int variant)
    {
        bool threeBeds = (variant & 1) != 0;
        bool mirrored = (variant & 2) != 0;
        char[] cells = new char[Width * s_rows.Length];
        for (int y = 0; y < s_rows.Length; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                cells[(y * Width) + x] = s_rows[y][mirrored ? Width - 1 - x : x];
            }
        }

        List<VillageFurniture> furniture = [];
        void Add(StructureKind type, int x, int y, int width = 1, StructureRotation turned = StructureRotation.North)
        {
            // A mirrored house turns what looks east to look west, and the other way about.
            StructureRotation looks = mirrored && turned is StructureRotation.East or StructureRotation.West
                ? turned == StructureRotation.East ? StructureRotation.West : StructureRotation.East
                : turned;
            furniture.Add(new VillageFurniture(type, mirrored ? Width - x - width : x, y, looks));
        }

        // Sleeping: beds along the back wall, a table and a light between them, rugs by their feet.
        Add(StructureKind.WoodBed, 1, 1);
        Add(StructureKind.WoodTable, 2, 1);
        Add(StructureKind.WoodBed, 3, 1);
        Add(StructureKind.StandingTorch, 4, 1);
        if (threeBeds)
        {
            Add(StructureKind.WoodBed, 5, 1);
        }

        Add(StructureKind.RugSmall, 2, 2);
        Add(StructureKind.RugSmall, 4, 2);

        // The kitchen behind its low wall and its counter, open at one end.
        Add(StructureKind.WoodShelf, 7, 1);
        Add(StructureKind.CookingPot, 7, 2);
        Add(StructureKind.Stove, 9, 1);
        Add(StructureKind.WoodTable, 7, 3);
        Add(StructureKind.WoodTable, 8, 3);

        // Eating: the hearth, and beside it a table with a bench on each side.
        Add(StructureKind.Fireplace, 1, 5);
        Add(StructureKind.Bench, 2, 4, 2);
        Add(StructureKind.WoodTable, 2, 5);
        Add(StructureKind.WoodTable, 3, 5);
        Add(StructureKind.Bench, 2, 6, 2);

        // The mat inside the door.
        Add(StructureKind.RugSmall, 5, 6);

        // Outside: a light on each side of the door, the sign, the board by the step, and the fire with its seats.
        Add(StructureKind.WallTorch, 4, 8);
        Add(StructureKind.WallTorch, 6, 8);
        Add(StructureKind.InnSign, 2, 8);
        Add(StructureKind.InnBoard, 8, 9);
        Add(StructureKind.Chair, 1, 9);
        Add(StructureKind.Chair, 0, 10, turned: StructureRotation.West);
        Add(StructureKind.Campfire, 1, 10);
        Add(StructureKind.Chair, 2, 10, turned: StructureRotation.East);

        return new VillageBuildingTemplate(
            $"inn_{variant}", VillageBuildingRole.House, Width, s_rows.Length, cells, furniture,
            (mirrored ? Width - 1 - KeeperX : KeeperX, KeeperY), roomCount: 1);
    }
}
