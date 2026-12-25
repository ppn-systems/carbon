// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// The tiles of a building that furniture stands on, and those kept free: beside every door, the way up the apron to the
/// entrance and the spot of the building's NPC.
/// </summary>
internal sealed class FloorOccupancy
{
    private readonly VillageBuildingShell _shell;
    private readonly bool[] _blocked;
    private readonly bool[] _reserved;

    public FloorOccupancy(VillageBuildingShell shell)
    {
        _shell = shell;
        _blocked = new bool[shell.Area];
        _reserved = new bool[shell.Area];
        this.ReserveDoorways();
    }

    public bool IsBlocked(int index) => _blocked[index];

    public bool IsReserved(int index) => _reserved[index];

    /// <summary>Puts something on every tile of the rectangle.</summary>
    public void Block(int x, int y, int width, int height) => this.Fill(x, y, width, height, true);

    /// <summary>Takes away what stands on the rectangle.</summary>
    public void Unblock(int x, int y, int width, int height) => this.Fill(x, y, width, height, false);

    public void Reserve(int x, int y) => _reserved[_shell.Index(x, y)] = true;

    private void Fill(int x, int y, int width, int height, bool blocked)
    {
        for (int j = 0; j < height; j++)
        {
            for (int i = 0; i < width; i++)
            {
                _blocked[_shell.Index(x + i, y + j)] = blocked;
            }
        }
    }

    // Nothing is placed on the floor beside a door, nor on the apron in front of the entrance: the ways stay clear.
    private void ReserveDoorways()
    {
        for (int y = _shell.BodyHeight; y < _shell.Height; y++)
        {
            this.Reserve(_shell.EntranceX, y);
        }

        for (int i = 0; i < _shell.Area; i++)
        {
            if (_shell.CellAt(i) != VillageBuildingTemplate.DoorCell)
            {
                continue;
            }

            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = (i % _shell.Width) + dx;
                int ny = (i / _shell.Width) + dy;
                if (_shell.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    this.Reserve(nx, ny);
                }
            }
        }
    }
}
