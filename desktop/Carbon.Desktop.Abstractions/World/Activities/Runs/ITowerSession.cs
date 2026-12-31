// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Abstractions.World.Activities.Runs;

/// <summary>The challenge tower (ADR-095): the last state and the commands.</summary>
public interface ITowerSession
{
    /// <summary>Gets the latest state.</summary>
    TowerView View { get; }

    /// <summary>Asks the keeper for the progress and rewards.</summary>
    bool TryView(ulong npcNetworkId);

    /// <summary>Starts a run on a floor.</summary>
    bool TryEnter(ulong npcNetworkId, byte floor);

    /// <summary>Leaves the run.</summary>
    bool TryLeave();

    /// <summary>Claims the reward of a milestone floor.</summary>
    bool TryClaimReward(ulong npcNetworkId, byte floor);
}
