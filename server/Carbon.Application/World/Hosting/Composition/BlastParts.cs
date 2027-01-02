// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Blasts;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Gear;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the charges of one world: how they are thrown and how they go off (ADR-228).</summary>
internal sealed class BlastParts
{
    public BlastParts(WorldBlueprint built, BlowToll toll, HeldItemUse held)
    {
        LitCharges charges = new();
        this.Throw = new ChargeThrow(
            built.Ground.Traits, built.Ground.Simulation, built.Ground.ChunkWorld, charges, held, built.Character.CombatAnnouncer,
            built.Ground.Clock)
        {
            TickRate = built.Dependencies.TickRate,
        };
        ChargeBlast blast = new(
            built.Ground.Players,
            new BlastMonsters(built.Ground.Simulation, built.Character.MonsterDamage),
            new BlastThrower(
                built.Ground.Simulation, built.Defence.Duels, toll, built.Character.CombatAnnouncer, built.Conflict.Death,
                built.Ground.Clock),
            built.Ground.ChunkWorld.TileSize);
        this.Step = new BlastStep(charges, blast, built.Ground.Clock);
    }

    internal BlastStep Step { get; }

    internal ChargeThrow Throw { get; }
}
