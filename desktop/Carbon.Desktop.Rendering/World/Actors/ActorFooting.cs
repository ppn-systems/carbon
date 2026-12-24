// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Items.Catalog;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Where an actor meets the ground and what it stands, rides or wades on. The ground pass reads it for the shadow and
/// the markers, the presenters for the figure, so both agree.
/// </summary>
/// <param name="Foot">The point of the ground under the figure.</param>
/// <param name="Radius">The collider radius.</param>
/// <param name="Height">The rig's height, for the sun shadow.</param>
/// <param name="Jump">Height above the ground.</param>
/// <param name="Hull">The boat aboard, if any.</param>
/// <param name="Wade">How deep in water.</param>
/// <param name="Mount">The animal ridden.</param>
/// <param name="Rest">The rest pose shown, or none.</param>
internal readonly record struct ActorFooting(
    Vector2 Foot,
    float Radius,
    float Height,
    float Jump,
    BoatRenderer.Hull Hull,
    WadingRenderer.Wade Wade,
    MountRenderer.Breed Mount,
    RestMode Rest)
{
    private const float DefaultHeight = 35f;

    /// <summary>Whether the actor rides an animal.</summary>
    public bool IsRiding => this.Mount != MountRenderer.Breed.None;

    /// <summary>Whether a jump lifts the figure clear of the water.</summary>
    public bool ClearOfWater => this.Jump > 2f;

    /// <summary>Whether the actor stands on the ground itself, so a shadow falls there.</summary>
    public bool IsGrounded => !this.IsRiding && !this.Hull.IsAboard && !(this.Wade.IsWading && !this.ClearOfWater);

    /// <summary>The footing of the local player; <see langword="false"/> when the entity is not the local player.</summary>
    public static bool TryLocal(IWorldReadModel world, Entity entity, IVectorArtLibrary? art, bool previewDowned, float animTime, out ActorFooting footing)
    {
        footing = default;
        WorldSimulation sim = world.Simulation;
        if (entity != world.LocalPlayer || !sim.Entities.HasTransform(entity) || !sim.Entities.HasCollider(entity))
        {
            return false;
        }

        Vector2 position = world.LocalPlayerInterpolatedPosition;
        bool flying = world.IsLocalPlayerCreativeFlying;
        float hoverBob = flying ? MathF.Sin(animTime * 3.0f) * 2.0f : 0f;
        float jump = MathF.Max(0f, MathF.Max(0f, world.LocalPlayerJumpHeight) + hoverBob);
        float radius = sim.Entities.GetCollider(entity).Radius;
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float height = art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? rig, out _)
            ? rig!.WorldHeight
            : DefaultHeight;
        bool fallen = WorldActorRenderer.IsLocalFallen(world);
        uint held = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? world.GetInventorySlot(world.SelectedHotbarSlot).ItemId : 0U;
        BoatRenderer.Hull hull = flying || fallen
            ? default
            : BoatRenderer.Resolve(world.ChunkWorld, ActorMotion.HeldDefinition(world, held), position);
        WadingRenderer.Wade wade = flying || hull.IsAboard
            ? default
            : WadingRenderer.Resolve(world.ChunkWorld, position, height, radius);
        MountRenderer.Breed mount = flying || fallen
            ? MountRenderer.Breed.None
            : MountRenderer.Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, ActorMotion.HeldDefinition(world, held), WorldActorRenderer.ResolveLocalStatusVisuals(world).VisualEffects, position);

        bool downed = previewDowned || fallen;
        bool still = velocity.LengthSquared() <= 9f && !world.CurrentAction.IsActive && world.AttackSwingTimer <= 0f;
        RestMode rest = downed || wade.IsWading || !still || ActorClipResolver.RestClip(world.LocalPlayerRestMode) is null
            ? RestMode.None
            : world.LocalPlayerRestMode;
        footing = new ActorFooting(new Vector2(position.X, position.Y + radius), radius, height, jump, hull, wade, mount, rest);
        return true;
    }

    /// <summary>The footing of a replicated actor (a player, villager, monster or pet).</summary>
    public static ActorFooting Remote(IWorldReadModel world, in RemoteEntityView remote, IVectorArtLibrary? art)
    {
        float radius = remote.Radius > 0f ? remote.Radius : 7f;
        float jump = MathF.Max(0f, remote.JumpHeight);
        float height = DefaultHeight;
        if (art is not null && TryRig(world, in remote, art, out CompiledVectorRig? rig, out _))
        {
            height = rig!.WorldHeight;
        }

        bool alivePlayer = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f);
        BoatRenderer.Hull hull = alivePlayer
            ? BoatRenderer.Resolve(world.ChunkWorld, ActorMotion.HeldDefinition(world, remote.EquippedWeaponId), remote.Position)
            : default;
        WadingRenderer.Wade wade = hull.IsAboard ? default : WadingRenderer.Resolve(world.ChunkWorld, remote.Position, height, radius);
        MountRenderer.Breed mount = alivePlayer
            ? MountRenderer.Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, ActorMotion.HeldDefinition(world, remote.EquippedWeaponId), remote.VisualEffects, remote.Position)
            : MountRenderer.Breed.None;
        return new ActorFooting(new Vector2(remote.Position.X, remote.Position.Y + radius), radius, height, jump, hull, wade, mount, RestMode.None);
    }

    /// <summary>The rig a replicated actor is drawn with, and the colours of a player's look.</summary>
    public static bool TryRig(IWorldReadModel world, in RemoteEntityView remote, IVectorArtLibrary art, out CompiledVectorRig? rig, out CharacterPalette palette)
    {
        rig = null;
        palette = CharacterPalette.Default;
        return remote.Kind switch
        {
            EntityKind.Player => CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out rig, out palette),
            EntityKind.Npc => art.TryGetNpc(remote.ArchetypeId, out rig),
            EntityKind.Monster or EntityKind.Pet => art.TryGetMonster(remote.ArchetypeId, out rig),
            EntityKind.Projectile or EntityKind.LootDrop or _ => false,
        };
    }
}
