// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The moment an achievement is earned (ADR-108): a banner under the other top banners that covers no control and takes
/// no input. Several earned together show one after another.
/// </summary>
internal sealed class AchievementBannerWidget
{
    /// <summary>Seconds one banner stays.</summary>
    public const float ShowSeconds = 3.5f;

    private const float FadeSeconds = 0.6f;
    private const float Height = 58f;
    private const float PadX = 28f;
    private const float NameScale = 1.3f;

    private readonly CachedLabel<(string Id, int Version)> _name = new();
    private string _id = string.Empty;
    private float _remaining;
    private bool _held;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.AchievementTop;

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font, int viewportWidth) =>
        this.IsVisible ? new TopCard(this.Box(font, viewportWidth).Width, Height) : default;

    /// <summary>Gets whether a banner shows.</summary>
    public bool IsVisible => _remaining > 0f || _held;

    /// <summary>Gets the bottom edge of the banner, or <c>0</c> while it is hidden.</summary>
    public float VisibleBottom => this.IsVisible ? this.Top + Height : 0f;

    /// <summary>Gets the id shown.</summary>
    internal string AchievementId => _id;

    /// <summary>Shows the banner of <paramref name="achievementId"/>.</summary>
    public void Show(string achievementId, bool hold = false)
    {
        _id = achievementId;
        _remaining = ShowSeconds;
        _held = hold;
    }

    /// <summary>Advances time and takes the next earned achievement when the banner is free.</summary>
    public void Step(float frameDt, IAchievementSession? session, bool covered = false)
    {
        // Behind a window the banner waits, and keeps its full time for later.
        _remaining = !covered ? MathF.Max(0f, _remaining - MathF.Max(0f, frameDt))
            : _remaining > 0f ? ShowSeconds : 0f;
        if (!this.IsVisible && session is not null && session.TryTakeEarnedAchievement(out string id))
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

        byte alpha = this.Alpha(235f);
        skin.DrawInset(spriteBatch, this.Box(font, viewportWidth), WithAlpha(UiPalette.WindowFill, alpha), WithAlpha(UiPalette.BorderActive, alpha));
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(255f);
        RectangleF box = this.Box(font, viewportWidth);
        ColorRgba outline = WithAlpha(UiPalette.TextOutline, alpha);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("hud.achievement_earned"), new RectangleF(box.X, box.Y + 4f, box.Width, 20f), WithAlpha(UiPalette.TextMuted, alpha), outline, 0.95f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, this.Name(), new RectangleF(box.X, box.Y + 26f, box.Width, 28f), WithAlpha(UiPalette.TextWarm, alpha), outline, NameScale);
    }

    private static ColorRgba WithAlpha(ColorRgba color, byte alpha) => new(color.R, color.G, color.B, alpha);

    private string Name() => _name.Get((_id, GameText.Current.Version), static k => AchievementText.Name(k.Id));

    private byte Alpha(float max) => _held ? (byte)max : (byte)(Math.Clamp(_remaining / FadeSeconds, 0f, 1f) * max);

    internal RectangleF Box(BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(font);
        float nameW = font.MeasureString(this.Name(), TextLayoutOptions.Default, NameScale).Width;
        float width = MathF.Min(MathF.Max(nameW + (PadX * 2f), 260f), viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.Top, width, Height);
    }
}
