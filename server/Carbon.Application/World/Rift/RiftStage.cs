// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Rift;

/// <summary>Where a started run stands.</summary>
internal enum RiftStage : byte
{
    /// <summary>The members have been moved and the room's monsters are still to come.</summary>
    Moving = 0,

    /// <summary>The room's monsters stand.</summary>
    Fighting = 1,

    /// <summary>The room is cleared and the members stay in it, so that the last blow is seen. The clock stands.</summary>
    LastBlow = 2,

    /// <summary>The boss is dead and the run is settled; the members stay a moment. Nothing can go wrong any more.</summary>
    Farewell = 3,
}
