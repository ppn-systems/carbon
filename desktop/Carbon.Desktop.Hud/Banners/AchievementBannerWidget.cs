// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The moment an achievement is earned (ADR-108): a plate with its medal under the other top banners, which covers no
/// control and takes no input. Several earned together show one after another; <see cref="AchievementBannerMotion"/> is its
/// timeline.
/// </summary>
internal sealed class AchievementBannerWidget
{
    /// <summary>Seconds one banner stays.</summary>
    public const float ShowSeconds = 3.5f;

    internal const float Height = 52f;

    private const float Pad = 16f;
    private const float Gap = 12f;
    private const float MinWidth = 240f;

    private static readonly ColorRgba s_bar = UiPalette.TextWarm;

    private readonly CachedLabel<(string Id, int Version)> _name = new();
    private string _id = string.Empty;
    private float _age;
    private float _remaining;
    private bool _held;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TopMargin;

    /// <summary>Gets or sets the ReduceMotion setting: the plate only fades.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font, int viewportWidth) =>
        this.IsVisible ? new TopCard(this.Box(font, viewportWidth).Width, Height) : default;

    /// <summary>Gets whether a banner shows.</summary>
    public bool IsVisible => _remaining > 0f || _held;

    /// <summary>Gets the bottom edge of the banner, or <c>0</c> while it is hidden.</summary>
    public float VisibleBottom => this.IsVisible ? this.Top + Height : 0f;

    /// <summary>Gets the id shown.</summary>
    internal string AchievementId => _id;

    private AchievementBannerMotion Motion => new(_age, _held ? ShowSeconds : _remaining, this.ReduceMotion);

    /// <summary>Shows the banner of <paramref name="achievementId"/>.</summary>
    public void Show(string achievementId, bool hold = false)
    {
        // A held banner is shown again every frame (previews); it comes in once.
        if (!(hold && _held && achievementId == _id))
        {
            _age = 0f;
        }

        _id = achievementId;
        _remaining = ShowSeconds;
        _held = hold;
    }

    /// <summary>Gives the place up: another banner waited long enough for it.</summary>
    public void Dismiss()
    {
        _remaining = 0f;
        _held = false;
    }

    /// <summary>Advances time and takes the next earned achievement when the banner is free.</summary>
    public void Step(float frameDt, IAchievementSession? achievements, bool covered = false)
    {
        // Behind a window the banner waits, and keeps its full time for later.
        float dt = MathF.Max(0f, frameDt);
        _age = covered ? 0f : _age + dt;
        _remaining = !covered ? MathF.Max(0f, _remaining - dt)
            : _remaining > 0f ? ShowSeconds : 0f;
        if (!this.IsVisible && achievements is not null && achievements.TryTakeEarnedAchievement(out string id))
        {
            this.Show(id);
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!this.IsVisible)
        {
            return;
        }

        HudPlate.Draw(spriteBatch, skin, this.Placed(font, viewportWidth), edge: s_bar, opacity: this.Motion.Opacity);
    }

    public void DrawGeometry(GeometryBatch batch, BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return;
        }

        RectangleF box = this.Placed(font, viewportWidth);
        AchievementMedal.Draw(batch, new Vector2(box.X + Pad, box.Y + ((Height - AchievementMedal.Size) * 0.5f)), this.Motion.Opacity);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return;
        }

        float opacity = this.Motion.Opacity;
        RectangleF box = this.Placed(font, viewportWidth);
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        float x = box.X + Pad + AchievementMedal.Size + Gap;
        float width = box.Right - Pad - x;
        spriteBatch.DrawOutlinedString(font, GameText.Get("hud.achievement_earned"), new Vector2(x, box.Y + 7f), UiPalette.TextMuted.WithAlphaFactor(opacity), outline, UiMetrics.CaptionScale);
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, this.Name(), new Vector2(x, box.Y + 26f), width, UiPalette.TextWarm.WithAlphaFactor(opacity), outline, UiMetrics.TitleScale);
    }

    internal RectangleF Box(BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(font);
        float nameW = font.MeasureString(this.Name(), TextLayoutOptions.Default, UiMetrics.TitleScale).Width;
        float earnedW = font.MeasureString(GameText.Get("hud.achievement_earned"), TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float content = Pad + AchievementMedal.Size + Gap + MathF.Ceiling(MathF.Max(nameW, earnedW)) + Pad;
        float width = MathF.Min(MathF.Max(content, MinWidth), viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.Top, width, Height);
    }

    private RectangleF Placed(BitmapFont font, int viewportWidth)
    {
        RectangleF box = this.Box(font, viewportWidth);
        return new RectangleF(box.X, box.Y + this.Motion.OffsetY, box.Width, box.Height);
    }

    private string Name() => _name.Get((_id, GameText.Current.Version), static k => AchievementText.Name(k.Id));
}
