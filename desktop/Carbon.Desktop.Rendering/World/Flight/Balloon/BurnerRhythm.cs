// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>When the burner burns: it breathes, a burst every three seconds, longer while the balloon rises.</summary>
internal static class BurnerRhythm
{
    private const float Period = 3f;
    private const float DockedBurst = 0.5f;
    private const float RisingBurst = 1.7f;

    /// <summary>Returns whether it burns; steadily when flashes are to be spared.</summary>
    public static bool Burns(float time, bool rising, bool steady)
    {
        if (steady)
        {
            return true;
        }

        float into = time % Period;
        return into < (rising ? RisingBurst : DockedBurst);
    }
}
