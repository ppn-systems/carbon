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
    public const int Width = 13;

    /// <summary>The column of the door.</summary>
    public const int DoorX = 6;

    /// <summary>The row in front of the door, where a visitor stands to enter.</summary>
    public const int DoorstepY = 9;

    /// <summary>Where the innkeeper stands, behind the counter, as drawn.</summary>
    private const int KeeperX = 8;
    private const int KeeperY = 2;

    // The house with a low wall between the beds and the kitchen, a step before the door, and ground for the fire.
    private static readonly string[] s_rows =
    [
        "WWWWWWWWWWWWW",
        "W.....W.....W",
        "W.....W.....W",
        "W.....W.....W",
        "W...........W",
        "W...........W",
        "W...........W",
        "W...........W",
        "WWWWWWDWWWWWW",
        "    ppppp    ",
        "    ppppp    ",
        "             ",
        "             ",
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

        // Sleeping: beds with a free tile between them, one large rug before them and one light on the side wall.
        Add(StructureKind.WoodBed, 1, 1);
        Add(StructureKind.WoodBed, 3, 1);
        if (threeBeds)
        {
            Add(StructureKind.WoodBed, 5, 1);
        }

        Add(StructureKind.RugLarge, 2, 3, 2);
        Add(StructureKind.WallTorch, 1, 4, turned: StructureRotation.West);

        // The kitchen: the shelf and the stove at the back wall, the keeper between them behind one long counter.
        Add(StructureKind.WoodShelf, 7, 1);
        Add(StructureKind.Stove, 10, 1);
        Add(StructureKind.InnCounter, 7, 3, 3);

        // Resting: two chairs at the fire, facing each other across the floor before it.
        Add(StructureKind.Chair, 10, 5);
        Add(StructureKind.Chair, 10, 7, turned: StructureRotation.South);
        Add(StructureKind.Fireplace, 11, 6);

        // Outside: a light on each side of the door, the sign, the board by the step, and the fire with its seats.
        Add(StructureKind.WallTorch, 5, 9);
        Add(StructureKind.WallTorch, 7, 9);
        Add(StructureKind.InnSign, 3, 9);
        Add(StructureKind.InnBoard, 9, 10);
        Add(StructureKind.Chair, 2, 10);
        Add(StructureKind.Chair, 1, 11, turned: StructureRotation.West);
        Add(StructureKind.Campfire, 2, 11);
        Add(StructureKind.Chair, 3, 11, turned: StructureRotation.East);

        return new VillageBuildingTemplate(
            $"inn_{variant}", VillageBuildingRole.House, new VillageFootprint(Width, s_rows.Length, cells), furniture,
            (mirrored ? Width - 1 - KeeperX : KeeperX, KeeperY), roomCount: 1);
    }
}
