// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// Top-centre pill displaying live server resource-pack download progress or transient transfer faults (ADR-071).
/// Automatically offsets downward when <see cref="ConnectionBannerWidget"/> is visible.
/// </summary>
internal sealed class ModAssetSyncBannerWidget
{
    private const float BaseTop = 8f;
    private const float OffsetTopWhenConnectionVisible = 44f;
    private const float Height = 34f;
    private const float PaddingX = 18f;
    private const float BarHeight = 4f;
    private const float FaultDisplaySeconds = 2.5f;

    private static readonly ColorRgba s_progressFill = new(82, 188, 134, 255);

    private readonly CachedText _text = new();
    private ModAssetSyncProgress _progress;
    private bool _connectionBannerVisible;
    private float _faultTimer;
    private string? _lastFaultReason;

    /// <summary>Gets whether the sync progress or fault notice is visible this frame.</summary>
    public bool IsVisible => _progress.IsSyncing || _faultTimer > 0f;

    /// <summary>Gets current vertical offset from the top of the canvas.</summary>
    internal float TopOffset => _connectionBannerVisible ? OffsetTopWhenConnectionVisible : BaseTop;

    /// <summary>Updates progress snapshot and transient fault timer.</summary>
    public void Update(ModAssetSyncProgress progress, bool connectionBannerVisible, float frameDt)
    {
        _connectionBannerVisible = connectionBannerVisible;
        _progress = progress;

        if (!string.IsNullOrEmpty(progress.FaultReason))
        {
            if (!string.Equals(progress.FaultReason, _lastFaultReason, StringComparison.Ordinal))
            {
                _lastFaultReason = progress.FaultReason;
                _faultTimer = FaultDisplaySeconds;
            }
            else if (_faultTimer > 0f)
            {
                _faultTimer = MathF.Max(0f, _faultTimer - MathF.Max(0f, frameDt));
            }
        }
        else
        {
            _lastFaultReason = null;
            _faultTimer = 0f;
        }
    }

    /// <summary>Gets the localized progress or failure text (cached when unchanged).</summary>
    public string Text
    {
        get
        {
            if (!string.IsNullOrEmpty(_progress.FaultReason) && _faultTimer > 0f)
            {
                return _text.Format("hud.mod_sync_failed");
            }

            int percent = (int)MathF.Round(_progress.Fraction * 100f);
            return _text.Format(
                "hud.mod_sync_progress",
                new TextArg("done", _progress.CompletedFiles),
                new TextArg("total", _progress.TotalFiles),
                new TextArg("percent", percent));
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!this.IsVisible)
        {
            return;
        }

        RectangleF box = this.Box(font, viewportWidth);
        ColorRgba border = _faultTimer > 0f ? UiPalette.DangerBorder : UiPalette.BorderActive;
        skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, border);
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!this.IsVisible || _faultTimer > 0f)
        {
            return;
        }

        RectangleF box = this.Box(font, viewportWidth);
        RectangleF track = new(box.X + 10f, box.Bottom - BarHeight - 4f, box.Width - 20f, BarHeight);
        geometry.FillRectangle(in track, UiPalette.BarTrack);

        float fillW = track.Width * _progress.Fraction;
        if (fillW >= 1f)
        {
            RectangleF fill = new(track.X, track.Y, fillW, track.Height);
            geometry.FillRectangle(in fill, s_progressFill);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, int viewportWidth)
    {
        if (!this.IsVisible)
        {
            return;
        }

        RectangleF box = this.Box(font, viewportWidth);
        RectangleF textBox = new(box.X, box.Y, box.Width, box.Height - (_faultTimer > 0f ? 0f : 6f));
        ColorRgba color = _faultTimer > 0f ? UiPalette.DangerText : UiPalette.TextWarm;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, this.Text, in textBox, color, UiPalette.TextOutline, 0.92f);
    }

    internal RectangleF ComputeBounds(BitmapFont font, int viewportWidth) => this.Box(font, viewportWidth);

    private RectangleF Box(BitmapFont font, int viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(font);
        float textWidth = font.MeasureString(this.Text, TextLayoutOptions.Default, 0.92f).Width;
        float width = MathF.Min(MathF.Max(260f, textWidth + (PaddingX * 2f)), viewportWidth - 24f);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), this.TopOffset, width, Height);
    }
}
