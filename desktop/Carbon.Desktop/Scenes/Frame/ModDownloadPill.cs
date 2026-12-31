// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>The pill in the top right corner while the server's resource packs download (ADR-071).</summary>
internal sealed class ModDownloadPill
{
    private readonly CachedText _text = new();

    /// <summary>Draws the pill over the screen; <paramref name="projection"/> maps canvas units.</summary>
    public void Draw(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GeometryBatch geometry,
        BitmapFont font,
        in Matrix4x4 projection,
        int canvasWidth,
        in ModAssetSyncProgress progress)
    {
        int percent = (int)MathF.Round(progress.Fraction * 100f);
        string text = _text.Format(
            "hud.mod_sync_progress",
            new TextArg("done", progress.CompletedFiles),
            new TextArg("total", progress.TotalFiles),
            new TextArg("percent", percent));
        float textWidth = font.MeasureString(text, TextLayoutOptions.Default, 0.86f).Width;
        float boxWidth = MathF.Min(MathF.Max(230f, textWidth + 28f), canvasWidth - 28f);
        RectangleF box = new(MathF.Floor(canvasWidth - boxWidth - 14f), 10f, boxWidth, 32f);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        HudPlate.Draw(spriteBatch, skin, in box, accent: UiPalette.Ember);
        spriteBatch.End();

        geometry.Begin(projection);
        RectangleF track = new(box.X + 10f, box.Bottom - 7f, box.Width - 20f, 3f);
        geometry.FillRectangle(in track, UiPalette.BarTrack);
        float fillWidth = track.Width * progress.Fraction;
        if (fillWidth >= 1f)
        {
            RectangleF fill = new(track.X, track.Y, fillWidth, track.Height);
            geometry.FillRectangle(in fill, new ColorRgba(82, 188, 134, 255));
        }

        geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: projection);
        RectangleF textBox = new(box.X, box.Y, box.Width, box.Height - 5f);
        UiText.DrawCenteredText(spriteBatch, font, text, in textBox, UiPalette.TextWarm, UiPalette.TextOutline, 0.86f);
        spriteBatch.End();
    }
}
