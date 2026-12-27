// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Towers;

namespace Carbon.Desktop.Abstractions.World.Towers;

/// <summary>The challenge tower (ADR-095): the last state and the commands.</summary>
public interface ITowerSession
{
    /// <summary>Gets the latest state.</summary>
    TowerView View { get; }

    /// <summary>Sends a command at a keeper; the answer shows in <see cref="View"/>.</summary>
    bool TrySend(TowerAction action, ulong npcNetworkId, byte floor);
}
