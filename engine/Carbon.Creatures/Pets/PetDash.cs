// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Hashing;
using Carbon.Primitives.Time;

namespace Carbon.Creatures.Pets;

/// <summary>
/// When a pet runs ahead of its walking owner, and how far (prompt 293 D7): a pure rule of who the pet is, the tick and
/// how long the owner has walked. Time is cut in slots; in about every other one the pet goes ahead once.
/// </summary>
public static class PetDash
{
    /// <summary>Gets how far ahead of its owner the pet goes on this tick, in pixels; 0 for at the heel.</summary>
    /// <param name="petNetworkId">The pet.</param>
    /// <param name="tick">The server tick.</param>
    /// <param name="walkedTicks">For how many ticks on end the owner has walked.</param>
    /// <param name="tickRate">Ticks in a second.</param>
    public static float Ahead(ulong petNetworkId, ulong tick, uint walkedTicks, int tickRate)
    {
        ulong slot = Ticks(PetHabits.DashSlotSeconds, tickRate);
        ulong run = Ticks(PetHabits.DashSeconds, tickRate);

        // Each pet cuts its slots elsewhere, so that two side by side do not set off together.
        ulong shifted = tick + (SpatialHash.Hash(petNetworkId, 0, 0) % slot);
        ulong draw = SpatialHash.Hash(petNetworkId, unchecked((int)(shifted / slot)), 1);
        if ((draw & 1UL) != 0UL)
        {
            return 0f;
        }

        ulong into = shifted % slot;
        ulong start = (draw >> 8) % (slot - run + 1UL);

        // A run starts only for an owner who was already under way for a while when it did.
        if (into < start || into >= start + run || walkedTicks < Ticks(PetHabits.DashAfterWalkSeconds, tickRate) + (into - start))
        {
            return 0f;
        }

        uint spread = (uint)(PetHabits.DashPixels - PetHabits.DashShortestPixels) + 1U;
        return PetHabits.DashShortestPixels + (uint)((draw >> 40) % spread);
    }

    private static ulong Ticks(float seconds, int tickRate) => SimulationTicks.CutOff(seconds, tickRate);
}
