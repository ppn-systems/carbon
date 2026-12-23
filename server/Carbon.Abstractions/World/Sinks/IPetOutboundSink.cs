// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Sends pet packets (ADR-104).</summary>
public interface IPetOutboundSink
{
    /// <summary>Sends a <c>PetStatus</c> to one player.</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="status">Their stable.</param>
    void SendPetStatus(ulong connectionId, in PetStatusSnapshot status);
}
