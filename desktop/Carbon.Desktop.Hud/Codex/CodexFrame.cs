// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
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
}
