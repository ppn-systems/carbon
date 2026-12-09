// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// Terrain, paths and plots of a village site. Terrain is sampled lazily and remembered across layout variants.
/// </summary>
internal sealed class VillageSiteTerrain
{
    private const byte BuildableKnown = 1;
    private const byte Buildable = 2;
    private const byte PathFlag = 16;
    private const byte PlotFlag = 32;

    private readonly LandmarkPlanContext _context;
    private readonly int _x0;
    private readonly int _y0;
    private readonly int _size;
    private readonly byte[] _cells;

    public VillageSiteTerrain(LandmarkPlanContext context)
    {
        _context = context;
        int r = (int)MathF.Ceiling(context.Radius) + 2;
        _x0 = context.Poi.TileX - r;
        _y0 = context.Poi.TileY - r;
        _size = (2 * r) + 1;
        _cells = new byte[_size * _size];
    }

    public int MinX => _x0 + 1;

    public int MinY => _y0 + 1;

    public int MaxX => _x0 + _size - 2;

    public int MaxY => _y0 + _size - 2;

    public bool IsBuildable(int x, int y)
    {
        int i = this.IndexOf(x, y);
        if (i < 0)
        {
            return false;
        }

        if ((_cells[i] & BuildableKnown) == 0)
        {
            _cells[i] |= (byte)(BuildableKnown | (_context.IsBuildableTile(x, y) ? Buildable : 0));
        }

        return (_cells[i] & Buildable) != 0;
    }

    public void ClearMarks()
    {
        for (int i = 0; i < _cells.Length; i++)
        {
            _cells[i] &= unchecked((byte)~(PathFlag | PlotFlag));
        }
    }

    public bool IsPath(int x, int y)
    {
        int i = this.IndexOf(x, y);
        return i >= 0 && (_cells[i] & PathFlag) != 0;
    }

    public bool IsPlot(int x, int y)
    {
        int i = this.IndexOf(x, y);
        return i >= 0 && (_cells[i] & PlotFlag) != 0;
    }

    // A tile is on a path when its centre lies within the path's half width plus half a tile.
    public void MarkPath(in LandmarkPath path)
    {
        float reach = (path.Width * 0.5f) + 0.45f;
        int minX = (int)MathF.Floor(MathF.Min(path.X0, path.X1) - reach);
        int maxX = (int)MathF.Floor(MathF.Max(path.X0, path.X1) + reach);
        int minY = (int)MathF.Floor(MathF.Min(path.Y0, path.Y1) - reach);
        int maxY = (int)MathF.Floor(MathF.Max(path.Y0, path.Y1) + reach);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                int i = this.IndexOf(x, y);
                if (i >= 0 && path.DistanceSquaredTo(x + 0.5f, y + 0.5f) <= reach * reach)
                {
                    _cells[i] |= PathFlag;
                }
            }
        }
    }

    public void MarkPlot(in VillagePlot plot)
    {
        for (int y = plot.OriginY; y < plot.OriginY + plot.Height; y++)
        {
            for (int x = plot.OriginX; x < plot.OriginX + plot.Width; x++)
            {
                int i = this.IndexOf(x, y);
                if (i >= 0)
                {
                    _cells[i] |= PlotFlag;
                }
            }
        }
    }

    private int IndexOf(int x, int y)
    {
        int lx = x - _x0;
        int ly = y - _y0;
        return (uint)lx < (uint)_size && (uint)ly < (uint)_size ? (ly * _size) + lx : -1;
    }
}
