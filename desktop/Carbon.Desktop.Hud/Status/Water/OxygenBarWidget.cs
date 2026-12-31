// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Status.Vitals;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.Water;

/// <summary>
/// The oxygen bar (ADR-032 D13): shown while diving and until the breath has refilled, just above the vitals
/// (<see cref="HudBarLayout.GetOxygenBarRect"/>). It turns red and pulses when the breath is nearly gone, and reads
/// "Out of air!" once the player is drowning. All text comes from the <c>[water]</c> section.
/// </summary>
internal sealed class OxygenBarWidget
{
    /// <summary>The fraction of the breath below which the bar warns.</summary>
    internal const float LowFraction = 0.25f;

    private static readonly MeterColors s_air = new(new(70, 176, 208), new(30, 112, 156), new(20, 76, 112), new(176, 232, 248));

    private readonly CachedText _label = new();

    /// <summary>Draws the bar's frame and fill.</summary>
    /// <param name="batch">The screen-space geometry batch.</param>
    /// <param name="water">The local water view.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="time">Animation time in seconds.</param>
    public static void DrawGeometry(GeometryBatch batch, in WaterView water, int viewportWidth, int viewportHeight, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!water.ShowsOxygen)
        {
            return;
        }

        RectangleF rect = HudBarLayout.GetOxygenBarRect(viewportWidth, viewportHeight);
        bool low = water.OxygenFraction < LowFraction;
        MeterColors colors = low ? MeterColors.Health : s_air;
        if (low)
        {
            byte pulse = (byte)(190 + (65 * (0.5f + (0.5f * MathF.Sin(time * 9f)))));
            colors = colors with { Light = colors.Light with { A = pulse }, Mid = colors.Mid with { A = pulse }, Dark = colors.Dark with { A = pulse } };
        }

        // A notch every fifth of the breath, so the player can read how long is left at a glance.
        MeterPainter.Draw(batch, in rect, water.OxygenFraction, water.OxygenFraction, default, in colors, 0.2f, MeterPainter.Rim);
    }

    /// <summary>Draws the bar's label: seconds of air left, or the drowning warning.</summary>
    /// <param name="spriteBatch">The sprite batch.</param>
    /// <param name="font">The HUD font.</param>
    /// <param name="water">The local water view.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in WaterView water, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!water.ShowsOxygen)
        {
            return;
        }

        RectangleF rect = HudBarLayout.GetOxygenBarRect(viewportWidth, viewportHeight);
        string text = this.Label(in water);
        UiText.DrawCenteredText(
            spriteBatch,
            font,
            text,
            rect,
            water.OxygenSeconds <= 0f ? UiPalette.TextWarm : UiPalette.TextPrimary,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }

    /// <summary>Gets the label for a water view: "Out of air!" at zero, otherwise the whole seconds left.</summary>
    /// <param name="water">The local water view.</param>
    /// <returns>The localized label.</returns>
    internal string Label(in WaterView water) => water.OxygenSeconds <= 0f
        ? GameText.Get("water.out_of_air")
        : _label.Format("water.oxygen_left", new TextArg("seconds", (long)MathF.Ceiling(water.OxygenSeconds)));
}
