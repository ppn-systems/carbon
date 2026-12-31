// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// The banner of a realm breakthrough: a band at the top centre with the new realm's name in its colour and the key that
/// opens the character sheet. It comes <see cref="DelaySeconds"/> after the realm rises, once the moment at the hero's feet
/// has opened, and stays <see cref="ShowSeconds"/>; <see cref="RealmBannerMotion"/> is its timeline.
/// </summary>
internal sealed class LevelUpBannerWidget
{
    /// <summary>Seconds the banner stays.</summary>
    public const float ShowSeconds = 4f;

    /// <summary>Seconds between the rise and the banner.</summary>
    public const float DelaySeconds = 0.5f;

    internal const float Height = 72f;
    internal const float LineWidth = 460f;

    private const float FadeEnd = 80f;
    private const float TitleScale = 1.5f;
    private const float PointsScale = 0.875f;
    private const int Motes = 24;
    private const float MoteSize = 3f;
    private const float MoteClearance = 10f;
    private const float MoteBand = 48f;

    private static readonly ColorRgba s_band = new(11, 15, 24, 240);

    private readonly CachedText _title = new();
    private readonly CachedText _points = new();
    private bool _live;
    private byte _realmTier = 1;
    private string _realmCode = "forsaken_stray";
    private bool _held;
    private float _age;

    /// <summary>Gets or sets the ReduceMotion setting: the banner only fades.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets or sets whether motes rise; off on Low graphics.</summary>
    public bool ShowMotes { get; set; } = true;

    /// <summary>Gets the seconds since the banner appeared.</summary>
    internal float Age => _age;

