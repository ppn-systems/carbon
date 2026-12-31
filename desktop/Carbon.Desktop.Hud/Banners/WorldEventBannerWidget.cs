// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// Top-centre announcement banner for nocturnal world event transitions (Blood Moon warning, eruption, and dawn fade, ADR-068).
/// </summary>
internal sealed class WorldEventBannerWidget
{
    /// <summary>Seconds the banner remains visible.</summary>
    public const float ShowSeconds = 5.5f;

    private const float FadeSeconds = 0.7f;
    private const float Height = 64f;
    private const float PadX = 28f;
    private const float TitleScale = 1.45f;

    private static readonly ColorRgba s_bloodBorder = new(220, 38, 38, 255);
    private static readonly ColorRgba s_warningBorder = new(245, 158, 11, 255);
    private static readonly ColorRgba s_bloodTitle = new(254, 154, 154, 255);

    private NightEventKind _lastEvent = NightEventKind.None;
    private NightEventPhase _lastPhase = NightEventPhase.None;
    private bool _hasBaseline;
    private float _remaining;
    private string _titleKey = string.Empty;
    private string _subtitleKey = string.Empty;
    private bool _isActiveBlood;
    private bool _isWarning;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.TopMargin;

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font, int viewportWidth) =>
        this.IsVisible ? new TopCard(Box(font, viewportWidth, GameText.Get(_titleKey), GameText.Get(_subtitleKey)).Width, Height) : default;

    /// <summary>Gets whether the banner is currently visible.</summary>
    public bool IsVisible => _remaining > 0f && !string.IsNullOrEmpty(_titleKey);

    /// <summary>Gets the bottom edge of the banner, or <c>0</c> while it is hidden.</summary>
    public float VisibleBottom => this.IsVisible ? this.Top + Height : 0f;

    /// <summary>Gives the place up: another banner waited long enough for it.</summary>
    public void Dismiss() => _remaining = 0f;

    /// <summary>Detects server night-event state transitions and advances the banner timer.</summary>
    public void Update(NightEventKind activeEvent, NightEventPhase phase, float frameDt, bool covered = false)
    {
        if (!_hasBaseline)
        {
            _hasBaseline = true;
            _lastEvent = activeEvent;
            _lastPhase = phase;
            if (activeEvent == NightEventKind.BloodMoon && phase != NightEventPhase.None)
            {
                this.TriggerBloodMoon(phase);
            }
        }
        else if (activeEvent != _lastEvent || phase != _lastPhase)
        {
            if (activeEvent == NightEventKind.BloodMoon && phase != NightEventPhase.None)
            {
                this.TriggerBloodMoon(phase);
            }
            else if (_lastEvent == NightEventKind.BloodMoon && _lastPhase == NightEventPhase.Active && activeEvent == NightEventKind.None)
            {
                _titleKey = "event.blood_moon.ended_title";
                _subtitleKey = "event.blood_moon.ended_sub";
                _isActiveBlood = false;
                _isWarning = false;
                _remaining = ShowSeconds;
            }

            _lastEvent = activeEvent;
            _lastPhase = phase;
        }

        // Behind a window the banner waits, and keeps its full time for later.
        _remaining = !covered ? MathF.Max(0f, _remaining - MathF.Max(0f, frameDt))
            : _remaining > 0f ? ShowSeconds : 0f;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(235f);
        string title = GameText.Get(_titleKey);
        string subtitle = GameText.Get(_subtitleKey);
        RectangleF box = Box(font, viewportWidth, title, subtitle, this.Top);
        ColorRgba border = _isActiveBlood ? s_bloodBorder : _isWarning ? s_warningBorder : UiPalette.BorderActive;
        skin.DrawInset(spriteBatch, box, WithAlpha(UiPalette.WindowFill, alpha), WithAlpha(border, alpha));
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return;
        }

        byte alpha = this.Alpha(255f);
        string title = GameText.Get(_titleKey);
        string subtitle = GameText.Get(_subtitleKey);
        RectangleF box = Box(font, viewportWidth, title, subtitle, this.Top);
        ColorRgba outline = WithAlpha(UiPalette.TextOutline, alpha);
        ColorRgba titleColor = _isActiveBlood ? s_bloodTitle : UiPalette.TextWarm;
        UiText.DrawCenteredText(spriteBatch, font, title, new RectangleF(box.X, box.Y + 4f, box.Width, 34f), WithAlpha(titleColor, alpha), outline, TitleScale);
        UiText.DrawCenteredText(spriteBatch, font, subtitle, new RectangleF(box.X, box.Y + 36f, box.Width, 22f), WithAlpha(UiPalette.TextPrimary, alpha), outline, 0.94f);
    }

    private void TriggerBloodMoon(NightEventPhase phase)
    {
        if (phase == NightEventPhase.Active)
        {
            _titleKey = "event.blood_moon.active_title";
            _subtitleKey = "event.blood_moon.active_sub";
            _isActiveBlood = true;
            _isWarning = false;
        }
        else
        {
            _titleKey = "event.blood_moon.warning_title";
            _subtitleKey = "event.blood_moon.warning_sub";
            _isActiveBlood = false;
            _isWarning = true;
        }

        _remaining = ShowSeconds;
    }

    private byte Alpha(float max) => (byte)(Math.Clamp(_remaining / FadeSeconds, 0f, 1f) * max);

    private static ColorRgba WithAlpha(ColorRgba color, byte alpha) => new(color.R, color.G, color.B, alpha);

    internal static RectangleF Box(BitmapFont font, int viewportWidth, string title, string subtitle, float top = HudTopStack.TopMargin)
    {
        float titleW = font.MeasureString(title, TextLayoutOptions.Default, TitleScale).Width;
        float subW = font.MeasureString(subtitle, TextLayoutOptions.Default, 0.94f).Width;
        float width = MathF.Min(MathF.Max(titleW, subW) + (PadX * 2f), viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), top, width, Height);
    }
}
