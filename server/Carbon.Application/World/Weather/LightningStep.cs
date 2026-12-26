// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Weather;

/// <summary>Lands the strikes that are due, then, in a storm, warns of the next ones. Call under the world lock.</summary>
internal sealed class LightningStep(Storm storm, LightningStrike strike)
{
    public void StepLocked()
    {
        while (storm.TryTakeDueLocked(out Vector2 position))
        {
            strike.LandLocked(position);
        }

        storm.GatherLocked();
    }
}
