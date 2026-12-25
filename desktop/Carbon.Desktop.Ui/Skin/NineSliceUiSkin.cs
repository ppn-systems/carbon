// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Ui.NineSlice;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// Dual-layer nine-slice UI skin downsampling <c>96x96</c> pixel templates by <c>2x</c> to crisp <c>48x48</c>
/// textures and splitting each panel into a watertight solid interior body and crisp outer border filigree.
/// </summary>
public sealed class NineSliceUiSkin : IDisposable
{
    private readonly Texture2D _atlas;
    private readonly PanelSkinEntry[] _entries;
    private bool _disposed;

    private NineSliceUiSkin(Texture2D atlas, PanelSkinEntry[] entries)
    {
        _atlas = atlas;
        _entries = entries;
    }

    /// <summary>
    /// Searches for <c>resources/ui/panels</c> and uploads dual-layer nine-slice textures onto <paramref name="device"/>.
    /// Falls back cleanly to a procedural bevel frame if external panel PNGs are unavailable.
    /// </summary>
    public static NineSliceUiSkin Load(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);

        string? panelDir = TryFindPanelDirectory();
        PanelSpec[] specs =
        [
            new("ornate_window.png", new NineSliceMargins(10f)),
            new("bevel_panel.png", new NineSliceMargins(5f)),
            new("bevel_panel.png", new NineSliceMargins(4f)),
            new("bevel_panel.png", new NineSliceMargins(4f)),
            new("bevel_panel.png", new NineSliceMargins(4f)),
            new("ornate_highlight.png", new NineSliceMargins(10f)),
        ];

        // Every style's body and frame live in one atlas texture (audit round 2, PERF-8): HUD panels drawn one after
        // another then share a texture, so the sprite batch no longer breaks its batch twice per panel. Each image is
        // decoded once even when several styles use it ("bevel_panel.png" serves four).
        Dictionary<string, PanelImage> images = new(StringComparer.Ordinal);
        List<PanelImage> ordered = [];
        PanelImage[] perSpec = new PanelImage[specs.Length];
        for (int i = 0; i < specs.Length; i++)
        {
            if (!images.TryGetValue(specs[i].FileName, out PanelImage? image))
            {
                image = LoadPanelImage(panelDir, specs[i]);
                images[specs[i].FileName] = image;
                ordered.Add(image);
            }

            perSpec[i] = image;
        }

        PanelAtlasLayout atlasLayout = PanelAtlasLayout.Pack(ordered);
        Texture2D atlas = CreateTexture(device, (uint)atlasLayout.Width, (uint)atlasLayout.Height, atlasLayout.Pixels);
        PanelSkinEntry[] entries = new PanelSkinEntry[specs.Length];
        for (int i = 0; i < specs.Length; i++)
        {
            PanelImage image = perSpec[i];
            entries[i] = new PanelSkinEntry(
                image.BodySource,
                image.FrameSource,
                image.HasFile ? specs[i].Margins : new NineSliceMargins(4f),
                image.HasSolidBody);
        }

