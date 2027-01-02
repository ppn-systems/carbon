// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Ui.Fonts;

namespace Carbon.App.Hud.Elements;

/// <summary>Per-frame inputs of <see cref="ElementView.Step"/> and <see cref="ElementView.Prepare"/>.</summary>
internal readonly record struct ElementStep(
    float FrameDt,
    int ViewportWidth,
    Vector2? BackgroundMouse,
    CombatFeedbackTracker? Feedback,
    Vector2? AimedWorldPos,
    GameFontSet? Fonts = null,
    bool Covered = false);
