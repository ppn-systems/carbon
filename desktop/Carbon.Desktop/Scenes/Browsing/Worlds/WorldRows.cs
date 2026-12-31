// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight.Balloon;
using Carbon.Desktop.Scenes.Menus;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing.Worlds;

/// <summary>What the world list draws in its rows, or in the empty box when there are none.</summary>
internal sealed class WorldRows(LocalWorldList worlds, MenuListView view, UiScaleState ui)
{
    private readonly LocalWorldRowPainter _painter = new(view.VisibleRows);
    /// <summary>The height of the box that stands for a list with no world.</summary>
    public const float EmptyHeight = 220f;

    private const float EmblemTop = 16f;
    private const float EmblemHeight = 96f;
    private const float LineTop = 126f;

    private RectangleF _emptyBox;
    private GeometryCellCanvas? _canvas;

    /// <summary>Gets or sets the pictures of the worlds' lands; without them a row shows its emblem.</summary>
    public LandThumbnailTextures? Lands { get; set; }

    /// <summary>Gets the key of the line that stands for a list with no row: no world at all, or none the search finds.</summary>
    internal string EmptyKey => worlds.HasNone ? "singleplayer.empty" : "singleplayer.search_empty";

    /// <summary>Returns where Create stands in the empty box <paramref name="box"/>.</summary>
    public static RectangleF CreateIn(in RectangleF box) =>
        new(MathF.Floor(box.X + ((box.Width - 240f) * 0.5f)), box.Bottom - 56f, 240f, 40f);

    /// <summary>Places the box shown when there is no world.</summary>
    public void Layout(RectangleF emptyBox) => _emptyBox = emptyBox;

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (worlds.Items.Count == 0)
        {
            skin.DrawInset(spriteBatch, in _emptyBox, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }

        view.DrawSkins(spriteBatch, skin, worlds.SelectedIndex);
        if (this.Lands is not { } lands)
        {
            return;
        }

        for (int i = view.First; i < view.End; i++)
        {
            if (lands.Of(worlds.Items[i].Seed) is { } land)
            {
                RectangleF thumbnail = LocalWorldRowPainter.Thumbnail(view.Row(i));
                spriteBatch.Draw(land, in thumbnail, ColorRgba.White);
            }
        }
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, bool focused, float time)
    {
        if (worlds.HasNone)
        {
            this.DrawBalloon(geometry);
        }

        BitmapFont captionFont = ui.FontSet?.Caption ?? font;
        for (int i = view.First; i < view.End; i++)
        {
            RectangleF row = view.Row(i);
            bool selected = i == worlds.SelectedIndex;
            bool drawn = this.Lands?.Of(worlds.Items[i].Seed) is not null;
            _painter.DrawGeometry(geometry, captionFont, i - view.First, worlds.Items[i], in row, selected, i == view.Hovered, drawn);
            view.DrawFocus(geometry, i, selected && focused, time);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (worlds.Items.Count == 0)
        {
            RectangleF line = worlds.HasNone ? _emptyBox with { Y = _emptyBox.Y + LineTop, Height = 24f } : _emptyBox;
            UiText.DrawCenteredText(spriteBatch, font, GameText.Get(this.EmptyKey), in line, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        }

        BitmapFont titleFont = ui.FontSet?.Ui ?? font;
        BitmapFont captionFont = ui.FontSet?.Caption ?? font;
        for (int i = view.First; i < view.End; i++)
        {
            RectangleF row = view.Row(i);
            _painter.DrawTexts(spriteBatch, titleFont, captionFont, i - view.First, worlds.Items[i], in row, i == worlds.SelectedIndex);
        }
    }

    // The balloon that carries the hero between worlds, in cells that are each a whole number of window pixels.
    private void DrawBalloon(GeometryBatch geometry)
    {
        float cell = MathF.Max(1f, MathF.Floor(ui.Scale + 0.25f)) / ui.Scale;
        float footY = _emptyBox.Y + EmblemTop + EmblemHeight;
        // One canvas for the one batch of the menu, so a frame allocates nothing.
        _canvas ??= new GeometryCellCanvas(geometry);
        _canvas.CellSize = cell;
        _canvas.Origin = new Vector2(this.Snap(_emptyBox.X + (_emptyBox.Width * 0.5f)), this.Snap(footY));
        BalloonPose pose = new(Lean: 0, Burning: true, Flutter: 0, Night: false);
        BalloonPainter.PaintBack(_canvas, 0, 0, in pose);
        BalloonPainter.PaintFront(_canvas, 0, 0, in pose);
    }

    private float Snap(float units) => MathF.Round(units * ui.Scale) / ui.Scale;
}
