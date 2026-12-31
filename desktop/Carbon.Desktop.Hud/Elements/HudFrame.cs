// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Per-frame inputs shared by every element of a draw list.</summary>
internal readonly record struct HudFrame(
    IWorldReadModel World,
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
