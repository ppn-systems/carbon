// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Environment;

namespace Carbon.Abstractions.World.Sinks.Environment;

/// <summary>Sends furnace windows their state (ADR-053).</summary>
public interface IFurnaceOutboundSink
{
    /// <summary>Sends a <c>FurnaceChangedEvent</c> to one player.</summary>
    /// <param name="connectionId">The watching player's connection.</param>
    /// <param name="status">The furnace state.</param>
    void SendFurnaceChangedEvent(ulong connectionId, in FurnaceStatusSnapshot status);
}
