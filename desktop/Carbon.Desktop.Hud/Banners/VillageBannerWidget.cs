// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The name of the village the hero walks into, and the land it lies in: two lines on the world, without a plate and
/// without a sound (ADR-152 D5). <see cref="AchievementBannerMotion"/> is its timeline, as for the other small banners.
/// </summary>
internal sealed class VillageBannerWidget
{
    /// <summary>Seconds the banner stays.</summary>
    public const float ShowSeconds = 3f;

    internal const float Height = 52f;

    private const float NameScale = 1.5f;
    private const float NameHeight = 32f;

    private (ulong Seed, PointOfInterest Village, int Version) _written;
    private BitmapFont? _font;
    private string _name = string.Empty;
    private string _land = string.Empty;
    private float _width;
    private ulong _seed;
    private PointOfInterest _village;
    private float _age;
    private float _remaining;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TopMargin;

    /// <summary>Gets or sets the ReduceMotion setting: the words only fade.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets whether a banner shows.</summary>
    public bool IsVisible => _remaining > 0f;

    /// <summary>Gets the bottom edge of the banner, or <c>0</c> while it is hidden.</summary>
    public float VisibleBottom => this.IsVisible ? this.Top + Height : 0f;

    /// <summary>Gets the motion of this frame (tests).</summary>
    internal AchievementBannerMotion Motion => new(_age, _remaining, this.ReduceMotion);

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font)
    {
        if (!this.IsVisible)
        {
            return default;
        }

        this.Write(font);
        return new TopCard(_width, Height);
    }

    /// <summary>Shows the banner of a village.</summary>
    public void Show(ulong seed, PointOfInterest village)
    {
        _seed = seed;
        _village = village;
        _age = 0f;
        _remaining = ShowSeconds;
    }

    /// <summary>Gives the place up: another banner waited long enough for it.</summary>
    public void Dismiss() => _remaining = 0f;

    /// <summary>Advances time; a banner that is covered or waits for room keeps its full time.</summary>
    public void Step(float frameDt, bool covered = false)
    {
        if (!this.IsVisible)
        {
            return;
        }

        float dt = MathF.Max(0f, frameDt);
        _age = covered ? 0f : _age + dt;
        _remaining = covered ? ShowSeconds : MathF.Max(0f, _remaining - dt);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (!this.IsVisible)
        {
            return;
        }

        this.Write(font);
        AchievementBannerMotion motion = this.Motion;
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(motion.Opacity);
        float x = MathF.Floor((viewportWidth - _width) * 0.5f);
        float y = this.Top + motion.OffsetY;
        UiText.DrawCenteredText(
            spriteBatch, font, _name, new RectangleF(x, y, _width, NameHeight), UiPalette.TextWarm.WithAlphaFactor(motion.Opacity), outline, NameScale);
        UiText.DrawCenteredText(
            spriteBatch, font, _land, new RectangleF(x, y + NameHeight, _width, Height - NameHeight),
            UiPalette.TextPrimary.WithAlphaFactor(motion.Opacity), outline, UiMetrics.BodyScale);
    }

    // The words are read once per village, language and font.
    private void Write(BitmapFont font)
    {
        (ulong, PointOfInterest, int) now = (_seed, _village, GameText.Current.Version);
        if (ReferenceEquals(_font, font) && _written.Equals(now))
        {
            return;
        }

        _font = font;
        _written = now;
        _name = VillageNames.Of(_seed, _village.Type, _village.TileX, _village.TileY);
        _land = GameText.Get(WorldMapLandmarkNames.Key(_village.Type));
        _width = MathF.Ceiling(MathF.Max(
            font.MeasureString(_name, TextLayoutOptions.Default, NameScale).Width,
            font.MeasureString(_land, TextLayoutOptions.Default, UiMetrics.BodyScale).Width));
    }
}
