// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Building;

/// <summary>What a player asks about who may build on their land.</summary>
public interface IWorldBuildRightsService
{
    /// <summary>Queues granting or revoking shared building and door access for another character by name (ADR-046 D1/D3).</summary>
    ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow);
}
