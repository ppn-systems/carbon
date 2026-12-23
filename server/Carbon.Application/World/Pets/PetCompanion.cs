// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Pets;

/// <summary>What the world remembers of one player's following pet; nothing here is saved.</summary>
internal sealed class PetCompanion
{
    public PetRecord? Spawned { get; set; }
    public Entity Entity { get; set; }
    public ulong NetworkId { get; set; }
    public byte SpawnedLevel { get; set; }
    public PetPresence Presence { get; set; }
    public PetResult Result { get; set; }
    public bool IsDirty { get; set; }
    public Entity OwnerTarget { get; set; }
    public ulong OwnerTargetUntil { get; set; }
    public Entity Attacker { get; set; }
    public ulong AttackerUntil { get; set; }
    public Entity Engaged { get; set; }
    public ulong NextBiteTick { get; set; }
    public ulong NextHurtTick { get; set; }
    public ulong NextDistractTick { get; set; }
    public Entity Distracted { get; set; }
    public ulong DistractedUntil { get; set; }
    public Vector2? Hint { get; set; }

    /// <summary>Gets or sets whether the pet's own bite is being resolved, so it does not count as the owner's target.</summary>
    public bool IsBiting { get; set; }
}
