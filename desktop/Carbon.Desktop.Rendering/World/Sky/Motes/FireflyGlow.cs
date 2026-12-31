// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>A firefly glows and goes dark for a while instead of pulsing evenly.</summary>
internal static class FireflyGlow
{
    private const float Ramp = 0.12f;
    private const float Lit = 0.52f;

    /// <summary>Returns how brightly a firefly of this phase glows: 0, half or full.</summary>
    public static float At(float time, float phase)
    {
        float period = 2.6f + (phase % 1.7f);
        float into = ((time / period) + (phase * 0.37f)) % 1f;
        if (into >= Lit)
        {
            return 0f;
        }

        return into < Ramp || into > Lit - Ramp ? 0.5f : 1f;
    }
}
