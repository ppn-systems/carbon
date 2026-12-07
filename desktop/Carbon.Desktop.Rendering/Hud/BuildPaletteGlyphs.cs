// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Procedural vector icons for the Build Palette (<c>[B]</c>, ADR-046): structure category tabs,
/// order tool badges, draw-shape icons, and placement direction arrows.
/// </summary>
internal static class BuildPaletteGlyphs
{
    internal static void DrawCategoryIcon(GeometryBatch batch, int index, Vector2 center, ColorRgba color)
    {
        switch (index)
        {
            case 0: // Wall
                batch.DrawRectangle(new RectangleF(center.X - 5f, center.Y - 4f, 10f, 8f), color, 1.3f);
                batch.DrawLine(new Vector2(center.X - 5f, center.Y), new Vector2(center.X + 5f, center.Y), color, 1.1f);
                batch.DrawLine(new Vector2(center.X, center.Y - 4f), new Vector2(center.X, center.Y), color, 1.1f);
                break;
            case 1: // Door
                batch.DrawRectangle(new RectangleF(center.X - 4f, center.Y - 5f, 8f, 10f), color, 1.3f);
                batch.FillCircle(new Vector2(center.X + 1.5f, center.Y), 1.2f, color, 8);
                break;
            case 2: // Floor
                batch.DrawRectangle(new RectangleF(center.X - 5f, center.Y - 5f, 10f, 10f), color, 1.2f);
                batch.DrawLine(new Vector2(center.X, center.Y - 5f), new Vector2(center.X, center.Y + 5f), color, 1f);
                batch.DrawLine(new Vector2(center.X - 5f, center.Y), new Vector2(center.X + 5f, center.Y), color, 1f);
                break;
            case 3: // Pillar
                batch.FillRectangle(new RectangleF(center.X - 4f, center.Y - 5f, 8f, 2f), color);
                batch.FillRectangle(new RectangleF(center.X - 2f, center.Y - 3f, 4f, 6f), color);
                batch.FillRectangle(new RectangleF(center.X - 4f, center.Y + 3f, 8f, 2f), color);
                break;
            case 4: // Station
                batch.FillRectangle(new RectangleF(center.X - 5f, center.Y - 3f, 10f, 3f), color);
                batch.FillRectangle(new RectangleF(center.X - 3f, center.Y, 6f, 4f), color);
                break;
            case 5: // Furniture
                batch.DrawRectangle(new RectangleF(center.X - 5f, center.Y - 3f, 10f, 7f), color, 1.3f);
                batch.DrawLine(new Vector2(center.X - 5f, center.Y), new Vector2(center.X + 5f, center.Y), color, 1.1f);
                break;
            default: // Orders
                batch.DrawLine(new Vector2(center.X - 4f, center.Y - 4f), new Vector2(center.X + 4f, center.Y + 4f), color, 1.6f);
                batch.DrawLine(new Vector2(center.X + 4f, center.Y - 4f), new Vector2(center.X - 4f, center.Y + 4f), color, 1.6f);
                break;
        }
    }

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

    internal static void DrawModeGlyph(GeometryBatch batch, BuildDrawMode mode, Vector2 center, ColorRgba color)
    {
        switch (mode)
        {
            case BuildDrawMode.SingleTile:
                batch.FillRectangle(new RectangleF(center.X - 3f, center.Y - 3f, 6f, 6f), color);
                break;
            case BuildDrawMode.Line:
                batch.FillRectangle(new RectangleF(center.X - 5f, center.Y + 2f, 3f, 3f), color);
                batch.FillRectangle(new RectangleF(center.X - 1.5f, center.Y - 1.5f, 3f, 3f), color);
                batch.FillRectangle(new RectangleF(center.X + 2f, center.Y - 5f, 3f, 3f), color);
                break;
            case BuildDrawMode.EmptyRectangle:
                batch.DrawRectangle(new RectangleF(center.X - 5f, center.Y - 5f, 10f, 10f), color, 1.5f);
                break;
            case BuildDrawMode.FilledRectangle:
            default:
                batch.FillRectangle(new RectangleF(center.X - 5f, center.Y - 5f, 4f, 4f), color);
                batch.FillRectangle(new RectangleF(center.X + 1f, center.Y - 5f, 4f, 4f), color);
                batch.FillRectangle(new RectangleF(center.X - 5f, center.Y + 1f, 4f, 4f), color);
                batch.FillRectangle(new RectangleF(center.X + 1f, center.Y + 1f, 4f, 4f), color);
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
