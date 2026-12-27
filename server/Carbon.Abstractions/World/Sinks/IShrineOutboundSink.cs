// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Shrines;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>Outbound sink for: prayers at shrines (ADR-126).</summary>
public interface IShrineOutboundSink
{
    /// <summary>Tells a player where their prayer stands and which shrines they used today (ADR-126 D13).</summary>
    void SendShrineChangedEvent(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs);
}
