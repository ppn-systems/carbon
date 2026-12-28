// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// The lines under the land picture: what the mark is, and the widest lands, each with its map colour. Words and colours
/// are built when the picture or the language changes.
/// </summary>
internal sealed class LandLegend(Func<IVectorArtLibrary?> art)
{
    private const float LineHeight = 22f;
    private const float Swatch = 12f;
    private const float Indent = 24f;

    private readonly string[] _names = new string[LandPictureArtist.NamedLands];
    private readonly ColorRgba[] _colors = new ColorRgba[LandPictureArtist.NamedLands];
    private string _landing = string.Empty;
    private LandPicture? _worded;
    private int _language = -1;
    private int _count;

    /// <summary>Gets the height of the lines.</summary>
    public static float Height => (LandPictureArtist.NamedLands + 1) * LineHeight;

    /// <summary>Takes the words and colours of <paramref name="picture"/>.</summary>
    public void Follow(LandPicture picture)
    {
        int language = GameText.Current.Version;
        if (ReferenceEquals(picture, _worded) && language == _language)
        {
            return;
        }

        _worded = picture;
        _language = language;
        _landing = GameText.Get("singleplayer.land.landing");
        _count = Math.Min(picture.Widest.Length, _names.Length);
        for (int i = 0; i < _count; i++)
        {
            _names[i] = GameText.Get(GameText.BiomeKey(picture.Widest[i]));
            _colors[i] = MinimapPalette.GetBiomeColor(picture.Widest[i], art());
        }
    }

    /// <summary>Draws the sign of the mark and the colour squares, below <paramref name="top"/>.</summary>
    public void DrawGeometry(GeometryBatch geometry, float x, float top)
    {
        LandingSign.Draw(geometry, new Vector2(x + 6f, top + 15f), 0.7f);
        for (int i = 0; i < _count; i++)
        {
            RectangleF square = new(x, top + ((i + 1) * LineHeight) + 3f, Swatch, Swatch);
            geometry.FillRectangle(in square, _colors[i]);
            geometry.DrawRectangle(in square, UiPalette.TextOutline, 1f);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, float x, float top)
    {
        spriteBatch.DrawOutlinedString(font, _landing, new Vector2(x + Indent, top), UiPalette.TextMuted, UiPalette.TextOutline, 1f);
        for (int i = 0; i < _count; i++)
        {
            Vector2 at = new(x + Indent, top + ((i + 1) * LineHeight));
            spriteBatch.DrawOutlinedString(font, _names[i], at, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        }
    }
}