        return new NineSliceUiSkin(atlas, entries);
    }

    /// <summary>Searches standard runtime directories for <c>resources/ui/panels</c>.</summary>
    public static string? TryFindPanelDirectory() =>
        ResourcePathLocator.TryFindDirectory("bevel_panel.png", "ui", "panels");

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
    /// Parses a <c>#RRGGBB</c> hex color string with a safe fallback when malformed.
    /// </summary>
    public static ColorRgba ParseHexColor(string? hex, ColorRgba fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        ReadOnlySpan<char> span = hex.AsSpan().Trim();
        if (span.Length > 0 && span[0] == '#')
        {
            span = span[1..];
        }

        if (span.Length == 6 &&
            byte.TryParse(span[..2], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out byte r) &&
            byte.TryParse(span.Slice(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out byte g) &&
            byte.TryParse(span.Slice(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out byte b))
        {
            return new ColorRgba(r, g, b, 255);
        }

        return fallback;
    }

    /// <summary>
    /// Gets or sets the screen pixels per layout unit the panels are drawn at (the UI scale; 1 by default). Above 1, each
    /// panel snaps to whole screen pixels and its corners draw <c>floor(scale)</c> pixels per texel, so a fractional scale
    /// never makes corner texels uneven.
    /// </summary>
    public float PixelScale { get; set; } = 1f;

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
        if ((uint)idx >= (uint)_entries.Length || bounds.Width <= 2f || bounds.Height <= 2f)
        {
            return;
        }

        PanelSkinEntry entry = _entries[idx];
        float cornerScale = CornerScale(this.PixelScale);
        RectangleF destination = SnapToPixels(in bounds, this.PixelScale);
        NineSliceMargins clampedMargins = ClampMargins(entry.Margins, destination, cornerScale);
        if (bodyColor.A > 0)
        {
            RectangleF bodySource = entry.BodySource;
            if (entry.HasSolidBody)
            {
                // Entire body mask is solid opaque white; one quad avoids 8 redundant interior/border slices.
                RectangleF centerTexel = new(
                    MathF.Floor(bodySource.X + (bodySource.Width * 0.5f)),
                    MathF.Floor(bodySource.Y + (bodySource.Height * 0.5f)),
                    1f,
                    1f);
                spriteBatch.Draw(
                    _atlas,
                    new Vector2(destination.X, destination.Y),
                    centerTexel,
                    bodyColor,
                    0f,
                    Vector2.Zero,
                    new Vector2(destination.Width, destination.Height),
                    SpriteEffects.None,
                    0f,
                    destination.Bottom,
                    0);
            }
            else
            {
                spriteBatch.DrawNineSliceAtScale(_atlas, in bodySource, in clampedMargins, in destination, bodyColor, cornerScale);
            }
        }

        if (frameColor.A > 0)
        {
            RectangleF frameSource = entry.FrameSource;
            spriteBatch.DrawNineSliceAtScale(_atlas, in frameSource, in clampedMargins, in destination, frameColor, cornerScale);
        }
    }

    /// <summary>Gets or sets whether windows cast a soft shadow; off on the Low preset.</summary>
    public bool SoftShadows { get; set; } = true;

    /// <summary>Gets where the windows of the current pass were drawn.</summary>
    public WindowFootprint Footprint { get; } = new();

    /// <summary>Draws a flat rectangle from the skin atlas, so it stays in the panels' batch (no extra draw call).</summary>
    public void DrawFill(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba color)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        RectangleF body = _entries[(int)UiPanelStyle.Slot].BodySource;
        RectangleF texel = new(MathF.Floor(body.X + (body.Width * 0.5f)), MathF.Floor(body.Y + (body.Height * 0.5f)), 1f, 1f);
        RectangleF destination = SnapToPixels(in bounds, this.PixelScale);
        spriteBatch.Draw(
            _atlas,
            new Vector2(destination.X, destination.Y),
            texel,
            color,
            0f,
            Vector2.Zero,
            new Vector2(destination.Width, destination.Height),
            SpriteEffects.None,
            0f,
            destination.Bottom,
            0);
    }

    /// <summary>
    /// Draws a line, bar or ring piece of <paramref name="units"/> along one <paramref name="side"/> just inside
    /// <paramref name="bounds"/>: the outer edge falls on a screen pixel and the thickness is a whole number of pixels, so
    /// the same line is as thick in every cell.
    /// </summary>
    public void DrawEdge(SpriteBatch spriteBatch, in RectangleF bounds, UiSide side, float units, ColorRgba color) =>
        this.DrawFill(spriteBatch, EdgeRect(in bounds, side, units, this.PixelScale), color);

    /// <summary>Draws a ring of <paramref name="units"/> just inside <paramref name="bounds"/>.</summary>
    public void DrawRing(SpriteBatch spriteBatch, in RectangleF bounds, float units, ColorRgba color)
    {
        RectangleF top = EdgeRect(in bounds, UiSide.Top, units, this.PixelScale);
        RectangleF bottom = EdgeRect(in bounds, UiSide.Bottom, units, this.PixelScale);
        RectangleF left = EdgeRect(in bounds, UiSide.Left, units, this.PixelScale);
        RectangleF right = EdgeRect(in bounds, UiSide.Right, units, this.PixelScale);
        float height = MathF.Max(0f, bottom.Y - top.Bottom);
        this.DrawFill(spriteBatch, in top, color);
        this.DrawFill(spriteBatch, in bottom, color);
        this.DrawFill(spriteBatch, new RectangleF(left.X, top.Bottom, left.Width, height), color);
        this.DrawFill(spriteBatch, new RectangleF(right.X, top.Bottom, right.Width, height), color);
    }

    /// <summary>Gets the whole screen pixels a line of <paramref name="units"/> is thick.</summary>
    internal static float EdgePixels(float units, float pixelScale) => MathF.Max(1f, MathF.Floor((units * pixelScale) + 0.001f));

    /// <summary>Gets the rectangle <see cref="DrawEdge"/> fills, in canvas units.</summary>
    internal static RectangleF EdgeRect(in RectangleF bounds, UiSide side, float units, float pixelScale)
    {
        float left = MathF.Round(bounds.X * pixelScale) / pixelScale;
        float top = MathF.Round(bounds.Y * pixelScale) / pixelScale;
        float right = MathF.Round(bounds.Right * pixelScale) / pixelScale;
        float bottom = MathF.Round(bounds.Bottom * pixelScale) / pixelScale;
        float thickness = EdgePixels(units, pixelScale) / pixelScale;
        return side switch
        {
            UiSide.Top => new RectangleF(left, top, right - left, thickness),
            UiSide.Bottom => new RectangleF(left, bottom - thickness, right - left, thickness),
            UiSide.Left => new RectangleF(left, top, thickness, bottom - top),
            UiSide.Right or _ => new RectangleF(right - thickness, top, thickness, bottom - top),
        };
    }

    /// <summary>Draws a one-unit outline just inside <paramref name="bounds"/>.</summary>
    public void DrawOutline(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba color) =>
        this.DrawRing(spriteBatch, in bounds, 1f, color);

    /// <summary>Draws an ornate dialog window backdrop and frame.</summary>
    /// <summary>
    /// Gets or sets whether the ornate panels draw flat (docs/art/hud-ui.md). Set it while a page shared with the start
    /// menus draws inside a world, and clear it afterwards: a button keeps its rectangle, a card loses its frame and the
    /// window panel is left to <see cref="UiWindowFrame"/>.
    /// </summary>
    public bool Flat { get; set; }

    /// <summary>
    /// Gets or sets the list a window collects its clickable rectangles into while it draws, for keyboard focus
    /// (<c>docs/art/hud-ui.md</c>); <see langword="null"/> collects nothing.
    /// </summary>
    public List<RectangleF>? ControlSink { get; set; }

    /// <summary>Draws the ornate window panel (nothing while <see cref="Flat"/>).</summary>
    public void DrawWindow(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba frameColor, byte bodyAlpha = 246)
    {
        if (!this.Flat)
        {
            this.DrawPanel(spriteBatch, UiPanelStyle.OrnateWindow, in bounds, new ColorRgba(UiPalette.WindowFill.R, UiPalette.WindowFill.G, UiPalette.WindowFill.B, bodyAlpha), frameColor);
        }
    }

    /// <summary>Draws a clean double-bevel card with obsidian dark tint.</summary>
    public void DrawCard(SpriteBatch spriteBatch, in RectangleF bounds, ColorRgba frameColor, byte bodyAlpha = 238)
    {
        if (this.Flat)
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
        if (this.Flat)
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
        if (this.Flat)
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

    /// <summary>
    /// Layout units per corner texel at <paramref name="pixelScale"/>: <c>floor(scale)</c> whole screen pixels per texel.
    /// </summary>
    /// <param name="pixelScale">Screen pixels per layout unit.</param>
    /// <returns>The nine-slice corner scale.</returns>
    internal static float CornerScale(float pixelScale) =>
        pixelScale == 1f ? 1f : MathF.Max(1f, MathF.Floor(pixelScale)) / pixelScale;

    /// <summary>Moves every edge of <paramref name="bounds"/> onto the nearest whole screen pixel at <paramref name="pixelScale"/>.</summary>
    /// <param name="bounds">The rectangle in layout units.</param>
    /// <param name="pixelScale">Screen pixels per layout unit.</param>
    /// <returns>The snapped rectangle, in layout units.</returns>
    internal static RectangleF SnapToPixels(in RectangleF bounds, float pixelScale)
    {
        if (pixelScale == 1f)
        {
            return bounds;
        }

        float left = MathF.Round(bounds.X * pixelScale) / pixelScale;
        float top = MathF.Round(bounds.Y * pixelScale) / pixelScale;
        float right = MathF.Round(bounds.Right * pixelScale) / pixelScale;
        float bottom = MathF.Round(bounds.Bottom * pixelScale) / pixelScale;
        return new RectangleF(left, top, right - left, bottom - top);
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

    private static PanelImage LoadPanelImage(string? panelDir, PanelSpec spec)
    {
        if (panelDir is not null)
        {
            string fullPath = Path.Combine(panelDir, spec.FileName);
            if (File.Exists(fullPath))
            {
                DecodedImage decoded = ImageDecoder.Decode(File.ReadAllBytes(fullPath));
                DownsampleAndSplit(decoded, out int outW, out int outH, out byte[] bodyRgba, out byte[] frameRgba);
                return new PanelImage(outW, outH, bodyRgba, frameRgba, HasFile: true, HasSolidBody: IsFullyOpaque(bodyRgba));
            }
        }

        // Procedural fallback if external assets are absent
        const int size = 32;
        byte[] fallbackBody = new byte[size * size * 4];
        byte[] fallbackFrame = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int i = ((y * size) + x) * 4;
                bool border = x <= 1 || x >= size - 2 || y <= 1 || y >= size - 2;
                byte[] target = border ? fallbackFrame : fallbackBody;
                target[i] = 255;
                target[i + 1] = 255;
                target[i + 2] = 255;
                target[i + 3] = 255;
            }
        }

        return new PanelImage(size, size, fallbackBody, fallbackFrame, HasFile: false, HasSolidBody: false);
    }

    private static bool IsFullyOpaque(byte[] rgba)
    {
        for (int i = 3; i < rgba.Length; i += 4)
        {
            if (rgba[i] != 255)
            {
                return false;
            }
        }

        return rgba.Length >= 4;
    }

    private static void DownsampleAndSplit(
        DecodedImage decoded,
        out int outW,
        out int outH,
        out byte[] bodyRgba,
        out byte[] frameRgba)
    {
        int factor = decoded.Width >= 96 && decoded.Height >= 96 ? 2 : 1;
        outW = decoded.Width / factor;
        outH = decoded.Height / factor;
        int pixelCount = outW * outH;
        ReadOnlySpan<byte> raw = decoded.Pixels;

        byte[] dsRgba = new byte[pixelCount * 4];
        for (int y = 0; y < outH; y++)
        {
            for (int x = 0; x < outW; x++)
            {
                int srcIdx = ((y * factor * decoded.Width) + (x * factor)) * 4;
                int dstIdx = ((y * outW) + x) * 4;
                dsRgba[dstIdx] = raw[srcIdx];
                dsRgba[dstIdx + 1] = raw[srcIdx + 1];
                dsRgba[dstIdx + 2] = raw[srcIdx + 2];
                dsRgba[dstIdx + 3] = raw[srcIdx + 3];
            }
        }

        bodyRgba = new byte[pixelCount * 4];
        frameRgba = new byte[pixelCount * 4];
        bool[] isCenterBody = new bool[pixelCount];
        bool[] visited = new bool[pixelCount];

        int seedX = outW / 2;
        int seedY = outH / 2;
        int seedIdx = (seedY * outW) + seedX;
        if (dsRgba[(seedIdx * 4) + 3] > 128)
        {
            Queue<int> queue = new(pixelCount / 2);
            visited[seedIdx] = true;
            isCenterBody[seedIdx] = true;
            queue.Enqueue(seedIdx);

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % outW;
                int cy = cur / outW;

                CheckNeighbor(cx - 1, cy, outW, outH, dsRgba, visited, isCenterBody, queue);
                CheckNeighbor(cx + 1, cy, outW, outH, dsRgba, visited, isCenterBody, queue);
                CheckNeighbor(cx, cy - 1, outW, outH, dsRgba, visited, isCenterBody, queue);
                CheckNeighbor(cx, cy + 1, outW, outH, dsRgba, visited, isCenterBody, queue);
            }
        }

        // Track min/max opaque span per row & column so enclosed transparent moats inside borders stay solid-filled!
        int[] rowMin = new int[outH];
        int[] rowMax = new int[outH];
        int[] colMin = new int[outW];
        int[] colMax = new int[outW];
        Array.Fill(rowMin, int.MaxValue);
        Array.Fill(rowMax, -1);
        Array.Fill(colMin, int.MaxValue);
        Array.Fill(colMax, -1);

        for (int y = 0; y < outH; y++)
        {
            for (int x = 0; x < outW; x++)
            {
                if (dsRgba[(((y * outW) + x) * 4) + 3] > 128)
                {
                    if (x < rowMin[y])
                    {
                        rowMin[y] = x;
                    }

                    if (x > rowMax[y])
                    {
                        rowMax[y] = x;
                    }

                    if (y < colMin[x])
                    {
                        colMin[x] = y;
                    }

                    if (y > colMax[x])
                    {
                        colMax[x] = y;
                    }
                }
            }
        }

        for (int y = 0; y < outH; y++)
        {
            for (int x = 0; x < outW; x++)
            {
                int p = (y * outW) + x;
                int o = p * 4;
                byte a = dsRgba[o + 3];
                bool enclosed = x > rowMin[y] && x < rowMax[y] && y > colMin[x] && y < colMax[x];

                if (isCenterBody[p] || (a == 0 && enclosed))
                {
                    bodyRgba[o] = 255;
                    bodyRgba[o + 1] = 255;
                    bodyRgba[o + 2] = 255;
                    bodyRgba[o + 3] = 255;
                }
                else if (a > 0)
                {
                    frameRgba[o] = dsRgba[o];
                    frameRgba[o + 1] = dsRgba[o + 1];
                    frameRgba[o + 2] = dsRgba[o + 2];
                    frameRgba[o + 3] = a;
                }
            }
        }
    }

    private static void CheckNeighbor(
        int nx,
        int ny,
        int w,
        int h,
        byte[] src,
        bool[] visited,
        bool[] isBody,
        Queue<int> queue)
    {
        if ((uint)nx >= (uint)w || (uint)ny >= (uint)h)
        {
            return;
        }

        int nIdx = (ny * w) + nx;
        if (visited[nIdx])
        {
            return;
        }

        visited[nIdx] = true;
        if (src[(nIdx * 4) + 3] > 128)
        {
            isBody[nIdx] = true;
            queue.Enqueue(nIdx);
        }
    }

    private static Texture2D CreateTexture(IGraphicsDevice device, uint width, uint height, byte[] rgba)
    {
        Texture2D? tex = null;
        try
        {
            tex = new Texture2D(
                device.Gl,
                device.StateCache,
                width,
                height,
                TextureFormat.Rgba8,
                TextureFilter.Nearest,
                TextureWrap.ClampToEdge);
            tex.SetData(rgba);
            Texture2D owned = tex;
            tex = null;
            return owned;
        }
        finally
        {
            tex?.Dispose();
        }
    }

    private readonly record struct PanelSpec(string FileName, NineSliceMargins Margins);

    private readonly record struct PanelSkinEntry(RectangleF BodySource, RectangleF FrameSource, NineSliceMargins Margins, bool HasSolidBody);
}
