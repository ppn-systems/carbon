// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>When lamps burn: the balloon's lanterns, moored and in flight, and the windows below.</summary>
internal static class LampRule
{
    /// <summary>Returns whether the night is deep enough, 0 to 1, for lamps.</summary>
    public static bool Lit(float night) => night > 0.35f;
}
