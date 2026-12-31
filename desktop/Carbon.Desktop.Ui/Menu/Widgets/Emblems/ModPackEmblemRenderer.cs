// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Ui.Menu.Widgets.Emblems;

/// <summary>
/// Procedural Minecraft-style resource-pack emblems, hover action arrows (<c>▶</c>/<c>◀</c>/<c>▲</c>/<c>▼</c>),
/// lock badges, and crisp vector UI pills drawn via <see cref="GeometryBatch"/>.
/// </summary>
internal static class ModPackEmblemRenderer
{
    private static readonly (ColorRgba Top, ColorRgba Left, ColorRgba Right, ColorRgba Accent)[] s_localPalettes =
    [
        (new ColorRgba(104, 198, 128, 255), new ColorRgba(62, 138, 86, 255), new ColorRgba(40, 96, 62, 255), new ColorRgba(196, 240, 196, 255)),
        (new ColorRgba(214, 118, 92, 255), new ColorRgba(158, 72, 54, 255), new ColorRgba(110, 44, 34, 255), new ColorRgba(250, 206, 160, 255)),
        (new ColorRgba(102, 174, 224, 255), new ColorRgba(56, 114, 168, 255), new ColorRgba(36, 78, 122, 255), new ColorRgba(192, 232, 255, 255)),
        (new ColorRgba(226, 178, 86, 255), new ColorRgba(168, 122, 46, 255), new ColorRgba(118, 82, 28, 255), new ColorRgba(255, 236, 168, 255)),
        (new ColorRgba(168, 124, 218, 255), new ColorRgba(114, 76, 164, 255), new ColorRgba(78, 48, 118, 255), new ColorRgba(226, 204, 255, 255)),
        (new ColorRgba(92, 196, 184, 255), new ColorRgba(48, 136, 130, 255), new ColorRgba(30, 94, 92, 255), new ColorRgba(186, 246, 238, 255)),
    ];

    /// <summary>Draws a pack emblem thumbnail (Carbon Default, Server Synced, or procedural Local cube).</summary>
    internal static void DrawEmblem(
        GeometryBatch geometry,
        in RectangleF rect,
        string packId,
        ModPackEmblemKind kind,
        bool emphasized)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        ColorRgba bg = kind switch
        {
            ModPackEmblemKind.DefaultCarbon => new ColorRgba(20, 28, 44, 255),
            ModPackEmblemKind.ServerSynced => new ColorRgba(16, 36, 44, 255),
            ModPackEmblemKind.Local or _ => new ColorRgba(16, 22, 34, 255),
        };
        geometry.FillRectangle(in rect, bg);

