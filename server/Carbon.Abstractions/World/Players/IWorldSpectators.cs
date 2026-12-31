// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Players;

/// <summary>Who only looks on because their character's one life ended (ADR-202 D11).</summary>
public interface IWorldSpectators
{
    /// <summary>Whether the connection only looks on. Safe from any thread.</summary>
    /// <param name="connectionId">The session's connection id.</param>
    bool IsSpectator(ulong connectionId);
}
