// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Hud.Composition;
using Carbon.Items.Catalog;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// <c>chest</c> places a wood chest beside the player, opens it and puts a few stacks in; <c>chest_double</c> places a
/// second one against it first.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class ChestCaptureDriver(CaptureSetup setup) : StagedWindowDriver(setup.Automation.CaptureModal is "chest" or "chest_double")
{
    private static readonly (int X, int Y)[] s_around = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (2, 0), (0, 2)];

    private readonly IWorldSession _session = setup.Session;
    private readonly HudOverlayRenderer _hud = setup.Hud;
    private readonly bool _double = setup.Automation.CaptureModal == "chest_double";
    private readonly List<(int X, int Y)> _chests = [];
    private int _done;
    private int _tries;
    private int _tileX;
    private int _tileY;

    protected override void TakeStep(in CaptureFrame view)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if (_done == 0)
        {
            int found = this.FindChests();
            if (found > 0 && (!_double || this.HasPartner()))
            {
                _ = _session.Storage.TryOpen(_tileX, _tileY);
                _done = 1;
                return;
            }

            // A tree or water may be in the way: the next try takes the next tile around the player, and for a double
            // chest the next tile beside each chest already standing.
            if (found > 0 && _tries % 2 == 0)
            {
                (int sx, int sy) = s_around[_tries / 2 / found % 4];
                _ = _session.Building.TryPlaceStructure(_chests[_tries / 2 % found].X + sx, _chests[_tries / 2 % found].Y + sy, StructureKind.WoodChest);
                _tries++;
                return;
            }

            float tile = _session.ChunkWorld.TileSize;
            Vector2 me = _session.LocalPlayerInterpolatedPosition;
            (int dx, int dy) = s_around[_tries++ % s_around.Length];
            _ = _session.Building.TryPlaceStructure((int)MathF.Floor(me.X / tile) + dx, (int)MathF.Floor(me.Y / tile) + dy, StructureKind.WoodChest);
        }
        else if (_hud.ChestWindow.Content is null)
        {
            Console.WriteLine($"[Subject] MISSING chest at {_tileX},{_tileY}");
            _done = 0;
        }
        else if (_done < 3)
        {
            // Two stacks in, so the chest and the bag both show goods.
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                if (!bag[i].IsEmpty)
                {
                    _ = _session.Storage.TryPut(byte.MaxValue, (ushort)i, 0, (ushort)bag[i].ItemId);
                    break;
                }
            }

            _done++;
        }
        else
        {
            this.Ready = true;
        }
    }

    private bool HasPartner() => this.HasPartner(_tileX, _tileY);

    private bool HasPartner(int x, int y) => this.IsChest(x + 1, y) || this.IsChest(x - 1, y) || this.IsChest(x, y + 1) || this.IsChest(x, y - 1);

    private bool IsChest(int x, int y) =>
        _session.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile built) && built.Type == StructureKind.WoodChest;

    // Lists the chests around the player and takes one with a partner as the one to open.
    private int FindChests()
    {
        float tile = _session.ChunkWorld.TileSize;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        int px = (int)MathF.Floor(me.X / tile);
        int py = (int)MathF.Floor(me.Y / tile);
        _chests.Clear();
        for (int y = py - 2; y <= py + 2; y++)
        {
            for (int x = px - 2; x <= px + 2; x++)
            {
                if (this.IsChest(x, y))
                {
                    _chests.Add((x, y));
                    if (_chests.Count == 1 || this.HasPartner(x, y))
                    {
                        (_tileX, _tileY) = (x, y);
                    }
                }
            }
        }

        return _chests.Count;
    }
}
