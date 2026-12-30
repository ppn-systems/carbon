// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>Measures the names of the marks, has them placed and draws the ones that found room.</summary>
internal sealed class WorldMapLabelPainter
{
    private const float MaxNameWidth = 130f;
    private const float NameHeight = 13f;

    private readonly Vector2[] _sizes = new Vector2[MapMarkList.Capacity];
    private readonly RectangleF[] _places = new RectangleF[MapMarkList.Capacity];

    /// <summary>Draws the names of <paramref name="marks"/> (lowest rank first) inside <paramref name="plot"/>.</summary>
    public void Draw(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<MapMark> marks, in WorldMapPlot plot)
    {
        for (int i = 0; i < marks.Length; i++)
        {
            MapMark mark = marks[i];
            _sizes[i] = mark.Name is null
                ? Vector2.Zero
                : new Vector2(MathF.Min(MaxNameWidth, MathF.Ceiling(font.MeasureString(mark.Name, TextLayoutOptions.Default, mark.NameScale).Width) + 2f), NameHeight);
        }

        MapNamePlacer.Place(marks, _sizes, in plot, _places);
        for (int i = 0; i < marks.Length; i++)
        {
            MapMark mark = marks[i];
            RectangleF place = _places[i];
            if (mark.Name is not null && place.Width > 0f)
            {
                UiText.DrawTruncatedOutlinedString(
                    spriteBatch, font, mark.Name, new Vector2(place.X, place.Y - 1f), place.Width, mark.NameColor, UiPalette.TextOutline, mark.NameScale);
            }
        }
    }
}
