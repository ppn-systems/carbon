// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Simulation.Fishing;

namespace Carbon.Abstractions.World.Sinks.Environment;

/// <summary>Outbound sink for: casts, to their angler (ADR-083) and to those who see them (ADR-153).</summary>
public interface IFishingOutboundSink
{
    /// <summary>Tells a player the state of their own cast (ADR-083); <paramref name="itemId"/> is set only for a caught fish.</summary>
    void SendFishingChangedEvent(
        ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId, bool isPerfect,
        uint grams, FishSize size, bool isRecord, uint baitId);

    /// <summary>Sends a player the start of the contest on their line (ADR-208).</summary>
    void SendFishFightStartedEvent(ulong connectionId, FishFightSetup setup);

    /// <summary>Tells the connections that see a player what there is to see of that player's cast (ADR-153).</summary>
    void SendAnglerSeenEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, FishSize size);
}
