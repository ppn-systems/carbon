// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>Per-frame inputs of <see cref="HudWindow.Render"/>.</summary>
/// <param name="World">The world read model the windows draw from.</param>
/// <param name="Art">The vector art store, or null when art is unavailable.</param>
/// <param name="SpriteBatch">The sprite batch for window skins, text and icons.</param>
/// <param name="Geometry">The geometry batch for scrims and panel geometry.</param>
/// <param name="Skin">The nine-slice UI skin.</param>
/// <param name="Fonts">The HUD font set.</param>
/// <param name="BackdropProj">Unscaled projection for the full-screen scrim, which must cover the viewport at every scale.</param>
/// <param name="ScreenProj">Panel projection; the open/close transition scales it about the viewport centre.</param>
/// <param name="ViewportWidth">Canvas width.</param>
/// <param name="ViewportHeight">Canvas height.</param>
/// <param name="Mouse">The mouse in canvas coordinates, or null when the window should not react to it.</param>
/// <param name="AnimTime">Accumulated animation time in seconds.</param>
/// <param name="TransitionAlpha">The open/close animation's alpha.</param>
/// <param name="Quality">The graphics quality, which decides how gear glows.</param>
/// <param name="ReduceMotion">Whether movement in windows is replaced by fades.</param>
internal readonly record struct HudWindowFrame(
    IWorldReadModel World,
    IVectorArtLibrary? Art,
    SpriteBatch SpriteBatch,
    GeometryBatch Geometry,
    NineSliceUiSkin Skin,
    GameFontSet Fonts,
    Matrix4x4 BackdropProj,
    Matrix4x4 ScreenProj,
    int ViewportWidth,
    int ViewportHeight,
    Vector2? Mouse,
    float AnimTime,
    float TransitionAlpha,
    GraphicsQuality Quality = GraphicsQuality.High,
    bool ReduceMotion = false)
{
    public BitmapFont Font => this.Fonts.Ui;

    /// <summary>Gets what an item card is drawn on over this window.</summary>
    public CardSurface CardSurface => new(
        new CardCanvas(this.SpriteBatch, this.Geometry, this.Skin, this.Fonts, this.Art, this.ScreenProj),
        this.World, this.ViewportWidth, this.ViewportHeight, this.AnimTime, this.Quality);

    /// <summary>Dims the world behind the window; the alpha follows the open/close transition.</summary>
    public void DrawScrim(byte baseAlpha)
    {
        this.Geometry.Begin(this.BackdropProj);
        this.Geometry.FillRectangle(new RectangleF(0f, 0f, this.ViewportWidth, this.ViewportHeight), new ColorRgba(4, 6, 12, ModalTransition.ScaleAlpha(baseAlpha, this.TransitionAlpha)));
        this.Geometry.End();
    }
}
