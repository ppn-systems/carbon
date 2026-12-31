// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>
/// Draws an inn's board (ADR-212 D5): for each way an arrow that points it, what lies there, and the direction and
/// distance in words. A village is named only when the player has seen it.
/// </summary>
internal sealed class InnBoardWidget(KnownVillages? villages)
{
    private static readonly string[] s_bearings =
    [
        "inn_board.north", "inn_board.north_east", "inn_board.east", "inn_board.south_east",
        "inn_board.south", "inn_board.south_west", "inn_board.west", "inn_board.north_west",
    ];

    private (BoardReading? Reading, (int X, int Y) Tile, int Version, (ulong, int, int) Seen) _key;
    private bool _made;
    private readonly string[] _titles = new string[InnBoardLayout.Cards];
    private readonly string[] _ways = new string[InnBoardLayout.Cards];
    private readonly int[] _points = new int[InnBoardLayout.Cards];

    public void Render(in HudWindowFrame f, BoardReading? reading, (int X, int Y) tile, bool pointerDown)
    {
        this.Word(reading, tile);
        RectangleF panel = InnBoardLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        RectangleF close = InnBoardLayout.Close(in panel);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        for (int i = 0; i < InnBoardLayout.Cards; i++)
        {
            RectangleF card = InnBoardLayout.Card(in panel, i);
            UiSurface.DrawCard(f.SpriteBatch, f.Skin, in card);
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        for (int i = 0; i < InnBoardLayout.Cards; i++)
        {
            DrawArrow(f.Geometry, InnBoardLayout.Card(in panel, i), _points[i]);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        ColorRgba outline = UiPalette.TextOutline;
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, GameText.Get("inn_board.title"), panel.X + UiMetrics.WindowInset, panel.Y, panel.Width - 80f);
        for (int i = 0; i < InnBoardLayout.Cards; i++)
        {
            RectangleF card = InnBoardLayout.Card(in panel, i);
            float left = card.X + InnBoardLayout.Arrow + 16f;
            float width = card.Right - left - UiMetrics.CardInset;
            float top = _ways[i].Length == 0 ? 15f : 6f;
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, _titles[i], new Vector2(left, card.Y + top), width,
                _points[i] < 0 ? UiPalette.TextMuted : UiPalette.TextPrimary, outline, UiMetrics.BodyScale);
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, _ways[i], new Vector2(left, card.Y + 26f), width, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
        }

        f.SpriteBatch.End();
    }

    /// <summary>Gets the line and the way of a card, as last worded.</summary>
    internal (string Title, string Way) Says(int card) => (_titles[card], _ways[card]);

    // Worded once for an answer, a language and what the player has seen.
    internal void Word(BoardReading? reading, (int X, int Y) tile)
    {
        (BoardReading?, (int, int), int, (ulong, int, int)) key = (reading, tile, GameText.Current.Version, villages?.Revision ?? default);
        if (_made && _key == key)
        {
            return;
        }

        _made = true;
        _key = key;
        if (reading is not { } read)
        {
            (_titles[0], _titles[1]) = (GameText.Get("inn_board.reading"), GameText.Get("inn_board.reading"));
            (_ways[0], _ways[1]) = (string.Empty, string.Empty);
            (_points[0], _points[1]) = (-1, -1);
            return;
        }

        string village = read.Village.Found && villages?.NameAt(read.Village.TileX, read.Village.TileY) is { } name
            ? name
            : GameText.Get("inn_board.village");
        this.Fill(0, read.Village, tile, village, "inn_board.no_village");
        this.Fill(1, read.Cave, tile, GameText.Get("inn_board.cave"), "inn_board.no_cave");
    }

    private void Fill(int card, Waymark mark, (int X, int Y) from, string title, string none)
    {
        if (!mark.Found)
        {
            (_titles[card], _ways[card], _points[card]) = (GameText.Get(none), string.Empty, -1);
            return;
        }

        int bearing = mark.Bearing(from.X, from.Y);
        _titles[card] = title;
        _ways[card] = GameText.Format(
            "inn_board.way",
            new TextArg("bearing", GameText.Get(s_bearings[bearing])),
            new TextArg("tiles", mark.Tiles(from.X, from.Y)));
        _points[card] = bearing;
    }

    // A compass needle that points the way; a short bar where there is nothing to point to.
    private static void DrawArrow(GeometryBatch batch, RectangleF card, int bearing)
    {
        Vector2 centre = new(card.X + 8f + (InnBoardLayout.Arrow * 0.5f), card.Y + (card.Height * 0.5f));
        if (bearing < 0)
        {
            batch.FillRectangle(new RectangleF(centre.X - 6f, centre.Y - 1f, 12f, 2f), UiPalette.TextMuted);
            return;
        }

        float turn = bearing * (MathF.PI / 4f);
        Vector2 ahead = new(MathF.Sin(turn), -MathF.Cos(turn));
        Vector2 side = new(-ahead.Y, ahead.X);
        Vector2 tip = centre + (ahead * 13f);
        Vector2 tail = centre - (ahead * 11f);
        Vector2 notch = centre - (ahead * 4f);
        batch.FillTriangle(tip, tail - (side * 8f), notch, UiPalette.EmberLight);
        batch.FillTriangle(tip, notch, tail + (side * 8f), UiPalette.EmberDark);
    }
}
