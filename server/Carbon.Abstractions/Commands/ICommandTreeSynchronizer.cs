// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Permissions;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Port responsible for building and pushing permission-filtered slash command trees to connected clients (ADR-065).
/// </summary>
public interface ICommandTreeSynchronizer
{
    /// <summary>Builds the permission-filtered wire entries visible to <paramref name="caller"/>.</summary>
    string[] BuildCommandTree(CommandCaller caller);

    /// <summary>Pushes an updated command tree to a single active connection.</summary>
    void SyncCommandTreeToConnection(ulong connectionId, string characterName);

    /// <summary>Pushes refreshed command trees to every online connection.</summary>
    void BroadcastCommandTrees();
}
