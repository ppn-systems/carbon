// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Elements;

/// <summary>Per-frame inputs shared by every element of a draw list.</summary>
internal readonly record struct ElementFrame(
    GameFontSet Fonts,
    GeometryBatch Geometry,
    NineSliceUiSkin Skin,
    IVectorArtLibrary? Art,
    float AnimTime,
    int ViewportWidth,
    int ViewportHeight,
    Vector2? BackgroundMouse,
    CombatFeedbackTracker? Feedback,
    DeathView? Death = null,
    bool RespawnPending = false,
    Vector2? PlayerCanvasPos = null,
    float NightDepth = 0f,
    int RespawnWait = 0,
    float CameraZoom = CameraRig2D.RestingZoom)
{
    public BitmapFont Font => this.Fonts.Ui;
}
