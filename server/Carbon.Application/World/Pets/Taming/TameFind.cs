// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>The beast a treat goes to, or why none can have it.</summary>
/// <param name="Target">The beast; not valid when there is none.</param>
/// <param name="Species">Its archetype.</param>
/// <param name="NetworkId">Its network id.</param>
/// <param name="Refusal">Why there is none.</param>
internal readonly record struct TameFind(Entity Target, ushort Species, ulong NetworkId, PetResult Refusal);
