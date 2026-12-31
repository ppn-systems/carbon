// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>What a codex page draws one frame from.</summary>
internal readonly record struct CodexFrame(HudWindowFrame Window, CodexModalState State, CodexModalLayout Layout, bool PointerDown)
{
    public IVectorArtLibrary? Art => this.Window.Art;

    public GameFontSet Fonts => this.Window.Fonts;

    public BitmapFont Font => this.Window.Font;

    public int ViewportWidth => this.Window.ViewportWidth;

    public int ViewportHeight => this.Window.ViewportHeight;

    public Vector2? Mouse => this.Window.Mouse;

    public float Time => this.Window.AnimTime;

    public GraphicsQuality Quality => this.Window.Quality;

    public bool ReduceMotion => this.Window.ReduceMotion;

    /// <summary>Gets what an item card is drawn on over this page.</summary>
    public CardSurface CardSurface => this.Window.CardSurface;
}
