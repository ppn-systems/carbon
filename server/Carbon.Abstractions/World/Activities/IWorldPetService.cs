// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Creatures.Pets;

namespace Carbon.Abstractions.World.Activities;

/// <summary>The pets of one world (ADR-104).</summary>
public interface IWorldPetService
{
    /// <summary>Queues summoning, dismissing, feeding or releasing a pet for the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, PetAction action, byte slot, byte bagSlot);
}
