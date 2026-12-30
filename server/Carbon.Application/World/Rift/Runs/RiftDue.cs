// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Rift.Runs;

/// <summary>What a run asks of the world on one tick.</summary>
internal enum RiftDue : byte
{
    Nothing = 0,

    /// <summary>Spawn the monsters of the room the members are in.</summary>
    OpenRoom = 1,

    /// <summary>The boss has fallen: settle what the run earns.</summary>
    Settle = 2,

    /// <summary>The farewell is over: send the members home.</summary>
    SendHome = 3,
}
