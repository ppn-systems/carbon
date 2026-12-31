// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Discovery;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Menu.Browsing.Servers;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing.Servers;

/// <summary>
/// The rows of the worlds heard nearby (ADR-203 D11): the group's heading, a world with its seats, and the line that says
/// nothing is heard. Each showing slot keeps its own built line.
/// </summary>
internal sealed class NearbyRowPainter(int slots)
{
    private const float SeatWidth = 7f;
    private const float SeatPitch = 11f;

    private readonly CachedText[] _lines = CachedText.CreateArray(slots);

    public static void DrawHeading(GeometryBatch geometry, in RectangleF b) =>
        geometry.FillRectangle(new RectangleF(b.X, b.Bottom - 7f, b.Width, 1f), MenuPalette.Divider);

    public static void DrawNone(GeometryBatch geometry, in RectangleF b)
    {
        geometry.DrawRectangle(in b, MenuPalette.DisabledBorder, 1f);
        DrawCall(geometry, new Vector2(b.X + 30f, b.Y + (b.Height * 0.5f)), MenuPalette.DisabledText);
    }

    public static void DrawWorld(GeometryBatch geometry, in RectangleF b, in ServerRow row, bool chosen)
    {
        LanWorld world = row.World!;
        RectangleF thumb = new(b.X + 8f, b.Y + 8f, 44f, 44f);
        geometry.FillRectangle(in thumb, UiPalette.SlotFill);
        geometry.DrawRectangle(in thumb, chosen ? UiPalette.BorderActive : UiPalette.BorderOuter, 1.5f);
        DrawCall(
            geometry,
            new Vector2(thumb.X + (thumb.Width * 0.5f), thumb.Y + (thumb.Height * 0.5f)),
            row.IsOtherVersion ? MenuPalette.DisabledText : UiPalette.Ember);

        if (row.IsOtherVersion)
        {
            return;
        }

        // A seat for each player that may be in, lit for each that is.
        int seats = Math.Min(world.Capacity, LanCall.MaxCapacity);
        float x = b.Right - 16f - (seats * SeatPitch);
        float y = b.Y + (b.Height * 0.5f) - 7f;
        for (int seat = 0; seat < seats; seat++)
        {
            RectangleF pip = new(x + (seat * SeatPitch), y, SeatWidth, 14f);
            geometry.FillRectangle(in pip, seat < world.Players ? MenuPalette.SuccessText : MenuPalette.MeterTrack);
        }
    }

    public void DrawTexts(
        SpriteBatch spriteBatch, BitmapFont font, int slot, in ServerRow row, bool deaf, in RectangleF b, bool chosen)
    {
        ColorRgba black = UiPalette.TextOutline;
        if (row.Kind == ServerRowKind.NearbyHeading)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, GameText.Get("multiplayer.lan_heading"), new Vector2(b.X + 2f, b.Bottom - 30f), b.Width, UiPalette.TextWarm, black, 1f);
            return;
        }

        if (row.Kind == ServerRowKind.NearbyNone)
        {
            float width = b.Width - 70f;
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, GameText.Get(deaf ? "multiplayer.lan_deaf" : "multiplayer.lan_none"),
                new Vector2(b.X + 58f, b.Y + 10f), width, UiPalette.TextPrimary, black, 1f);
            UiText.DrawTruncatedOutlinedString(
                spriteBatch, font, GameText.Get(deaf ? "multiplayer.lan_deaf_how" : "multiplayer.lan_none_how"),
                new Vector2(b.X + 58f, b.Y + 32f), width, UiPalette.TextMuted, black, 1f);
            return;
        }

        LanWorld world = row.World!;
        float textWidth = b.Width - 68f - 112f;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, row.Server!.Name, new Vector2(b.X + 64f, b.Y + 10f), textWidth,
            row.IsOtherVersion ? MenuPalette.DisabledText : chosen ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1f);
        string line = row.IsOtherVersion
            ? GameText.Get("multiplayer.lan_other_version_row")
            : _lines[slot].Format(
                "multiplayer.lan_players",
                new TextArg("count", world.Players),
                new TextArg("max", world.Capacity),
                new TextArg("address", world.Host));
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, line, new Vector2(b.X + 64f, b.Y + 32f), row.IsOtherVersion ? b.Width - 76f : textWidth,
            row.IsOtherVersion ? MenuPalette.WarningText : UiPalette.TextMuted, black, 1f);
    }

    // A point that calls: a dot with two arcs on either side of it.
    private static void DrawCall(GeometryBatch geometry, Vector2 at, ColorRgba color)
    {
        geometry.FillRectangle(new RectangleF(at.X - 2.5f, at.Y - 2.5f, 5f, 5f), color);
        for (int ring = 1; ring <= 2; ring++)
        {
            float radius = 4f + (ring * 5f);
            DrawArc(geometry, at, radius, -0.8f, color);
            DrawArc(geometry, at, radius, MathF.PI - 0.8f, color);
        }
    }

    private static void DrawArc(GeometryBatch geometry, Vector2 centre, float radius, float from, ColorRgba color)
    {
        const int Segments = 6;
        const float Sweep = 1.6f;
        Vector2 last = centre + (radius * new Vector2(MathF.Cos(from), MathF.Sin(from)));
        for (int i = 1; i <= Segments; i++)
        {
            float angle = from + (Sweep * i / Segments);
            Vector2 next = centre + (radius * new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            geometry.DrawLine(last, next, color, 2f);
            last = next;
        }
    }
}
