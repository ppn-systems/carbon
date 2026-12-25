// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>When a passing effect may light the ground: never on Low, never with reduced flashes.</summary>
internal static class EffectLights
{
    /// <summary>Gets whether effect lights are added under these settings.</summary>
    public static bool Allowed(bool low, bool reduceFlashes) => !low && !reduceFlashes;
}
