// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Blasts;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Props;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the charges of one world: how they are set down and how they go off (ADR-228, ADR-229).</summary>
internal sealed class BlastParts
{
    public BlastParts(WorldBlueprint built, BlowToll toll, HeldItemUse held, PlayerRousing rousing)
    {
        LitCharges charges = new();
        this.SetDown = new ChargeSetDown(
            built.Ground.Traits, built.Ground.Simulation, built.Ground.ChunkWorld, charges, held, built.Character.CombatAnnouncer,
            built.Ground.Clock)
        {
            Rousing = rousing,
            TickRate = built.Dependencies.TickRate,
        };
        ChargeBlast blast = new(
            built.Ground.Players,
            new BlastMonsters(built.Ground.Simulation, built.Character.MonsterDamage),
            new BlastSelfHarm(
                built.Ground.Simulation, built.Defence.Duels, toll, built.Character.CombatAnnouncer, built.Conflict.Death,
                built.Ground.Clock),
            new BlastRocks(
                built.Ground.ChunkWorld,
                new PropDamage(
                    built.Ground.ChunkWorld, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate,
                    built.Ground.DirtyChunks.Keys),
                built.Hand.PropBreaking, built.Hand.PropNotice, built.Hand.Motherlodes.Strikes),
            built.Ground.ChunkWorld.TileSize);
        this.Step = new BlastStep(charges, blast, built.Ground.Clock);
    }

    internal BlastStep Step { get; }

    internal ChargeSetDown SetDown { get; }
}
