// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>How far the wind has carried the petals: integrated per frame, so a change in wind moves none.</summary>
internal static class PetalDrift
{
    public const int Cell = 176;
    private const float PerSecond = 16f;

    public static float Advance(float drift, float windStrength, float dt) => (drift + (PerSecond * windStrength * dt)) % Cell;
}
