// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt;
using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// The roof of a rectangular room: a gable or a flat roof with its eave edge and outline, then what pokes through it.
/// </summary>
internal sealed class RectRoofPainter(float tileSize, RoofArea area, SideEntrancePainter entrance, HouseShelf shelf)
{
    private const int EdgeQuads = 10; // edge, outline and ridge

    private readonly CompiledHouseArt[] _things = new CompiledHouseArt[DeckThings.Most];

    /// <summary>Draws the roof, spending at most <paramref name="budget"/> quads.</summary>
    public void Draw(GeometryBatch batch, in RoofRoom room, float time, float alpha, int budget, bool joints, in RoofSky sky)
    {
        RoofPalette p = RoofPalette.For(room.Style).Under(sky.Wet).Faded(alpha);
        RectangleF roof = area.RectOf(in room);
        float left = roof.X;
        float right = roof.X + roof.Width;
        float top = roof.Y;
        float bottom = roof.Y + roof.Height;
        float w = roof.Width;
        float h = roof.Height;
        bool hasChimney = room.StoveX != int.MinValue;
        bool hasEntrance = room.DoorX != int.MinValue && room.DoorY != room.MaxY;
        budget -= EdgeQuads + (hasChimney ? ChimneyPainter.Quads : 0) + (hasEntrance ? SideEntrancePainter.Quads : 0);

        if (room.Style == RoofStyle.FlatClay)
        {
            int tiles = (room.MaxX - room.MinX + 1) * (room.MaxY - room.MinY + 1);
            int count = shelf.Pick(HouseThingPlace.Deck, room.Use, HouseWalls.Clay, RoofHash.Of(roof.X, roof.Y), _things);
            ReadOnlySpan<CompiledHouseArt> things = _things.AsSpan(0, joints ? count : Math.Min(count, 1));
            FlatRoofPainter.Draw(batch, in p, roof, tiles, hasEntrance ? entrance.AreaOf(in room) : default, things, alpha, in sky);
        }
        else
        {
            GableRoofPainter.Draw(batch, room.Style, in p, roof, budget, alpha, joints, in sky);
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
            WindField wind = sky.Wind;
            ChimneyPainter.Draw(batch, room.StoveX, room.StoveY, tileSize, in p, time, alpha, in wind);
        }
    }
}
