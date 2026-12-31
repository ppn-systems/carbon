// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks.Places;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Where an actor meets the ground and what it stands, rides or wades on. The ground pass reads it for the shadow and
/// the markers, the presenters for the figure, so both agree.
/// </summary>
/// <param name="Foot">The point of the ground under the figure.</param>
/// <param name="Radius">The radius on the ground: the collider's, or the animal's when riding.</param>
/// <param name="BodyRadius">The figure's own radius, riding or not.</param>
/// <param name="Height">The height for the sun shadow: the rig's, or the animal's when riding.</param>
/// <param name="Jump">Height above the ground.</param>
/// <param name="Aboard">Whether the actor is on board a boat.</param>
/// <param name="Boat">The art of that boat.</param>
/// <param name="Wade">How deep in water.</param>
/// <param name="Mount">The animal ridden.</param>
/// <param name="Rest">The rest pose shown, or none.</param>
internal readonly record struct ActorFooting(
    Vector2 Foot,
    float Radius,
    float BodyRadius,
    float Height,
    float Jump,
    bool Aboard,
    CompiledRideArt? Boat,
    WadingRenderer.Wade Wade,
    CompiledRideArt? Mount,
    RestMode Rest)
{
    private const float DefaultHeight = 35f;

    /// <summary>Whether the actor rides an animal.</summary>
    public bool IsRiding => this.Mount is not null;

    /// <summary>Whether a jump lifts the figure clear of the water.</summary>
    public bool ClearOfWater => this.Jump > 2f;

    /// <summary>Whether the actor stands on the ground itself, or rides something that does, so a shadow falls there.</summary>
    public bool IsGrounded => !this.InBed && !this.Aboard && !(this.Wade.IsWading && !this.ClearOfWater);

    /// <summary>Whether the actor lies in a bed, or is on the way into or out of it.</summary>
    public bool InBed { get; init; }

    /// <summary>Whether the tile under the actor holds water, from the first one on, before any depth shows.</summary>
    public bool OnWaterTile { get; init; }

    /// <summary>Whether an actor here can get on or off an animal: nobody does in a boat or in water.</summary>
    public bool CanGetOnOrOff => !this.Aboard && !this.Wade.IsWading && !this.OnWaterTile;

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
        bool flying = world.IsLocalPlayerFlying;
        float hoverBob = flying ? MathF.Sin(animTime * 3.0f) * 2.0f : 0f;
        float jump = MathF.Max(0f, MathF.Max(0f, world.LocalPlayerJumpHeight) + hoverBob);
        float radius = sim.Entities.GetCollider(entity).Radius;
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float height = art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? rig, out _)
            ? rig!.WorldHeight
            : DefaultHeight;
        bool fallen = WorldActorRenderer.IsLocalFallen(world);
        uint held = world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? world.GetInventorySlot(world.SelectedHotbarSlot).ItemId : 0U;
        bool aboard = BoatAboard.IsLocal(world);
        WadingRenderer.Wade wade = flying || aboard
            ? default
            : WadingRenderer.Resolve(world.ChunkWorld, position, height, radius);
        CompiledRideArt? mount = flying || fallen
            ? null
            : MountRiding.ArtUnder(art, world, world, held, WorldActorRenderer.ResolveLocalStatusVisuals(world).VisualEffects, position);

        wade = InSpring(world, new Vector2(position.X, position.Y + radius), height, radius, flying || aboard || mount is not null) ?? wade;

        bool downed = previewDowned || fallen;
        bool still = !ActorGait.IsDrawnWalking(velocity) && !world.Pose.Action.IsActive && world.Pose.SwingTimer <= 0f;
        RestMode rest = downed || wade.IsWading || !still || ActorClipResolver.RestClip(world.Needs.RestMode) is null
            ? RestMode.None
            : world.Needs.RestMode;
        Vector2 foot = new(position.X, position.Y + radius);
        footing = new ActorFooting(foot, mount?.ShadowRadius ?? radius, radius, mount?.Behind.WorldHeight ?? height, jump, aboard, aboard ? BoatAboard.ArtOf(art, held) : null, wade, mount, rest)
        {
            InBed = !downed && world.Needs.RestPicture.InBed,
            OnWaterTile = world.ChunkWorld.Water.GetWaterTierAt(position) != WaterDepthTier.Dry,
        };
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
        bool aboard = BoatAboard.Is(world, in remote);
        WadingRenderer.Wade wade = aboard ? default : WadingRenderer.Resolve(world.ChunkWorld, remote.Position, height, radius);
        CompiledRideArt? mount = alivePlayer
            ? MountRiding.ArtUnder(art, world, world, remote.EquippedWeaponId, remote.VisualEffects, remote.Position)
            : null;
        Vector2 foot = new(remote.Position.X, remote.Position.Y + radius);
        wade = InSpring(world, foot, height, radius, aboard || mount is not null) ?? wade;
        bool still = !ActorGait.IsDrawnWalking(remote.Velocity) && remote.AttackAnimRemaining <= 0f;
        RestMode rest = !alivePlayer || wade.IsWading || !still ? RestMode.None : remote.Rest.Mode;
        return new ActorFooting(foot, mount?.ShadowRadius ?? radius, radius, mount?.Behind.WorldHeight ?? height, jump, aboard, aboard ? BoatAboard.ArtOf(art, remote.EquippedWeaponId) : null, wade, mount, rest)
        {
            InBed = alivePlayer && remote.Rest.InBed,
            OnWaterTile = world.ChunkWorld.Water.GetWaterTierAt(remote.Position) != WaterDepthTier.Dry,
        };
    }

    // A hot spring is no water of the terrain (ADR-213): only the picture stands a body in it to the waist.
    private static WadingRenderer.Wade? InSpring(IWorldReadModel world, Vector2 foot, float height, float radius, bool carried) =>
        !carried && SpringPool.IsBathing(world.ChunkWorld, foot) ? WadingRenderer.Bathing(height, radius) : null;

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
