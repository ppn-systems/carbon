// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Status.Vitals;

/// <summary>The slim bar of a soak in a hot spring (ADR-213 D5): how far the ten seconds are.</summary>
internal sealed class SoakBarWidget
{
    private static readonly MeterColors s_warm = new(new(122, 222, 214), new(52, 158, 166), new(30, 98, 116), new(220, 252, 246));

    private const float PlatePadding = 5f;

    private uint _serial;
    private float _since;

    /// <summary>Draws the slim plate the words and the bar lie on: stones are under them.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, INeedsView needs, bool journeying, int viewportWidth, int viewportHeight, float time)
    {
        if (!this.TryProgress(needs, journeying, time, out _))
        {
            return;
        }

        RectangleF rect = BottomBarLayout.GetSoakBarRect(viewportWidth, viewportHeight);
        RectangleF plate = new(
            rect.X - PlatePadding,
            rect.Y - BottomBarLayout.JourneyBarHeight - PlatePadding,
            rect.Width + (PlatePadding * 2f),
            rect.Height + (BottomBarLayout.JourneyBarHeight * 2f) + 3f + (PlatePadding * 2f));
        HudPlate.Draw(spriteBatch, skin, in plate);
    }

    /// <summary>Draws the bar.</summary>
    public void DrawGeometry(GeometryBatch batch, INeedsView needs, bool journeying, int viewportWidth, int viewportHeight, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!this.TryProgress(needs, journeying, time, out float progress))
        {
            return;
        }

        RectangleF rect = BottomBarLayout.GetSoakBarRect(viewportWidth, viewportHeight);
        MeterPainter.Draw(batch, in rect, progress, progress, default, in s_warm, 0f, MeterPainter.Rim);
    }

    /// <summary>Draws what is happening above the bar and what it asks under it.</summary>
    public void DrawText(
        SpriteBatch spriteBatch, BitmapFont font, INeedsView needs, bool journeying, int viewportWidth, int viewportHeight, float time)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (!this.TryProgress(needs, journeying, time, out _))
        {
            return;
        }

        RectangleF rect = BottomBarLayout.GetSoakBarRect(viewportWidth, viewportHeight);
        RectangleF title = new(rect.X, rect.Y - BottomBarLayout.JourneyBarHeight, rect.Width, BottomBarLayout.JourneyBarHeight);
        UiText.DrawCenteredText(
            spriteBatch, font, GameText.Get("spring.soaking"), title, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        RectangleF hint = new(rect.X, rect.Bottom + 3f, rect.Width, BottomBarLayout.JourneyBarHeight);
        UiText.DrawCenteredText(
            spriteBatch, font, GameText.Get("spring.stay_still"), hint, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    // The bar counts from the first frame that shows this soak. A journey being prepared has the place to itself.
    private bool TryProgress(INeedsView needs, bool journeying, float time, out float progress)
    {
        ArgumentNullException.ThrowIfNull(needs);
        uint length = needs.SoakMilliseconds;
        if (length == 0U || journeying)
        {
            progress = 0f;
            return false;
        }

        if (needs.SoakSerial != _serial || time < _since)
        {
            _serial = needs.SoakSerial;
            _since = time;
        }

        progress = Math.Clamp((time - _since) * 1000f / length, 0f, 1f);
        return true;
    }
}
