// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>Party rifts (ADR-106): the last state and the commands.</summary>
public interface IRiftSession
{
    /// <summary>Gets the latest state.</summary>
    RiftView View { get; }

    /// <summary>Asks the keeper for the record and offer.</summary>
    bool TryView(ulong npcNetworkId);

    /// <summary>Offers the party a rift of one tier.</summary>
    bool TryOpen(ulong npcNetworkId, byte tier);

    /// <summary>Accepts or declines the offer held.</summary>
    bool TryAnswer(bool accept);

    /// <summary>Leaves the rift.</summary>
    bool TryLeave();
}
