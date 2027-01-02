// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Ui.NineSlice;

namespace Carbon.App.Ui.Skin;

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
    /// Gets the panel pictures of <paramref name="resources"/> and uploads them onto <paramref name="device"/>. A missing
    /// picture is replaced by a plain bevel frame.
    /// </summary>
    public static NineSliceUiSkin Load(IGraphicsDevice device, ResourceRoots resources)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(resources);
        return new NineSliceUiSkin(PanelAtlas.Upload(device, PanelPictureSource.Load(resources)));
    }

    /// <summary>
    /// Gets or sets the screen pixels per layout unit the panels are drawn at (the UI scale; 1 by default). Above 1, each
    /// panel snaps to whole screen pixels and its corners draw <c>floor(scale)</c> pixels per texel, so a fractional scale
    /// never makes corner texels uneven.
    /// </summary>
    public float PixelScale { get; set; } = 1f;

    /// <summary>
    /// Gets or sets how uneasy what is drawn with this skin is; the HUD sets it every frame, and everything that draws a
    /// plate or frame reads it here.
    /// </summary>
    public UnderworldMood Mood { get; set; }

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
