// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Ui.NineSlice;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// Draws the client's panels, fills and lines, ornate or flat, from one atlas of dual-layer nine-slice pictures: each
/// panel has a body and a border that are tinted on their own.
/// </summary>
public sealed class NineSliceUiSkin : IDisposable
{
    private readonly PanelAtlas _atlas;
    private readonly RectangleF _white;
    private bool _disposed;

    private NineSliceUiSkin(PanelAtlas atlas)
    {
        _atlas = atlas;

        // The middle of a slot's body is opaque white, so flat fills stay in the panels' batch.
        RectangleF body = atlas[UiPanelStyle.Slot].Body;
        _white = new RectangleF(MathF.Floor(body.X + (body.Width * 0.5f)), MathF.Floor(body.Y + (body.Height * 0.5f)), 1f, 1f);
    }

    /// <summary>
    /// Gets the panel pictures and uploads them onto <paramref name="device"/>. A missing picture is replaced by a plain
    /// bevel frame.
    /// </summary>
    public static NineSliceUiSkin Load(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return new NineSliceUiSkin(PanelAtlas.Upload(device, PanelPictureSource.Load()));
    }

    /// <summary>
    /// Draws <paramref name="text"/> centered cleanly inside <paramref name="bounds"/> with a crisp 1px dark outline.
    /// </summary>
    public static void DrawCenteredText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        string text,
        in RectangleF bounds,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f) =>
        DrawCenteredText(spriteBatch, font, text.AsSpan(), in bounds, color, outline, scale);

    /// <summary>
    /// Span overload of <see cref="DrawCenteredText(SpriteBatch, BitmapFont, string, in RectangleF, ColorRgba, ColorRgba, float)"/>
    /// for labels formatted into a stack buffer each frame (no string allocation; audit round 2, PERF-7).
    /// </summary>
    public static void DrawCenteredText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        in RectangleF bounds,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty)
        {
            return;
        }

        TextMeasureOutcome m = font.MeasureString(text, TextLayoutOptions.Default, scale);
        float tx = MathF.Floor(bounds.X + ((bounds.Width - m.Width) * 0.5f));
        float ty = MathF.Floor(bounds.Y + ((bounds.Height - m.Height) * 0.5f));
        spriteBatch.DrawOutlinedString(font, text, new Vector2(tx, ty), color, outline, 1, scale);
    }

    /// <summary>
    /// Truncates <paramref name="text"/> with <c>".."</c> using <see cref="TruncateToWidth(BitmapFont, ReadOnlySpan{char}, float, Span{char}, out TextMeasureOutcome, float)"/>.
    /// </summary>
    public static string TruncateToWidth(BitmapFont font, string text, float maxWidth, float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
        {
            return string.Empty;
        }

        if (font.MeasureString(text, TextLayoutOptions.Default, scale).Width <= maxWidth)
        {
            return text;
        }

        int capacity = text.Length + 2;
        char[]? rented = null;
        Span<char> scratch = capacity <= 256
            ? stackalloc char[256]
            : (rented = System.Buffers.ArrayPool<char>.Shared.Rent(capacity));
        try
        {
            ReadOnlySpan<char> truncated = TruncateOverflowing(font, text.AsSpan(), maxWidth, scratch, scale, out _);
            return truncated.Length == 2 && truncated.SequenceEqual("..") ? ".." : new string(truncated);
        }
        finally
        {
            if (rented is not null)
            {
                System.Buffers.ArrayPool<char>.Shared.Return(rented);
            }
        }
    }

    /// <summary>
    /// Zero-allocation O(log N) binary-search truncation returning the final <paramref name="measured"/> dimensions so callers
    /// avoid re-measuring for right-aligned or centered placement.
    /// </summary>
    public static ReadOnlySpan<char> TruncateToWidth(
        BitmapFont font,
        ReadOnlySpan<char> text,
        float maxWidth,
        Span<char> scratch,
        out TextMeasureOutcome measured,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty || maxWidth <= 8f)
        {
            measured = default;
            return ReadOnlySpan<char>.Empty;
        }

        measured = font.MeasureString(text, TextLayoutOptions.Default, scale);
        if (measured.Width <= maxWidth)
        {
            return text;
        }

        if (scratch.Length < 2)
        {
            measured = default;
            return ReadOnlySpan<char>.Empty;
        }

        return TruncateOverflowing(font, text, maxWidth, scratch, scale, out measured);
    }

    private static ReadOnlySpan<char> TruncateOverflowing(
        BitmapFont font,
        ReadOnlySpan<char> text,
        float maxWidth,
        Span<char> scratch,
        float scale,
        out TextMeasureOutcome measured)
    {
        int maxPrefix = Math.Min(text.Length - 1, scratch.Length - 2);
        int bestLen = 0;
        TextMeasureOutcome bestMeasure = default;
        int lo = 1;
        int hi = maxPrefix;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int len = mid > 0 && char.IsHighSurrogate(text[mid - 1]) ? mid - 1 : mid;
            if (len <= 0)
            {
                lo = mid + 1;
                continue;
            }

            text[..len].CopyTo(scratch);
            scratch[len] = '.';
            scratch[len + 1] = '.';
            TextMeasureOutcome candidateMeasure = font.MeasureString(scratch[..(len + 2)], TextLayoutOptions.Default, scale);
            if (candidateMeasure.Width <= maxWidth)
            {
                bestLen = len;
                bestMeasure = candidateMeasure;
                lo = mid + 1;
            }
            else
            {
                hi = len - 1;
            }
        }

        if (bestLen > 0)
        {
            text[..bestLen].CopyTo(scratch);
        }

        scratch[bestLen] = '.';
        scratch[bestLen + 1] = '.';
        ReadOnlySpan<char> result = scratch[..(bestLen + 2)];
        measured = bestLen > 0 ? bestMeasure : font.MeasureString(result, TextLayoutOptions.Default, scale);
        return result;
    }

    /// <summary>
    /// Draws <paramref name="text"/> clipped to <paramref name="maxWidth"/> without heap string allocations.
    /// </summary>
    public static void DrawTruncatedOutlinedString(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        Vector2 position,
        float maxWidth,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty || maxWidth <= 8f)
        {
            return;
        }

        int capacity = text.Length + 2;
        char[]? rented = null;
        Span<char> scratch = capacity <= 256
            ? stackalloc char[256]
            : (rented = System.Buffers.ArrayPool<char>.Shared.Rent(capacity));
        try
        {
            ReadOnlySpan<char> fitted = TruncateToWidth(font, text, maxWidth, scratch, out _, scale);
            if (!fitted.IsEmpty)
            {
                spriteBatch.DrawOutlinedString(font, fitted, position, color, outline, 1, scale);
            }
        }
        finally
        {
            if (rented is not null)
            {
                System.Buffers.ArrayPool<char>.Shared.Return(rented);
            }
        }
    }

    /// <summary>
    /// Draws <paramref name="text"/> centered inside <paramref name="bounds"/> and clipped to <paramref name="maxWidth"/> without heap allocations or redundant measurement.
    /// </summary>
    public static void DrawCenteredTruncatedText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        in RectangleF bounds,
        float maxWidth,
        ColorRgba color,
        ColorRgba outline,
        float scale = 1f)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        if (text.IsEmpty || maxWidth <= 8f)
        {
            return;
        }

        int capacity = text.Length + 2;
        char[]? rented = null;
        Span<char> scratch = capacity <= 256
            ? stackalloc char[256]
            : (rented = System.Buffers.ArrayPool<char>.Shared.Rent(capacity));
        try
        {
            ReadOnlySpan<char> fitted = TruncateToWidth(font, text, maxWidth, scratch, out TextMeasureOutcome m, scale);
            if (!fitted.IsEmpty)
            {
                float tx = MathF.Floor(bounds.X + ((bounds.Width - m.Width) * 0.5f));
                float ty = MathF.Floor(bounds.Y + ((bounds.Height - m.Height) * 0.5f));
                spriteBatch.DrawOutlinedString(font, fitted, new Vector2(tx, ty), color, outline, 1, scale);
            }
        }
        finally
        {
            if (rented is not null)
            {
                System.Buffers.ArrayPool<char>.Shared.Return(rented);
            }
        }
    }

    /// <summary>
    /// Gets or sets the screen pixels per layout unit the panels are drawn at (the UI scale; 1 by default). Above 1, each
    /// panel snaps to whole screen pixels and its corners draw <c>floor(scale)</c> pixels per texel, so a fractional scale
    /// never makes corner texels uneven.
    /// </summary>
    public float PixelScale { get; set; } = 1f;

    /// <summary>Gets what the windows of the current pass ask for; <see cref="UiPassRequests.Flat"/> changes what is drawn here.</summary>
    public UiPassRequests Requests { get; } = new();

    /// <summary>
    /// Renders a dual-layer nine-slice panel with independently tinted <paramref name="bodyColor"/>
    /// interior fill and <paramref name="frameColor"/> border filigree.
    /// </summary>
    public void DrawPanel(
        SpriteBatch spriteBatch,
        UiPanelStyle style,
        in RectangleF bounds,
        ColorRgba bodyColor,
        ColorRgba frameColor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(spriteBatch);

        int idx = (int)style;
        if ((uint)idx >= (uint)_atlas.Count || bounds.Width <= 2f || bounds.Height <= 2f)
        {
            return;
        }

        PanelSlice entry = _atlas[style];
        float cornerScale = UiPixelGrid.CornerScale(this.PixelScale);
        RectangleF destination = UiPixelGrid.SnapToPixels(in bounds, this.PixelScale);
        NineSliceMargins clampedMargins = ClampMargins(entry.Margins, destination, cornerScale);
        if (bodyColor.A > 0)
        {
            RectangleF bodySource = entry.Body;
            spriteBatch.DrawNineSliceAtScale(_atlas.Texture, in bodySource, in clampedMargins, in destination, bodyColor, cornerScale);
        }

        if (frameColor.A > 0)
        {
            RectangleF frameSource = entry.Frame;
            spriteBatch.DrawNineSliceAtScale(_atlas.Texture, in frameSource, in clampedMargins, in destination, frameColor, cornerScale);
        }
    }

    /// <summary>Draws a flat rectangle from the skin atlas, so it stays in the panels' batch (no extra draw call).</summary>
    public void DrawFill(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba color)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        RectangleF destination = UiPixelGrid.SnapToPixels(in bounds, this.PixelScale);
        spriteBatch.Draw(
            _atlas.Texture,
            new Vector2(destination.X, destination.Y),
            _white,
            color,
            0f,
            Vector2.Zero,
            new Vector2(destination.Width, destination.Height),
            destination.Bottom);
    }

    /// <summary>
    /// Draws a line, bar or ring piece of <paramref name="units"/> along one <paramref name="side"/> just inside
    /// <paramref name="bounds"/>, on whole screen pixels (<see cref="UiPixelGrid.EdgeRect"/>).
    /// </summary>
    public void DrawEdge(SpriteBatch spriteBatch, in RectangleF bounds, UiSide side, float units, ColorRgba color) =>
        this.DrawFill(spriteBatch, UiPixelGrid.EdgeRect(in bounds, side, units, this.PixelScale), color);

    /// <summary>Draws a ring of <paramref name="units"/> just inside <paramref name="bounds"/>.</summary>
    public void DrawRing(SpriteBatch spriteBatch, in RectangleF bounds, float units, ColorRgba color)
    {
        RectangleF top = UiPixelGrid.EdgeRect(in bounds, UiSide.Top, units, this.PixelScale);
        RectangleF bottom = UiPixelGrid.EdgeRect(in bounds, UiSide.Bottom, units, this.PixelScale);
        RectangleF left = UiPixelGrid.EdgeRect(in bounds, UiSide.Left, units, this.PixelScale);
        RectangleF right = UiPixelGrid.EdgeRect(in bounds, UiSide.Right, units, this.PixelScale);
        float height = MathF.Max(0f, bottom.Y - top.Bottom);
        this.DrawFill(spriteBatch, in top, color);
        this.DrawFill(spriteBatch, in bottom, color);
        this.DrawFill(spriteBatch, new RectangleF(left.X, top.Bottom, left.Width, height), color);
        this.DrawFill(spriteBatch, new RectangleF(right.X, top.Bottom, right.Width, height), color);
    }

    /// <summary>Draws a one-unit outline just inside <paramref name="bounds"/>.</summary>
    public void DrawOutline(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba color) =>
        this.DrawRing(spriteBatch, in bounds, 1f, color);

    /// <summary>Draws the ornate window panel (nothing while <see cref="UiPassRequests.Flat"/>).</summary>
    public void DrawWindow(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba frameColor, byte bodyAlpha = 246)
    {
        if (!this.Requests.Flat)
        {
            this.DrawPanel(spriteBatch, UiPanelStyle.OrnateWindow, in bounds, new ColorRgba(UiPalette.WindowFill.R, UiPalette.WindowFill.G, UiPalette.WindowFill.B, bodyAlpha), frameColor);
        }
    }

    /// <summary>Draws a clean double-bevel card with obsidian dark tint.</summary>
    public void DrawCard(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba frameColor, byte bodyAlpha = 238)
    {
        if (this.Requests.Flat)
        {
            this.DrawFill(spriteBatch, in bounds, UiPalette.GlassCard);
            return;
        }

        this.DrawPanel(spriteBatch, UiPanelStyle.DoubleCard, in bounds, new ColorRgba(UiPalette.CardFill.R, UiPalette.CardFill.G, UiPalette.CardFill.B, bodyAlpha), frameColor);
    }

    /// <summary>Draws an inventory or hotbar slot bezel.</summary>
    public void DrawSlot(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba fillColor, ColorRgba frameColor) =>
        this.DrawPanel(spriteBatch, UiPanelStyle.Slot, in bounds, fillColor, frameColor);

    /// <summary>Draws a stylized RPG button frame.</summary>
    public void DrawButton(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba fillColor, ColorRgba frameColor)
    {
        if (this.Requests.Flat)
        {
            this.DrawFill(spriteBatch, in bounds, FlatButtonFill(fillColor));
            return;
        }

        this.DrawPanel(spriteBatch, UiPanelStyle.Button, in bounds, fillColor, frameColor);
    }

    // The ornate buttons' resting and hover fills, mapped onto the flat ones of UiButton.
    private static ColorRgba FlatButtonFill(ColorRgba fill) =>
        fill == UiPalette.ConfirmFill ? UiPalette.PrimaryFill
        : fill == UiPalette.ConfirmHoverFill ? UiPalette.PrimaryHoverFill
        : fill == UiPalette.SlotHoverFill ? UiPalette.ButtonHoverFill
        : fill == UiPalette.CardFill || fill == UiPalette.SlotFill ? UiPalette.ButtonFill
        : fill;

    /// <summary>Draws a thin crisp inset panel (inputs, tooltips, badges).</summary>
    public void DrawInset(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba fillColor, ColorRgba frameColor)
    {
        if (this.Requests.Flat)
        {
            this.DrawFill(spriteBatch, in bounds, fillColor == UiPalette.SlotFill ? UiPalette.GlassCell : fillColor);
            return;
        }

        this.DrawPanel(spriteBatch, UiPanelStyle.Inset, in bounds, fillColor, frameColor);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _atlas.Dispose();
        _disposed = true;
    }

    private static NineSliceMargins ClampMargins(NineSliceMargins source, in RectangleF bounds, float cornerScale)
    {
        float maxH = MathF.Floor(MathF.Max(1f, (bounds.Width / cornerScale * 0.45f) - 1f));
        float maxV = MathF.Floor(MathF.Max(1f, (bounds.Height / cornerScale * 0.45f) - 1f));
        return new NineSliceMargins(
            MathF.Min(source.Left, maxH),
            MathF.Min(source.Top, maxV),
            MathF.Min(source.Right, maxH),
            MathF.Min(source.Bottom, maxV));
    }
}
