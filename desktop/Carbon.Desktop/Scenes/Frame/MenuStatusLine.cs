// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Ui.Menu;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>The one line a menu screen says how things went on, and the plate behind it.</summary>
internal sealed class MenuStatusLine
{
    /// <summary>Gets the text shown; empty for none.</summary>
    public string Message { get; private set; } = string.Empty;

    /// <summary>Gets whether the line is framed and coloured as a fault.</summary>
    public bool IsError { get; private set; }

    /// <summary>Gets whether there is a line to show.</summary>
    public bool IsShown => this.Message.Length > 0;

    /// <summary>Shows <paramref name="message"/>; an empty one takes the line away.</summary>
    public void Set(string message, bool isError)
    {
        this.Message = message ?? string.Empty;
        this.IsError = isError;
    }

    /// <summary>Gets where the plate stands: at the foot of the middle band, or inside the card.</summary>
    public static RectangleF Place(in MenuShape shape, in RectangleF card, int canvasWidth, int canvasHeight) =>
        shape.Kind == MenuShapeKind.Bands
            ? new RectangleF(MathF.Floor((canvasWidth - 620f) * 0.5f), shape.BandBottom(canvasHeight) - 36f, 620f, 28f)
            : new RectangleF(card.X + 28f, card.Bottom - 46f, card.Width - 56f, 30f);

    /// <summary>Draws the plate.</summary>
    public void DrawPlate(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF plate)
    {
        if (this.IsShown)
        {
            HudPlate.Draw(spriteBatch, skin, in plate, edge: this.IsError ? UiPalette.DangerBorder : default);
        }
    }

    /// <summary>Draws the text on the plate, cut to fit it.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF plate)
    {
        if (this.IsShown)
        {
            UiText.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                this.Message,
                new System.Numerics.Vector2(plate.X + 12f, plate.Y + 7f),
                plate.Width - 22f,
                this.IsError ? MenuPalette.ErrorText : UiPalette.TextPrimary,
                UiPalette.TextOutline);
        }
    }
}
