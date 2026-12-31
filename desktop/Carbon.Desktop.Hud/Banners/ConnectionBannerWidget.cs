// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// A persistent pill at the top centre while the server link is down: reconnecting or offline with the seconds since the
/// link dropped, or signed out, or played
/// from another place, with the way back to the title screen. Drawn over modals; hidden while online.
/// </summary>
internal sealed class ConnectionBannerWidget
{
    private const float Height = 30f;
    private const float PaddingX = 18f;

    private readonly CachedText _text = new();
    private SessionLinkState _state;
    private float _downSeconds;

    /// <summary>Gets whether the banner shows this frame.</summary>
    public bool IsVisible => _state != SessionLinkState.Online;

    /// <summary>Gets the state the banner shows.</summary>
    public SessionLinkState State => _state;

    /// <summary>Gets the whole seconds since the link left <see cref="SessionLinkState.Online"/>.</summary>
    public int DownSeconds => (int)_downSeconds;

    /// <summary>Gets the localization key of the banner line for <paramref name="state"/>, or <see langword="null"/> while online.</summary>
    internal static string? TextKey(SessionLinkState state) => state switch
    {
        SessionLinkState.Reconnecting => "net.banner.reconnecting",
        SessionLinkState.Offline => "net.banner.offline",
        SessionLinkState.SignedOut => "net.banner.signed_out",
        SessionLinkState.PlayedElsewhere => "net.banner.played_elsewhere",
        SessionLinkState.HostClosedWorld => "net.banner.host_closed",
        SessionLinkState.SentOutByHost => "net.banner.sent_out",
        SessionLinkState.Online => null,
        _ => null,
    };

    /// <summary>Takes this frame's link state and advances the down timer (reset when the link comes back).</summary>
    public void Update(SessionLinkState state, float frameDt)
    {
        _downSeconds = state == SessionLinkState.Online ? 0f : _downSeconds + MathF.Max(0f, frameDt);
        _state = state;
    }

    /// <summary>Gets the banner line for the current state (cached; re-formatted once per whole second).</summary>
    public string Text => TextKey(_state) is { } key ? _text.Format(key, new TextArg("seconds", this.DownSeconds)) : string.Empty;

    /// <summary>Gets or sets where the banner starts this frame.</summary>
    public float Top { get; set; } = HudTopStack.ConnectionTop;

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf(BitmapFont font, int viewportWidth) =>
        this.IsVisible ? new TopCard(this.Box(font, viewportWidth).Width, Height) : default;

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!this.IsVisible)
        {
            return;
        }

        RectangleF box = this.Box(font, viewportWidth);
        ColorRgba border = _state == SessionLinkState.Reconnecting ? UiPalette.BorderActive : UiPalette.DangerBorder;
        skin.DrawInset(spriteBatch, box, UiPalette.WindowFill, border);
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return;
        }

        RectangleF box = this.Box(font, viewportWidth);
        ColorRgba color = _state == SessionLinkState.Reconnecting ? UiPalette.TextWarm : UiPalette.DangerText;
        UiText.DrawCenteredText(spriteBatch, font, this.Text, box, color, UiPalette.TextOutline, 1f);
    }

    private RectangleF Box(BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(font);
        float width = MathF.Min(font.MeasureString(this.Text, TextLayoutOptions.Default, 1f).Width + (PaddingX * 2f), viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.Top, width, Height);
    }
}
