// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>Marks an entrance on a side or back wall, hidden under the roof, with a small awning and door.</summary>
internal sealed class SideEntrancePainter(float tileSize)
{
    /// <summary>The most quads an entrance costs.</summary>
    internal const int Quads = 5;

    private readonly Vector2[] _gable = new Vector2[3];

    /// <summary>Gets what the entrance covers of the roof, for what lies on it to keep clear of.</summary>
    public RectangleF AreaOf(in RoofRoom room)
    {
        float tx = room.DoorX * tileSize;
        float ty = room.DoorY * tileSize;
        return room.DoorX == room.MinX || room.DoorX == room.MaxX
            ? new RectangleF(tx - 12f, ty - 4f, tileSize + 18f, tileSize + 5f)
            : new RectangleF(tx - 4f, ty - 12f, tileSize + 8f, 20f);
    }

    public void Draw(GeometryBatch batch, in RoofRoom room, in RoofPalette p, float alpha)
    {
        float tx = room.DoorX * tileSize;
        float ty = room.DoorY * tileSize;
        float s = tileSize;
        ColorRgba door = FacadeRenderer.WoodDoor.WithAlphaFactor(alpha);
        ColorRgba frame = FacadeRenderer.Frame.WithAlphaFactor(alpha);
        if (room.DoorX == room.MinX || room.DoorX == room.MaxX)
        {
            // West or east wall: the door leaf seen edge-on under a little lean-to roof.
            bool west = room.DoorX == room.MinX;
            float ox = west ? tx - 7f : tx + s - 5f;
            float roof = west ? ox - 4f : ox - 2f;
            batch.Fill(ox - 1f, ty + 3f, 14f, s - 2f, frame);
            batch.Fill(ox + 1f, ty + 5f, 10f, s - 6f, door);
            batch.Fill(roof - 1f, ty - 4f, 20f, 10f, p.Outline);
            batch.Fill(roof, ty - 3f, 18f, 8f, p.Dark);
            batch.Fill(roof, ty - 3f, 18f, 3f, p.Light);
        }
        else
        {
            // North wall: a gabled porch roof poking out over the door.
            _gable[0] = new Vector2(tx - 4f, ty + 2f);
            _gable[1] = new Vector2(tx + s + 4f, ty + 2f);
            _gable[2] = new Vector2(tx + (s * 0.5f), ty - 12f);
            batch.FillConvexPolygon(_gable, p.Light);
            batch.Fill(tx + 6f, ty - 2f, s - 12f, 6f, door);
        }
    }
}
