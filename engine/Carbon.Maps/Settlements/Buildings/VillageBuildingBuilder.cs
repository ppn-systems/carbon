// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// Mutable grid builder for compound village buildings (shell, room splitting, and furniture placement).
/// </summary>
internal sealed partial class VillageBuildingBuilder
{
    private static readonly (int Dx, int Dy)[] s_steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly bool[] _inside;
    private readonly bool[] _blocked;
    private readonly bool[] _reserved;
    private readonly bool[] _bfsSeen;
    private readonly Queue<int> _bfsQueue = new();
    private readonly List<(int X, int Y)> _anchorScratch = [];
    private readonly StructureCatalog _structures;
    private int[] _room = [];
    private int _doorX;

    public VillageBuildingBuilder(int width, int bodyHeight, int apronRows, char apronCell, StructureCatalog structures)
    {
        _structures = structures;
        this.Width = width;
        this.BodyHeight = bodyHeight;
        this.Height = bodyHeight + apronRows;
        this.Cells = new char[width * this.Height];
        _inside = new bool[width * this.Height];
        _blocked = new bool[width * this.Height];
        _reserved = new bool[width * this.Height];
        _bfsSeen = new bool[width * this.Height];
        Array.Fill(this.Cells, VillageBuildingTemplate.EmptyCell);
        for (int y = 0; y < bodyHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                _inside[(y * width) + x] = true;
            }
        }

        for (int y = bodyHeight; y < this.Height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                this.Cells[(y * width) + x] = apronCell;
            }
        }
    }

    public int Width { get; }

    public int Height { get; }

    public int BodyHeight { get; }

    public char[] Cells { get; }

    public bool IsLShaped { get; private set; }

    public List<VillageFurniture> Furniture { get; } = [];

    public (int X, int Y)? Npc { get; private set; }

    public int RoomCount { get; private set; }

    public int EntranceRoom { get; private set; }

    // Floor cells the room behind the entrance keeps when the building is split (a shop needs room for its counter).
    public int MinEntranceRoom { get; set; }

    public int FloorCount
    {
        get
        {
            int n = 0;
            foreach (char c in this.Cells)
            {
                n += c == VillageBuildingTemplate.FloorCell ? 1 : 0;
            }

            return n;
        }
    }

    private (int X, int Y) InsideEntrance => (_doorX, this.BodyHeight - 2);

    // Roof pillars at the outer corners of the work yard (an open-sided shelter, like a RimWorld forge yard).
    public void SetPillars()
    {
        this.Set(0, this.Height - 1, VillageBuildingTemplate.PillarCell);
        this.Set(this.Width - 1, this.Height - 1, VillageBuildingTemplate.PillarCell);
    }

    public void CutNotch(int x0, int y0, int w, int h)
    {
        for (int y = y0; y < y0 + h; y++)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                _inside[(y * this.Width) + x] = false;
            }
        }

        this.IsLShaped = true;
    }

    public void BuildWalls()
    {
        for (int y = 0; y < this.BodyHeight; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                if (!this.Inside(x, y))
                {
                    continue;
                }

                bool edge = false;
                for (int dy = -1; dy <= 1 && !edge; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!this.Inside(x + dx, y + dy))
                        {
                            edge = true;
                            break;
                        }
                    }
                }

                this.Set(x, y, edge ? VillageBuildingTemplate.WallCell : VillageBuildingTemplate.FloorCell);
            }
        }
    }

    public void PlaceEntrance(ref DeterministicRandom rng)
    {
        int y = this.BodyHeight - 1;
        List<int> options = [];
        for (int x = 1; x < this.Width - 1; x++)
        {
            if (this.At(x, y - 1) == VillageBuildingTemplate.FloorCell)
            {
                options.Add(x);
            }
        }

        _doorX = options[rng.NextInt(0, options.Count)];
        this.Set(_doorX, y, VillageBuildingTemplate.DoorCell);

        // The way out stays clear: nothing is placed on the apron in front of the door.
        for (int ay = this.BodyHeight; ay < this.Height; ay++)
        {
            _reserved[this.Index(_doorX, ay)] = true;
        }
    }

    private bool Inside(int x, int y) => x >= 0 && y >= 0 && x < this.Width && y < this.BodyHeight && _inside[(y * this.Width) + x];

    private char At(int x, int y) =>
        x >= 0 && y >= 0 && x < this.Width && y < this.Height ? this.Cells[(y * this.Width) + x] : VillageBuildingTemplate.EmptyCell;

    private void Set(int x, int y, char c) => this.Cells[(y * this.Width) + x] = c;

    private int Index(int x, int y) => (y * this.Width) + x;

    private static void Shuffle<T>(List<T> list, ref DeterministicRandom rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private (int W, int H) FootprintOf(StructureKind type, StructureRotation rotation) =>
        _structures.TryGet(type, out StructureDefinition def) ? def.GetFootprint(rotation) : (1, 1);
}
