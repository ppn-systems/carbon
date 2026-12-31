// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Rift.Offers;

/// <summary>What an offer comes to.</summary>
internal enum RiftDecision : byte
{
    /// <summary>Somebody can still answer.</summary>
    Wait = 0,

    /// <summary>Those who agreed set out.</summary>
    Start = 1,

    /// <summary>No run comes of it.</summary>
    Over = 2,
}
