// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The level-up moment: a banner at the top centre with the new level and, when there are points to spend, how many
/// and the key that opens them. Shown for <see cref="ShowSeconds"/> after the level rises; it fades out at the end.
/// </summary>
internal sealed class LevelUpBannerWidget
{
    /// <summary>Seconds the banner stays.</summary>
    public const float ShowSeconds = 4f;

    private const float FadeSeconds = 0.6f;
    private const float Height = 66f;
    private const float PadX = 28f;
    private const float TitleScale = 1.6f;

    private readonly CachedText _title = new();
    private readonly CachedText _points = new();
    private float _remaining;
    private byte _realmTier = 1;
    private string _realmCode = "forsaken_stray";
    private bool _held;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.LevelUpTop;

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font, int viewportWidth) =>
        this.IsVisible ? new TopCard(this.Box(font, viewportWidth, 0, 0).Width, Height) : default;

    /// <summary>Gets whether the banner shows.</summary>
    public bool IsVisible => _remaining > 0f || _held;

    /// <summary>Gets the bottom edge of the banner, or <c>0</c> while it is hidden.</summary>
    public float VisibleBottom => this.IsVisible ? this.Top + Height : 0f;

    /// <summary>Shows the breakthrough banner for <paramref name="realmTier"/> and <paramref name="realmCode"/>.</summary>
    public void Show(byte realmTier, string realmCode, bool hold = false)
    {
        _realmTier = realmTier;
        _realmCode = string.IsNullOrEmpty(realmCode) ? "forsaken_stray" : realmCode;
        _remaining = ShowSeconds;
        _held = hold;
    }

    /// <summary>Advances the banner's time. Behind a window it waits, and keeps its full time for later.</summary>
    public void Step(float frameDt, bool covered = false)
    {
        if (covered)
        {
            _remaining = _remaining > 0f ? ShowSeconds : 0f;
            return;
        }

        _remaining = MathF.Max(0f, _remaining - MathF.Max(0f, frameDt));
    }

    /// <summary>Gets the title line.</summary>
    public string Title => _title.Format("hud.realm_breakthrough", new TextArg("realm", GameText.PowerRealmName(_realmCode)));

    /// <summary>Gets the subtitle hint line.</summary>
    public string PointsLine(ushort statPoints, ushort skillPoints)
    {
        _ = statPoints;
        _ = skillPoints;
        return _points.Format("hud.realm_breakthrough_sub", new TextArg("key", GameText.KeyName(GameAction.Inventory)));
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(235f);
        RectangleF box = this.Box(font, viewportWidth, statPoints, skillPoints);
        skin.DrawInset(spriteBatch, box, WithAlpha(UiPalette.WindowFill, alpha), WithAlpha(UiPalette.BorderActive, alpha));
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(255f);
        RectangleF box = this.Box(font, viewportWidth, statPoints, skillPoints);
        ColorRgba outline = WithAlpha(UiPalette.TextOutline, alpha);
        string points = this.PointsLine(statPoints, skillPoints);
        float titleH = points.Length == 0 ? box.Height : 38f;
        ColorRgba accent = PowerRealmPalette.Accent(_realmTier);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, this.Title, new RectangleF(box.X, box.Y + 2f, box.Width, titleH), WithAlpha(accent, alpha), outline, TitleScale);
        if (points.Length > 0)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, points, new RectangleF(box.X, box.Y + 38f, box.Width, 22f), WithAlpha(UiPalette.TextPrimary, alpha), outline, 0.95f);
        }
    }

    private static ColorRgba WithAlpha(ColorRgba color, byte alpha) => new(color.R, color.G, color.B, alpha);

    private byte Alpha(float max) => _held ? (byte)max : (byte)(Math.Clamp(_remaining / FadeSeconds, 0f, 1f) * max);

    private RectangleF Box(BitmapFont font, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        ArgumentNullException.ThrowIfNull(font);
        float titleW = font.MeasureString(this.Title, TextLayoutOptions.Default, TitleScale).Width;
        float pointsW = font.MeasureString(this.PointsLine(statPoints, skillPoints), TextLayoutOptions.Default, 0.95f).Width;
        float width = MathF.Min(MathF.Max(titleW, pointsW) + (PadX * 2f), viewportWidth - 24f);
        float height = Height;
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.Top, width, height);
    }
}
