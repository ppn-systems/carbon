// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>How a fisher stands and holds the rod for one frame.</summary>
/// <param name="Clip">The clip they hold, or <see langword="null"/> for their own.</param>
/// <param name="RodAngle">The screen angle of the rod's tip.</param>
/// <param name="Bend">Steps the rod's outer part is bent, positive clockwise.</param>
/// <param name="ShowsRod">Whether the rod is in sight.</param>
internal readonly record struct CastPose(string? Clip, float RodAngle, int Bend, bool ShowsRod)
{
    /// <summary>Gets the pose of a body the cast leaves alone.</summary>
    public static CastPose Free => new(null, 0f, 0, ShowsRod: true);
}
