// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Messaging capability port allowing sandboxed mod scripts to broadcast world notices and reply to the triggering
/// player (ADR-069).
/// </summary>
public interface IModScriptMessagingPort
{
    /// <summary>Broadcasts a server notice to players in <paramref name="worldId"/>.</summary>
    void Announce(string worldId, string message);

    /// <summary>Replies directly to the triggering player.</summary>
    void Reply(ulong playerConnectionId, string message);
}
