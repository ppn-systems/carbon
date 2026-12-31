// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>What a codex page draws one frame from.</summary>
internal readonly record struct CodexFrame(
    IWorldReadModel World,
    CodexModalState State,
    CodexModalLayout Layout,
    IVectorArtLibrary? Art,
    GameFontSet Fonts,
    Matrix4x4 ScreenProj,
    int ViewportWidth,
    int ViewportHeight,
    Vector2? Mouse,
    bool PointerDown,
    float Time,
    GraphicsQuality Quality,
    bool ReduceMotion = false)
{
    public BitmapFont Font => this.Fonts.Ui;

    /// <summary>Gets what an item card is drawn on over this page, painted with the batches the page was handed.</summary>
    public CardSurface CardSurface(SpriteBatch spriteBatch, GeometryBatch geometry, NineSliceUiSkin skin) => new(
        new CardCanvas(spriteBatch, geometry, skin, this.Fonts, this.Art, this.ScreenProj),
        this.World, this.ViewportWidth, this.ViewportHeight, this.Time, this.Quality);
}
