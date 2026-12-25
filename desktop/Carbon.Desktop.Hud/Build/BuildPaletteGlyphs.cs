// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Hud.Build;

/// <summary>
/// Procedural vector icons for the Build Palette (<c>[B]</c>, ADR-046): structure category tabs,
/// order tool badges, draw-shape icons, and placement direction arrows.
/// </summary>
internal static class BuildPaletteGlyphs
{
    internal static void DrawOrderIcon(GeometryBatch batch, BuildToolMode mode, Vector2 center, ColorRgba color, ColorRgba slashAccent)
    {
        switch (mode)
        {
            case BuildToolMode.Demolish:
                batch.DrawLine(new Vector2(center.X - 7f, center.Y - 7f), new Vector2(center.X + 7f, center.Y + 7f), color, 2.2f);
                batch.DrawLine(new Vector2(center.X + 7f, center.Y - 7f), new Vector2(center.X - 7f, center.Y + 7f), color, 2.2f);
                break;
            case BuildToolMode.Repair:
                batch.FillRectangle(new RectangleF(center.X - 2f, center.Y - 7f, 4f, 14f), color);
                batch.FillRectangle(new RectangleF(center.X - 7f, center.Y - 2f, 14f, 4f), color);
                break;
            case BuildToolMode.Uninstall:
                batch.DrawRectangle(new RectangleF(center.X - 7f, center.Y - 2f, 14f, 9f), color, 1.6f);
                batch.FillTriangle(new Vector2(center.X, center.Y - 9f), new Vector2(center.X - 5f, center.Y - 4f), new Vector2(center.X + 5f, center.Y - 4f), color);
                break;
            case BuildToolMode.NoRoof:
            case BuildToolMode.None:
            case BuildToolMode.Place:
            default:
                batch.DrawLine(new Vector2(center.X - 8f, center.Y + 2f), new Vector2(center.X, center.Y - 6f), color, 1.8f);
                batch.DrawLine(new Vector2(center.X, center.Y - 6f), new Vector2(center.X + 8f, center.Y + 2f), color, 1.8f);
                batch.DrawLine(new Vector2(center.X - 6f, center.Y + 6f), new Vector2(center.X + 6f, center.Y - 6f), slashAccent, 1.6f);
                break;
        }
    }

    internal static void DrawDirectionArrow(GeometryBatch batch, StructureRotation rot, Vector2 center, ColorRgba color)
    {
        switch (rot)
        {
            case StructureRotation.North:
                batch.FillTriangle(new Vector2(center.X, center.Y - 5f), new Vector2(center.X - 4f, center.Y + 4f), new Vector2(center.X + 4f, center.Y + 4f), color);
                break;
            case StructureRotation.East:
                batch.FillTriangle(new Vector2(center.X + 5f, center.Y), new Vector2(center.X - 4f, center.Y - 4f), new Vector2(center.X - 4f, center.Y + 4f), color);
                break;
            case StructureRotation.South:
                batch.FillTriangle(new Vector2(center.X, center.Y + 5f), new Vector2(center.X - 4f, center.Y - 4f), new Vector2(center.X + 4f, center.Y - 4f), color);
                break;
            case StructureRotation.West:
            default:
                batch.FillTriangle(new Vector2(center.X - 5f, center.Y), new Vector2(center.X + 4f, center.Y - 4f), new Vector2(center.X + 4f, center.Y + 4f), color);
                break;
        }
    }
}
