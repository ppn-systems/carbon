// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>
/// The squares of one frame's arrivals and phases, in one buffer whose length is their budget. Each owner's squares stay
/// together, so that they are drawn under and over their own figure.
/// </summary>
internal sealed class SpectacleCells
{
    /// <summary>Squares a frame may hold over all arrivals and phases.</summary>
    public const int Budget = 120;

    private const int Owners = 40;

    private readonly ArrivalCell[] _cells = new ArrivalCell[Budget];
    private readonly Owner[] _owners = new Owner[Owners];
    private int _ownerCount;

    /// <summary>Gets how many squares this frame holds.</summary>
    public int Count { get; private set; }

    /// <summary>Starts a new frame.</summary>
    public void Begin()
    {
        this.Count = 0;
        _ownerCount = 0;
    }

    /// <summary>Gets a writer into what is left of the budget.</summary>
    public ArrivalCells Open() => new(_cells.AsSpan(this.Count));

    /// <summary>Keeps what was written for <paramref name="networkId"/>, whose squares lie around <paramref name="ground"/>.</summary>
    public void Close(ulong networkId, Vector2 ground, in ArrivalCells written)
    {
        if (written.Count == 0 || _ownerCount >= Owners)
        {
            return;
        }

        _owners[_ownerCount++] = new Owner(networkId, ground, this.Count, written.Count);
        this.Count += written.Count;
    }

    /// <summary>Draws every square that lies on the ground, before anything stands on it.</summary>
    public void DrawGround(GeometryBatch batch)
    {
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < _ownerCount; i++)
        {
            this.Draw(batch, in _owners[i], ArrivalLayer.Ground, pixel);
        }
    }

    /// <summary>Draws the squares of <paramref name="networkId"/> that lie in <paramref name="layer"/>.</summary>
    public void Draw(GeometryBatch batch, ulong networkId, ArrivalLayer layer)
    {
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < _ownerCount; i++)
        {
            if (_owners[i].NetworkId == networkId)
            {
                this.Draw(batch, in _owners[i], layer, pixel);
            }
        }
    }

    private void Draw(GeometryBatch batch, in Owner owner, ArrivalLayer layer, float pixel)
    {
        for (int c = owner.Start; c < owner.Start + owner.Length; c++)
        {
            ref readonly ArrivalCell cell = ref _cells[c];
            if (cell.Layer == layer)
            {
                CellSquare.Draw(batch, owner.Ground + cell.Offset, cell.Width, cell.Height, cell.Colour, pixel);
            }
        }
    }

    private readonly record struct Owner(ulong NetworkId, Vector2 Ground, int Start, int Length);
}
