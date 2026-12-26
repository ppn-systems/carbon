// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Camera;

/// <summary>What a camera zoom preset of the display settings means: 0 is wide, 2 is close, and the middle one rests.</summary>
public static class ZoomPreset
{
    private const float Wide = 1.55f;
    private const float Close = 2.40f;

    /// <summary>Returns the zoom of <paramref name="preset"/>; an unknown one rests.</summary>
    public static float ZoomOf(int preset) => preset switch
    {
        0 => Wide,
        2 => Close,
        _ => CameraRig2D.RestingZoom,
    };
}
