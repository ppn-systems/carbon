// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Where a drop is in its fall.</summary>
/// <param name="Offset">How far the item is from where it will lie: sideways, and above the ground (negative Y).</param>
/// <param name="Beam">How far its beam has grown, 0 to 1; 0 until it has landed.</param>
/// <param name="Landed">Whether it has touched the ground, so the marks under it show.</param>
internal readonly record struct LootPose(Vector2 Offset, float Beam, bool Landed)
{
    /// <summary>A drop at rest.</summary>
    public static LootPose Lying => new(Vector2.Zero, 1f, true);
}