        RectangleF innerWash = new(rect.X + 2f, rect.Y + 2f, rect.Width - 4f, (rect.Height - 4f) * 0.45f);
        geometry.FillRectangle(in innerWash, new ColorRgba(255, 255, 255, 14));

        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);
        float r = MathF.Min(rect.Width, rect.Height) * 0.34f;

        switch (kind)
        {
            case ModPackEmblemKind.DefaultCarbon:
                DrawDefaultCrest(geometry, cx, cy, r);
                break;
            case ModPackEmblemKind.ServerSynced:
                DrawServerGlobe(geometry, cx, cy, r);
                break;
            case ModPackEmblemKind.Local:
            default:
                DrawLocalCube(geometry, cx, cy, r, packId);
                break;
        }

        ColorRgba border = emphasized
            ? new ColorRgba(214, 174, 88, 235)
            : new ColorRgba(62, 82, 110, 220);
        geometry.DrawRectangle(in rect, border, 1.5f);
    }

    /// <summary>Draws only the crisp border frame around a custom <c>pack.png</c> icon texture.</summary>
    internal static void DrawEmblemFrame(
        GeometryBatch geometry,
        in RectangleF rect,
        bool emphasized)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        ColorRgba border = emphasized
            ? new ColorRgba(214, 174, 88, 235)
            : new ColorRgba(62, 82, 110, 220);
        geometry.DrawRectangle(in rect, border, 1.5f);
    }

    /// <summary>Draws the Minecraft <c>▶</c> overlay over an Available pack emblem when hovered or selected.</summary>
    internal static void DrawAvailableOverlay(
        GeometryBatch geometry,
        in RectangleF emblemRect,
        bool isArrowHovered)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        geometry.FillRectangle(in emblemRect, new ColorRgba(10, 14, 22, 185));
        float pad = emblemRect.Width * 0.24f;
        ColorRgba fill = isArrowHovered
            ? new ColorRgba(248, 212, 118, 255)
            : new ColorRgba(236, 240, 248, 235);

        if (isArrowHovered)
        {
            RectangleF glow = new(emblemRect.X + 3f, emblemRect.Y + 3f, emblemRect.Width - 6f, emblemRect.Height - 6f);
            geometry.FillRectangle(in glow, new ColorRgba(244, 198, 96, 38));
        }

        DrawRightTriangle(
            geometry,
            emblemRect.X + pad + 2f,
            emblemRect.Y + pad,
            emblemRect.Width - (pad * 2f) - 2f,
            emblemRect.Height - (pad * 2f),
            fill);
    }

    /// <summary>
    /// Draws the Minecraft split <c>◀</c> (left) + <c>▲</c>/<c>▼</c> (right top/bottom) overlay over a
    /// Selected pack emblem.
    /// </summary>
    internal static void DrawSelectedOverlay(
        GeometryBatch geometry,
        in RectangleF emblemRect,
        bool canMoveUp,
        bool canMoveDown,
        SelectedEmblemAction hoveredAction)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        geometry.FillRectangle(in emblemRect, new ColorRgba(10, 14, 22, 192));

        float halfW = emblemRect.Width * 0.5f;
        float halfH = emblemRect.Height * 0.5f;

        RectangleF leftZone = new(emblemRect.X, emblemRect.Y, halfW, emblemRect.Height);
        RectangleF upZone = new(emblemRect.X + halfW, emblemRect.Y, halfW, halfH);
        RectangleF downZone = new(emblemRect.X + halfW, emblemRect.Y + halfH, halfW, halfH);

        ColorRgba hoverWash = new(244, 198, 96, 48);
        if (hoveredAction == SelectedEmblemAction.MoveLeft)
        {
            geometry.FillRectangle(in leftZone, hoverWash);
        }
        else if (hoveredAction == SelectedEmblemAction.MoveUp && canMoveUp)
        {
            geometry.FillRectangle(in upZone, hoverWash);
        }
        else if (hoveredAction == SelectedEmblemAction.MoveDown && canMoveDown)
        {
            geometry.FillRectangle(in downZone, hoverWash);
        }

        ColorRgba divider = new(140, 162, 192, 95);
        geometry.DrawLine(
            new Vector2(emblemRect.X + halfW, emblemRect.Y + 3f),
            new Vector2(emblemRect.X + halfW, emblemRect.Bottom - 3f),
            divider,
            1f);
        geometry.DrawLine(
            new Vector2(emblemRect.X + halfW + 2f, emblemRect.Y + halfH),
            new Vector2(emblemRect.Right - 3f, emblemRect.Y + halfH),
            divider,
            1f);

        ColorRgba activeArrow = new(248, 212, 118, 255);
        ColorRgba idleArrow = new(236, 240, 248, 235);
        ColorRgba disabledArrow = new(116, 128, 148, 95);

        float triW = halfW * 0.54f;
        float triH = halfH * 0.72f;
        DrawLeftTriangle(
            geometry,
            leftZone.X + ((leftZone.Width - triW) * 0.5f),
            leftZone.Y + ((leftZone.Height - triH) * 0.5f),
            triW,
            triH,
            hoveredAction == SelectedEmblemAction.MoveLeft ? activeArrow : idleArrow);

        float vTriW = halfW * 0.58f;
        float vTriH = halfH * 0.52f;
        DrawUpTriangle(
            geometry,
            upZone.X + ((upZone.Width - vTriW) * 0.5f),
            upZone.Y + ((upZone.Height - vTriH) * 0.5f),
            vTriW,
            vTriH,
            !canMoveUp
                ? disabledArrow
                : (hoveredAction == SelectedEmblemAction.MoveUp ? activeArrow : idleArrow));

        DrawDownTriangle(
            geometry,
            downZone.X + ((downZone.Width - vTriW) * 0.5f),
            downZone.Y + ((downZone.Height - vTriH) * 0.5f),
            vTriW,
            vTriH,
            !canMoveDown
                ? disabledArrow
                : (hoveredAction == SelectedEmblemAction.MoveDown ? activeArrow : idleArrow));
    }

    /// <summary>Hit-tests the split zones of a Selected pack emblem.</summary>
    internal static SelectedEmblemAction HitTestSelectedEmblem(
        in RectangleF emblemRect,
        Vector2 mousePos,
        bool canMoveUp,
        bool canMoveDown)
    {
        if (!emblemRect.Contains(mousePos))
        {
            return SelectedEmblemAction.None;
        }

        float midX = emblemRect.X + (emblemRect.Width * 0.5f);
        if (mousePos.X < midX)
        {
            return SelectedEmblemAction.MoveLeft;
        }

        float midY = emblemRect.Y + (emblemRect.Height * 0.5f);
        if (mousePos.Y < midY)
        {
            return canMoveUp ? SelectedEmblemAction.MoveUp : SelectedEmblemAction.None;
        }

        return canMoveDown ? SelectedEmblemAction.MoveDown : SelectedEmblemAction.None;
    }

    /// <summary>Draws a clean vector padlock icon inside <paramref name="rect"/> for locked system/server packs.</summary>
    internal static void DrawLockIcon(GeometryBatch geometry, in RectangleF rect, ColorRgba color)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        float cx = rect.X + (rect.Width * 0.5f);
        float w = rect.Width;
        float h = rect.Height;

        RectangleF shackle = new(cx - (w * 0.24f), rect.Y + (h * 0.14f), w * 0.48f, h * 0.36f);
        geometry.DrawRectangle(in shackle, color, 1.5f);

        RectangleF body = new(cx - (w * 0.32f), rect.Y + (h * 0.44f), w * 0.64f, h * 0.42f);
        geometry.FillRectangle(in body, color);
    }

    /// <summary>Draws a rounded-corner-feel crisp pill container via <see cref="GeometryBatch"/>.</summary>
    internal static void DrawPill(GeometryBatch geometry, in RectangleF rect, ColorRgba fill, ColorRgba border)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        geometry.FillRectangle(in rect, fill);
        geometry.DrawRectangle(in rect, border, 1f);
    }

    internal static void DrawRightTriangle(GeometryBatch geometry, float x, float y, float w, float h, ColorRgba color)
    {
        Vector2 p0 = new(x, y);
        Vector2 p1 = new(x + w, y + (h * 0.5f));
        Vector2 p2 = new(x, y + h);
        geometry.FillTriangle(p0, p1, p2, color);
    }

    internal static void DrawLeftTriangle(GeometryBatch geometry, float x, float y, float w, float h, ColorRgba color)
    {
        Vector2 p0 = new(x + w, y);
        Vector2 p1 = new(x, y + (h * 0.5f));
        Vector2 p2 = new(x + w, y + h);
        geometry.FillTriangle(p0, p1, p2, color);
    }

    internal static void DrawUpTriangle(GeometryBatch geometry, float x, float y, float w, float h, ColorRgba color)
    {
        Vector2 p0 = new(x + (w * 0.5f), y);
        Vector2 p1 = new(x + w, y + h);
        Vector2 p2 = new(x, y + h);
        geometry.FillTriangle(p0, p1, p2, color);
    }

    internal static void DrawDownTriangle(GeometryBatch geometry, float x, float y, float w, float h, ColorRgba color)
    {
        Vector2 p0 = new(x, y);
        Vector2 p1 = new(x + w, y);
        Vector2 p2 = new(x + (w * 0.5f), y + h);
        geometry.FillTriangle(p0, p1, p2, color);
    }

    private static void DrawDefaultCrest(GeometryBatch geometry, float cx, float cy, float r)
    {
        ColorRgba goldLight = new(244, 206, 114, 255);
        ColorRgba goldDark = new(166, 122, 48, 255);
        ColorRgba coreSlate = new(22, 32, 50, 255);
        ColorRgba ember = new(218, 92, 66, 255);

        Vector2 top = new(cx, cy - r);
        Vector2 right = new(cx + r, cy);
        Vector2 bottom = new(cx, cy + r);
        Vector2 left = new(cx - r, cy);
        Vector2 center = new(cx, cy);

        geometry.FillTriangle(top, right, center, goldLight);
        geometry.FillTriangle(left, top, center, new ColorRgba(214, 174, 86, 255));
        geometry.FillTriangle(right, bottom, center, goldDark);
        geometry.FillTriangle(center, bottom, left, new ColorRgba(128, 92, 34, 255));

        float inner = r * 0.46f;
        geometry.FillTriangle(new Vector2(cx, cy - inner), new Vector2(cx + inner, cy), new Vector2(cx, cy + inner), coreSlate);
        geometry.FillTriangle(new Vector2(cx, cy - inner), new Vector2(cx, cy + inner), new Vector2(cx - inner, cy), coreSlate);
        geometry.FillCircle(center, r * 0.22f, ember, 12);
    }

    private static void DrawServerGlobe(GeometryBatch geometry, float cx, float cy, float r)
    {
        ColorRgba ringGlow = new(68, 194, 178, 90);
        ColorRgba tealLight = new(96, 214, 198, 255);
        ColorRgba tealDark = new(34, 112, 126, 255);
        ColorRgba beacon = new(244, 208, 118, 255);

        Vector2 center = new(cx, cy);
        geometry.FillCircle(center, r * 0.94f, tealDark, 24);
        geometry.DrawCircle(center, r * 0.94f, tealLight, 24, 1.5f);
        geometry.DrawCircle(center, r * 1.12f, ringGlow, 24, 1f);

        geometry.DrawLine(new Vector2(cx - (r * 0.85f), cy), new Vector2(cx + (r * 0.85f), cy), tealLight, 1.2f);
        geometry.DrawLine(new Vector2(cx, cy - (r * 0.85f)), new Vector2(cx, cy + (r * 0.85f)), tealLight, 1.2f);
        geometry.FillCircle(new Vector2(cx, cy - (r * 0.34f)), r * 0.20f, beacon, 12);
    }

    private static void DrawLocalCube(GeometryBatch geometry, float cx, float cy, float r, string packId)
    {
        uint hash = HashPackId(packId);
        (ColorRgba topCol, ColorRgba leftCol, ColorRgba rightCol, ColorRgba accent) = s_localPalettes[(int)(hash % (uint)s_localPalettes.Length)];

        float dx = r * 0.88f;
        float dy = r * 0.48f;
        float h = r * 0.92f;

        Vector2 topCenter = new(cx, cy - (h * 0.86f));
        Vector2 topLeft = new(cx - dx, cy - (h * 0.36f));
        Vector2 topRight = new(cx + dx, cy - (h * 0.36f));
        Vector2 midCenter = new(cx, cy + (dy * 0.26f));
        Vector2 botLeft = new(cx - dx, cy + (h * 0.64f));
        Vector2 botRight = new(cx + dx, cy + (h * 0.64f));
        Vector2 botCenter = new(cx, cy + h);

        // Top face
        geometry.FillTriangle(topCenter, topRight, midCenter, topCol);
        geometry.FillTriangle(topCenter, midCenter, topLeft, topCol);

        // Left face
        geometry.FillTriangle(topLeft, midCenter, botCenter, leftCol);
        geometry.FillTriangle(topLeft, botCenter, botLeft, leftCol);

        // Right face
        geometry.FillTriangle(midCenter, topRight, botRight, rightCol);
        geometry.FillTriangle(midCenter, botRight, botCenter, rightCol);

        // Top gemstone/ribbon accent diamond
        float ax = dx * 0.42f;
        float ay = dy * 0.42f;
        Vector2 ac = new(cx, (topCenter.Y + midCenter.Y) * 0.5f);
        geometry.FillTriangle(new Vector2(ac.X, ac.Y - ay), new Vector2(ac.X + ax, ac.Y), new Vector2(ac.X, ac.Y + ay), accent);
        geometry.FillTriangle(new Vector2(ac.X, ac.Y - ay), new Vector2(ac.X, ac.Y + ay), new Vector2(ac.X - ax, ac.Y), accent);
    }

    private static uint HashPackId(string packId)
    {
        uint hash = 2166136261u;
        for (int i = 0; i < packId.Length; i++)
        {
            hash ^= packId[i];
            hash *= 16777619u;
        }

        return hash;
    }
}
