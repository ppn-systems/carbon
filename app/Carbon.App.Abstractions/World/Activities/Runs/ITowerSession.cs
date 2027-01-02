// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Views;

namespace Carbon.App.Abstractions.World.Activities.Runs;

/// <summary>The challenge tower (ADR-225): the last state and the commands.</summary>
public interface ITowerSession
{
    /// <summary>Gets the latest state.</summary>
    TowerView View { get; }

    /// <summary>Asks the keeper for the progress.</summary>
    bool TryView(ulong npcNetworkId);

    /// <summary>Starts a run on a floor.</summary>
    bool TryEnter(ulong npcNetworkId, ushort floor);

    /// <summary>Leaves the run.</summary>
    bool TryLeave();

    /// <summary>Takes everything that waits at the keeper.</summary>
    bool TryClaimReward(ulong npcNetworkId);

    /// <summary>Starts the next floor without waiting out the rest.</summary>
    bool TryStartNextFloor();
}
