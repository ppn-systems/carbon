// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>What the world drawn behind the HUD tells a frame of it.</summary>
/// <param name="Feedback">Combat feedback that picks the monster target, if any.</param>
/// <param name="PlayerWindowPos">Where the hero stands on screen, in window pixels, if known.</param>
/// <param name="TimeOfDayHour">The hour of the world, used while the session has none.</param>
/// <param name="NightFactor">How much of the night is on the land, 0 to 1.</param>
/// <param name="RainIntensity">How hard it rains, 0 to 1.</param>
/// <param name="NightDepth">How deep the night is, 0 to 1.</param>
/// <param name="CameraZoom">The camera's zoom.</param>
public readonly record struct HudBackdrop(
    CombatFeedbackTracker? Feedback,
    Vector2? PlayerWindowPos,
    float TimeOfDayHour,
    float NightFactor,
    float RainIntensity,
    float NightDepth,
    float CameraZoom)
{
    /// <summary>Gets a clear noon at the resting zoom: what a caller without a world picture draws over.</summary>
    public static HudBackdrop Noon => new(null, null, 12f, 0f, 0f, 0f, CameraRig2D.RestingZoom);
}
