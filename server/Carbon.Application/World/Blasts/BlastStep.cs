// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;

namespace Carbon.Application.World.Blasts;

/// <summary>Sets off the charges that have burned down. Call under the world lock.</summary>
internal sealed class BlastStep(LitCharges charges, ChargeBlast blast, IWorldClock clock)
{
    public void StepLocked()
    {
        while (charges.TryTakeDue(clock.CurrentTick, out LitCharge charge))
        {
            blast.GoOffLocked(in charge);
        }
    }
}
