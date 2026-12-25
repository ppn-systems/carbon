// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// The roof of a rectangular room: a gable or a flat roof with its eave edge and outline, then what pokes through it.
/// </summary>
internal sealed class RectRoofPainter(float tileSize, SideEntrancePainter entrance)
{
    private const int EdgeQuads = 10; // edge, outline and ridge

    /// <summary>Draws the roof, spending at most <paramref name="budget"/> quads.</summary>
    public void Draw(GeometryBatch batch, in RoofRoom room, float time, float alpha, int budget, bool joints, bool snowed)
    {
        RoofPalette p = RoofPalette.For(room.Style).Faded(alpha);
        float left = (room.MinX * tileSize) - RoofGeometry.Eave;
        float right = ((room.MaxX + 1) * tileSize) + RoofGeometry.Eave;
        float top = (room.MinY * tileSize) - RoofGeometry.Lift - RoofGeometry.Eave;
        float bottom = ((room.MaxY + 1) * tileSize) - HouseFrontLayout.Height;
        float w = right - left;
        float h = bottom - top;
        bool hasChimney = room.StoveX != int.MinValue;
        bool hasEntrance = room.DoorX != int.MinValue && room.DoorY != room.MaxY;
        budget -= EdgeQuads + (hasChimney ? ChimneyPainter.Quads : 0) + (hasEntrance ? SideEntrancePainter.Quads : 0);

        RectangleF roof = new(left, top, w, h);
        if (room.Style == RoofStyle.FlatClay)
        {
            FlatRoofPainter.Draw(batch, in p, roof, alpha, snowed);
        }
        else
        {
            GableRoofPainter.Draw(batch, room.Style, in p, roof, budget, alpha, joints, snowed);
        }

        // The eave edge and the outline.
        batch.Fill(left, bottom - 2f, w, 2f, p.Fascia);
        batch.Fill(left - 1f, top - 1f, w + 2f, 1f, p.Outline);
        batch.Fill(left - 1f, bottom, w + 2f, 1f, p.Outline);
        batch.Fill(left - 1f, top, 1f, h, p.Outline);
        batch.Fill(right, top, 1f, h, p.Outline);

        if (hasEntrance)
        {
            entrance.Draw(batch, in room, in p, alpha);
        }

        if (hasChimney)
        {
            ChimneyPainter.Draw(batch, room.StoveX, room.StoveY, tileSize, in p, time, alpha);
        }
    }
}
