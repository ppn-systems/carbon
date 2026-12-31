// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Server;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings.Diagnostics;

/// <summary>
/// The ping as the player reads it: four signal bars and the time, both in the colour of the step the server list uses.
/// Colour is not the only sign: the bars and the number say the same.
/// </summary>
internal sealed class PingChip
{
    /// <summary>The width of the plate.</summary>
    public const float Width = 82f;

    /// <summary>The height of the plate.</summary>
    public const float Height = 24f;

    private const int Bars = 4;
    private const float BarWidth = 3f;
    private const float BarPitch = 5f;
    private const float BarsLeft = 8f;
    private const float TextLeft = 32f;

    private readonly CachedText _value = new();

    /// <summary>Gets the step of <paramref name="reading"/>; unknown without a number.</summary>
    public static ConnectionQuality QualityOf(in PingReading reading) =>
        reading.State == PingState.Measured ? ConnectionSteps.Of(reading.Milliseconds) : ConnectionQuality.Unknown;

    /// <summary>Gets the words of <paramref name="reading"/>.</summary>
    public string TextOf(in PingReading reading) => reading.State == PingState.Measured
        ? _value.Format("debug.ping_value", new TextArg("ms", Math.Min(reading.Milliseconds, 9999)))
        : GameText.Get("debug.ping_unknown");

    /// <summary>Draws the plate and the bars.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, in PingReading reading, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        HudPlate.Draw(spriteBatch, skin, in rect, opacity: opacity);
        ConnectionQuality quality = QualityOf(in reading);
        int lit = ConnectionSteps.Bars(quality);
        float foot = rect.Bottom - 5f;
        for (int bar = 0; bar < Bars; bar++)
        {
            float height = 4f + (bar * 3.5f);
            ColorRgba color = bar < lit ? ConnectionSteps.Color(quality) : MenuPalette.MeterTrack;
            skin.DrawFill(spriteBatch, new RectangleF(rect.X + BarsLeft + (bar * BarPitch), foot - height, BarWidth, height), color.WithAlphaFactor(opacity));
        }
    }

    /// <summary>Draws the time beside the bars, in the caption size of the font the HUD around it uses, to share its draw call.</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF rect, in PingReading reading, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        string text = this.TextOf(in reading);
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale);
        ColorRgba color = reading.State == PingState.Measured ? ConnectionSteps.Color(QualityOf(in reading)) : UiPalette.TextMuted;
        Vector2 at = new(rect.X + TextLeft, rect.Y + MathF.Floor((rect.Height - size.Height) * 0.5f));
        spriteBatch.DrawOutlinedString(font, text, at, color.WithAlphaFactor(opacity), UiPalette.TextOutline.WithAlphaFactor(opacity), UiMetrics.CaptionScale);
    }
}
