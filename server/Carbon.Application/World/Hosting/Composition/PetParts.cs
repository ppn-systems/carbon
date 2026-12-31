// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Pets.Taming;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes pets of one world.</summary>
internal sealed class PetParts
{
    public PetParts(WorldBlueprint built)
    {
        Pets.Care.PetBag petBag = new(built.Character.BagLocks, built.Ground.BagReplicator);
        this.PetStable = new Pets.PetStable(built.Gate, built.Ground.Players, built.Creature.CreatureContent.Pets, petBag, built.Character.Changes, built.Ground.Commands);
        this.TameClaims = new Pets.Taming.TameClaims(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Creature.CreatureContent.Pets);
        this.PetAttention = new Pets.Combat.PetAttention(built.Ground.Simulation, built.Ground.Clock, built.Dependencies.TickRate);
        this.PetGrowth = new Pets.Care.PetGrowth(built.Creature.CreatureContent.Pets, built.Character.Changes);
        this.PetTaming = new Pets.Taming.PetTaming(
            built.Creature.CreatureContent.Pets,
            new Pets.Taming.TameSearch(
                built.Ground.Simulation,
                new Pets.Taming.TameableBeasts(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Arena.LivingMonsters, built.Treasure.TreasureGuards),
                built.Ground.ChunkWorld.Physics, built.Ground.PartyShare, built.Dependencies.TileSize, WorldLayers.Monster),
            petBag, new Pets.Taming.TameRoll(built.Ground.Entropy, built.Ground.Clock),
            new Pets.Taming.WildCapture(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Character.PlayerDeeds), built.Character.Changes, built.Ground.Traits.IsArena);
        Pets.Combat.PetDistraction petDistraction = new(built.Ground.Simulation, built.Arena.LivingMonsters, built.Environment.BossFight, built.Ground.Clock, built.Dependencies.TickRate);
        Pets.PetTraits petTraits = new(
            new Pets.Care.PetFetch(built.Creature.LyingLoot, built.Arena.LootPickup, built.Ground.Clock, built.Dependencies.TileSize, WorldDefaults.DefaultEntityRadius),
            new Pets.Combat.PetLookout(built.Ground.Simulation, built.Arena.LivingMonsters, built.Ground.ChunkWorld, built.Dependencies.TileSize, WorldLayers.Monster),
            petDistraction, built.Ground.Clock, built.Dependencies.TickRate);
        this.PetSpawner = new Pets.PetSpawner(built.Ground.Simulation, built.Ground.Ids, built.Settlement.PetIdentities, petDistraction, WorldDefaults.DefaultEntityRadius);
        Pets.Care.PetVitals petVitals = new(built.Ground.Simulation, built.Character.Changes);
        Pets.Combat.PetFight petFight = new(
            built.Ground.Simulation,
            new Pets.Combat.PetPursuit(built.Ground.Simulation, built.Arena.LivingMonsters, built.Ground.ChunkWorld.Physics, built.Ground.Clock, built.Dependencies.TileSize),
            new Pets.Combat.PetMovement(built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.TickRate),
            new Pets.Combat.PetWounds(built.Ground.Simulation, built.Environment.BossFight, petVitals, this.PetSpawner, built.Ground.Time, built.Ground.Clock, built.Dependencies.TickRate),
            new Pets.Combat.PetBite(built.Character.MonsterDamage, built.Ground.Tables, new Pets.Combat.PetSlow(built.Character.StatusEffects, built.Arena.LivingMonsters, built.Environment.BossFight), built.Ground.Clock, built.Dependencies.TickRate),
            built.Ground.Clock, built.Dependencies.TickRate);
        this.PetStep = new Pets.PetStep(
            built.Creature.CreatureContent.Pets, built.Ground.Players, built.Ground.Simulation,
            new Pets.PetOwnerTurn(
                built.Ground.Simulation,
                new Pets.PetKeeper(this.PetSpawner, built.Hand.Vehicles, built.Character.Changes, built.Ground.Time, built.Ground.Traits.IsArena),
                new Pets.Care.PetUpkeep(petVitals, built.Character.Changes, built.Ground.Clock, built.Dependencies.TickRate),
                petFight, petTraits, new Pets.PetStatusReport(built.Ground.Time, built.Ground.Outbound)));
    }

    internal PetAttention PetAttention { get; }

    internal PetGrowth PetGrowth { get; }

    internal PetSpawner PetSpawner { get; }

    internal PetStable PetStable { get; }

    internal PetStep PetStep { get; }

    internal PetTaming PetTaming { get; }

    internal TameClaims TameClaims { get; }
}
