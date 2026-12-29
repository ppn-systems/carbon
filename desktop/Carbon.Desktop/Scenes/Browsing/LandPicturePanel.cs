// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>The land picture beside the world form: where it stands and how it is drawn.</summary>
internal sealed class LandPicturePanel(LandPreview preview, LandLegend legend) : IDisposable
{
    private const float Gap = 32f;
    private const float Margin = 20f;
    private const float Largest = 344f;
    private const float Smallest = 180f;
    private const float Frame = 6f;
    private const float NoteLineHeight = 22f;
    private const float LegendGap = 10f;

    private static readonly ColorRgba s_dimmed = new(96, 100, 118, 255);
    private readonly LandTexture _texture = new();
    private RectangleF _map;
    private string _header = string.Empty;
    private string _drawing = string.Empty;
    private string[] _any = [];
    private int _language = -1;

    /// <summary>Gets what belongs beside the field.</summary>
    internal LandPreview Preview => preview;

    /// <summary>Gets the square of the map; empty when the window has no room for it.</summary>
    internal RectangleF Map => _map;

    public void Load(IGraphicsDevice device) => _texture.Load(device);

    /// <summary>
    /// Places a column of <paramref name="columnWidth"/> and the map right of it, the two centred as one pair; with no
    /// room for a map the column is centred alone. Returns the column's left edge.
    /// </summary>
    public float Layout(float columnWidth, float canvasWidth, float top, float bottom)
    {
        float room = canvasWidth - columnWidth - Gap - (Frame * 2f) - (Margin * 2f);
        float size = MathF.Floor(MathF.Min(MathF.Min(room, Largest), bottom - top - LandLegend.Height - LegendGap - Frame - 4f));
        if (size < Smallest)
        {
            _map = default;
            return MathF.Floor((canvasWidth - columnWidth) * 0.5f);
        }

        float left = MathF.Floor((canvasWidth - (columnWidth + Gap + size + (Frame * 2f))) * 0.5f);
        _map = new RectangleF(left + columnWidth + Gap + Frame, top, size, size);
        return left;
    }

    /// <summary>Takes the seed field's text for one frame.</summary>
    public void Update(string seed, float dt)
    {
        preview.Follow(seed, dt);
        int language = GameText.Current.Version;
        if (_language != language)
        {
            _language = language;
            _header = GameText.Get("singleplayer.land.header");
            _drawing = GameText.Get("singleplayer.land.drawing");
            _any = GameText.Get("singleplayer.land.any").Split('\n');
        }

        if (preview.Picture is { } picture)
        {
            legend.Follow(picture);
        }
    }

    /// <summary>Gives up the picture and frees the texture.</summary>
    public void Close()
    {
        preview.Close();
        _texture.Dispose();
    }

    public void Dispose() => this.Close();

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (!this.IsShown)
        {
            return;
        }

        // One plate under the map and, once there is a land to tell of, its legend.
        float legendHeight = preview.Picture is null ? 0f : LegendGap + LandLegend.Height;
        RectangleF frame = new(_map.X - Frame, _map.Y - Frame, _map.Width + (Frame * 2f), _map.Height + (Frame * 2f) + legendHeight);
        skin.DrawInset(spriteBatch, frame, UiPalette.PlateGlass, UiPalette.BorderSubtle);
        _texture.Show(preview.Picture);
        if (preview.Picture is not null && _texture.Value is { } texture)
        {
            spriteBatch.Draw(texture, in _map, preview.IsBehind ? s_dimmed : ColorRgba.White);
        }
    }

    public void DrawGeometry(GeometryBatch geometry)
    {
        if (!this.IsShown || preview.Picture is null)
        {
            return;
        }

        if (!preview.IsBehind)
        {
            LandingSign.Draw(geometry, new Vector2(_map.X + (_map.Width * 0.5f), _map.Y + (_map.Height * 0.5f)), 1f);
        }

        legend.DrawGeometry(geometry, _map.X + Frame, _map.Bottom + LegendGap);
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (!this.IsShown)
        {
            return;
        }

        spriteBatch.DrawOutlinedString(font, _header, new Vector2(_map.X - Frame, _map.Y - 29f), UiPalette.TextMuted, UiPalette.TextOutline, 1f);
        if (preview.Picture is not null)
        {
            legend.DrawTexts(spriteBatch, font, _map.X + Frame, _map.Bottom + LegendGap);
        }

        if (preview.IsAnyLand)
        {
            for (int i = 0; i < _any.Length; i++)
            {
                this.DrawNote(spriteBatch, font, _any[i], (i - ((_any.Length - 1) * 0.5f)) * NoteLineHeight);
            }
        }
        else if (preview.IsBehind)
        {
            this.DrawNote(spriteBatch, font, _drawing, 0f);
        }
    }

    // A panel with no land to tell of, and none on its way, is not shown.
    private bool IsShown => _map.Width > 0f && (preview.Picture is not null || preview.IsBehind || preview.IsAnyLand);

    // A line of a note in the middle of the map, moved down by offset.
    private void DrawNote(SpriteBatch spriteBatch, BitmapFont font, string note, float offset)
    {
        TextMeasureOutcome size = font.MeasureString(note, TextLayoutOptions.Default, 1f);
        Vector2 at = new(MathF.Floor(_map.X + ((_map.Width - size.Width) * 0.5f)), MathF.Floor(_map.Y + ((_map.Height - size.Height) * 0.5f) + offset));
        spriteBatch.DrawOutlinedString(font, note, at, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
    }
}
