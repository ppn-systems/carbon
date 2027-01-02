// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Lava;

/// <summary>What the ground does to who stands on it: the traps of a cavern, then lava.</summary>
internal sealed class GroundHazards(ICavernHazards caverns, ILavaBurns lava) : ICavernHazards
{
    /// <inheritdoc/>
    public void StepLocked(PlayerState state)
    {
        caverns.StepLocked(state);
        lava.StepLocked(state);
    }
}
