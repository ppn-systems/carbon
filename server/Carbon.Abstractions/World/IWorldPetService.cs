// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>The pets of one world (ADR-104).</summary>
public interface IWorldPetService
{
    /// <summary>Queues summoning, dismissing, feeding or releasing a pet for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, PetAction action, byte slot, byte bagSlot);
}
