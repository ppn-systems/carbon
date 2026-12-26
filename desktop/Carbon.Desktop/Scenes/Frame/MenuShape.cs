// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>
/// How a menu screen is framed, said once by the screen: in three bands across the window, in a card, or free of both.
/// </summary>
/// <param name="Kind">Which of the three.</param>
/// <param name="BandTop">Where the middle band starts, in canvas units; 0 without bands.</param>
/// <param name="BandInset">How far above the bottom of the canvas the middle band ends; 0 without bands.</param>
/// <param name="Veil">A veil over the whole backdrop; none when transparent.</param>
internal readonly record struct MenuShape(MenuShapeKind Kind, float BandTop, float BandInset, ColorRgba Veil)
{
    /// <summary>Gets whether something is drawn over the backdrop before the screen's own controls.</summary>
    public bool HasGround => this.Kind == MenuShapeKind.Bands || this.Veil.A > 0;

    /// <summary>A header, a dark middle band and a footer across the whole window.</summary>
    public static MenuShape Bands(float top, float bottomInset) => new(MenuShapeKind.Bands, top, bottomInset, default);

    /// <summary>One window in the middle, over <paramref name="veil"/>.</summary>
    public static MenuShape Card(ColorRgba veil) => new(MenuShapeKind.Card, 0f, 0f, veil);

    /// <summary>Neither bands nor a window: the controls stand on the backdrop, under <paramref name="veil"/> if any.</summary>
    public static MenuShape Free(ColorRgba veil = default) => new(MenuShapeKind.Free, 0f, 0f, veil);

    /// <summary>Gets where the middle band ends on a canvas <paramref name="canvasHeight"/> units tall.</summary>
    public float BandBottom(int canvasHeight) => canvasHeight - this.BandInset;
}
