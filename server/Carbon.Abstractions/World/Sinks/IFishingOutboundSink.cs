// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Outbound sink for: a player's own cast (ADR-083).</summary>
public interface IFishingOutboundSink
{
    /// <summary>Tells a player the state of their own cast (ADR-083); <paramref name="itemId"/> is set only for a caught fish.</summary>
    void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId);
}