    private RealmBannerMotion Motion => new(_age, ShowSeconds - _age, _held, this.ReduceMotion);

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TopMargin;

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font, int viewportWidth) =>
        this.IsVisible ? new TopCard(this.Box(font, viewportWidth).Width, Height) : default;

    /// <summary>Gets whether the banner shows.</summary>
    public bool IsVisible => _live && _age >= 0f;

    /// <summary>Gets the bottom edge of the banner, or <c>0</c> while it is hidden.</summary>
    public float VisibleBottom => this.IsVisible ? this.Top + Height : 0f;

    /// <summary>Shows the breakthrough banner for <paramref name="realmTier"/> and <paramref name="realmCode"/>.</summary>
    public void Show(byte realmTier, string realmCode, bool hold = false)
    {
        // A held banner is shown again every frame (previews); its timeline runs on.
        if (!(hold && _live && _held && realmTier == _realmTier))
        {
            _age = -DelaySeconds;
        }

        _realmTier = realmTier;
        _realmCode = string.IsNullOrEmpty(realmCode) ? "forsaken_stray" : realmCode;
        _live = true;
        _held = hold;
    }

    /// <summary>Gives the place up: another banner waited long enough for it.</summary>
    public void Dismiss() => _live = false;

    /// <summary>Advances the banner's time. Behind a window it waits, and keeps its full time for later.</summary>
    public void Step(float frameDt, bool covered = false)
    {
        if (!_live)
        {
            return;
        }

        if (covered)
        {
            _age = 0f;
            return;
        }

        _age += MathF.Max(0f, frameDt);
        _live = _held || _age < ShowSeconds;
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

    /// <summary>Draws the line, the band with its faded ends and the rising motes.</summary>
    public void DrawGeometry(GeometryBatch batch, BitmapFont font, BitmapFont titleFont, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!this.IsVisible)
        {
            return;
        }

        RealmBannerMotion motion = this.Motion;
        RectangleF box = this.Box(font, viewportWidth);
        float centre = box.X + (box.Width * 0.5f);
        float middle = box.Y + (box.Height * 0.5f);
        float half = MathF.Round(box.Height * 0.5f * motion.Open);
        ColorRgba accent = PowerRealmPalette.Accent(_realmTier).WithAlphaFactor(motion.Opacity);

        if (half > 0f)
        {
            ColorRgba band = s_band.WithAlphaFactor(motion.Opacity);
            ColorRgba clear = band.WithAlphaFactor(0f);
            float left = box.X + FadeEnd;
            float right = box.Right - FadeEnd;
            float top = middle - half;
            float bottom = middle + half;
            batch.FillRectangle(new RectangleF(left, top, right - left, half * 2f), band);
            batch.FillTriangle(new Vector2(box.X, top), new Vector2(left, top), new Vector2(left, bottom), clear, band, band);
            batch.FillTriangle(new Vector2(box.X, top), new Vector2(left, bottom), new Vector2(box.X, bottom), clear, band, clear);
            batch.FillTriangle(new Vector2(right, top), new Vector2(box.Right, top), new Vector2(box.Right, bottom), band, clear, clear);
            batch.FillTriangle(new Vector2(right, top), new Vector2(box.Right, bottom), new Vector2(right, bottom), band, clear, band);
        }

        // The line grows from the centre, then parts into the band's two edges.
        float length = MathF.Round(MathF.Min(LineWidth, box.Width) * motion.Line);
        batch.FillRectangle(new RectangleF(MathF.Floor(centre - (length * 0.5f)), middle - half - 1f, length, 2f), accent);
        if (half > 0f)
        {
            batch.FillRectangle(new RectangleF(MathF.Floor(centre - (length * 0.5f)), middle + half - 1f, length, 2f), accent);
        }

        float t = motion.Motes;
        if (this.ShowMotes && t >= 0f)
        {
            float textHalf = MathF.Max(
                titleFont.MeasureString(this.Title, TextLayoutOptions.Default, TitleScale).Width,
                font.MeasureString(this.PointsLine(0, 0), TextLayoutOptions.Default, PointsScale).Width) * 0.5f;
            for (int i = 0; i < Motes; i++)
            {
                (float x, float y, float alpha) = Mote(i, t, textHalf, box.Width * 0.5f);
                batch.FillRectangle(
                    new RectangleF(MathF.Floor(centre + x), MathF.Floor(box.Bottom + y), MoteSize, MoteSize),
                    accent.WithAlphaFactor(alpha));
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, BitmapFont titleFont, int viewportWidth, ushort statPoints, ushort skillPoints)
    {
        if (!this.IsVisible)
        {
            return;
        }

        RealmBannerMotion motion = this.Motion;
        float opacity = motion.TitleOpacity;
        if (opacity <= 0f)
        {
            return;
        }

        RectangleF box = this.Box(font, viewportWidth);
        ColorRgba outline = UiPalette.TextOutline.WithAlphaFactor(opacity);
        ColorRgba accent = PowerRealmPalette.Accent(_realmTier).WithAlphaFactor(opacity);
        UiText.DrawCenteredText(spriteBatch, titleFont, this.Title, new RectangleF(box.X, box.Y + 10f + motion.TitleOffsetY, box.Width, 34f), accent, outline, TitleScale);
        UiText.DrawCenteredText(spriteBatch, font, this.PointsLine(statPoints, skillPoints), new RectangleF(box.X, box.Y + 46f, box.Width, 18f), UiPalette.TextPrimary.WithAlphaFactor(opacity), outline, PointsScale);
    }

    /// <summary>
    /// Gets a mote's place from the band's centre and foot. Each has a fixed column beside the text, never over it, a start
    /// and a reach, spread by the golden ratio, so a frame draws no random number.
    /// </summary>
    internal static (float X, float Y, float Alpha) Mote(int index, float t, float textHalf, float boxHalf)
    {
        float spread = index * 0.618034f % 1f;
        float delay = index * 0.381966f * 7f % 1f * 0.35f;
        float life = Math.Clamp((t - delay) / (1f - delay), 0f, 1f);
        float inner = textHalf + MoteClearance;
        float offset = inner + (spread * MathF.Max(MoteBand, boxHalf - inner));
        float x = (index & 1) == 0 ? offset : -offset - MoteSize;
        float reach = 40f + (index * 5 % 9 * 5f);
        return (x, 8f - (reach * UiMotion.EaseOutCubic(life)), life <= 0f ? 0f : 1f - (life * life));
    }

    private RectangleF Box(BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(font);
        float titleW = font.MeasureString(this.Title, TextLayoutOptions.Default, TitleScale).Width;
        float width = MathF.Min(MathF.Max(LineWidth, titleW) + (FadeEnd * 2f), viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.Top, width, Height);
    }
}
