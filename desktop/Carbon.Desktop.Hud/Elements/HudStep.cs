// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Fonts;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Per-frame inputs of <see cref="HudElementView.Step"/> and <see cref="HudElementView.Prepare"/>.</summary>
internal readonly record struct HudStep(
    IWorldReadModel World,
    float FrameDt,
    int ViewportWidth,
    Vector2? BackgroundMouse,
    CombatFeedbackTracker? Feedback,
    Vector2? AimedWorldPos,
    GameFontSet? Fonts = null,
    bool Covered = false);
