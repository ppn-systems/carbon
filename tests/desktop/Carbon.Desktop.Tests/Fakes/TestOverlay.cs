// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Overlays;
using Carbon.App.Ui.Fonts;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A plain frame of the overlays, at 1280x720 and UI scale 1.</summary>
internal static class TestOverlay
{
    public static OverlayFrame Frame(
        CombatFeedbackTracker feedback, CameraRig2D camera, GameFontSet fonts, float time = 0f) => new()
        {
            Feedback = feedback,
            Camera = camera,
            Fonts = fonts,
            Scale = OverlayScale.One,
            Width = 1280,
            Height = 720,
            Time = time,
            ActiveBuilding = -1,
            CombatNumbers = true,
        };
}
