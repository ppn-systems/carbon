// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.Abstractions.World.Sinks.Environment;

/// <summary>Outbound sink for: the seasonal event that runs (ADR-109).</summary>
public interface ISeasonOutboundSink
{
    /// <summary>Tells a player which seasonal event runs (ADR-109).</summary>
    void SendSeasonChangedEvent(ulong connectionId, SeasonKind season, long endsAtUnixSeconds);
}
