// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Water;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.Rendering.World.Actors.Mounts;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.App.Rendering.World.Actors;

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
    public static bool TryLocal(in FigureViews views, in HeroViews own, Entity entity, IVectorArtLibrary? art, bool previewDowned, float animTime, out ActorFooting footing, bool reduceMotion = false)
    {
        footing = default;
        WorldSimulation sim = views.Terrain.Simulation;
        if (entity != own.Combat.LocalPlayer || !sim.Entities.HasTransform(entity) || !sim.Entities.HasCollider(entity))
        {
            return false;
        }

        Vector2 position = views.Terrain.LocalPlayerInterpolatedPosition;
        bool flying = own.Combat.IsLocalPlayerFlying;
        float hoverBob = flying ? FlightClouds.Bob(LocalActorPresenter.LocalActorTrackKey, animTime, reduceMotion) : 0f;
        float jump = MathF.Max(0f, MathF.Max(0f, views.Terrain.LocalPlayerJumpHeight) + hoverBob);
        float radius = sim.Entities.GetCollider(entity).Radius;
        Vector2 velocity = sim.Entities.HasVelocity(entity) ? sim.Entities.GetVelocity(entity).Linear : Vector2.Zero;
        float height = art is not null && CharacterLookResolver.TryResolve(art, views.Profile.Races.Current, views.Profile.LocalPlayerLook, out CompiledVectorRig? rig, out _)
            ? rig!.WorldHeight
            : DefaultHeight;
        bool fallen = WorldActorRenderer.IsLocalFallen(own);
        uint held = views.Inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? views.Inventory.GetInventorySlot(views.Inventory.SelectedHotbarSlot).ItemId : 0U;
        bool aboard = BoatAboard.IsLocal(views, own);
        WadingRenderer.Wade wade = flying || aboard
            ? default
            : WadingRenderer.Resolve(views.Terrain.ChunkWorld, position, height, radius);
        wade = InLava(views.Terrain, position, height, radius, flying || aboard) ?? wade;
        CompiledRideArt? mount = flying || fallen
            ? null
            : MountRiding.ArtUnder(art, views.Terrain, views.Inventory, held, WorldActorRenderer.ResolveLocalStatusVisuals(own.Combat).VisualEffects, position);

        wade = InSpring(views.Terrain, new Vector2(position.X, position.Y + radius), height, radius, flying || aboard || mount is not null) ?? wade;

        bool downed = previewDowned || fallen;
        bool still = !ActorGait.IsDrawnWalking(velocity) && !own.Combat.Pose.Action.IsActive && own.Combat.Pose.SwingTimer <= 0f;
        RestMode rest = downed || wade.IsWading || !still || ActorClipResolver.RestClip(own.Combat.Needs.RestMode) is null
            ? RestMode.None
            : own.Combat.Needs.RestMode;
        Vector2 foot = new(position.X, position.Y + radius);
        footing = new ActorFooting(foot, mount?.ShadowRadius ?? radius, radius, mount?.Behind.WorldHeight ?? height, jump, aboard, aboard ? BoatAboard.ArtOf(art, held) : null, wade, mount, rest)
        {
            InBed = !downed && own.Combat.Needs.RestPicture.InBed,
            OnWaterTile = views.Terrain.ChunkWorld.Water.GetWaterTierAt(position) != WaterDepthTier.Dry,
        };
        return true;
    }

    /// <summary>The footing of a replicated actor (a player, villager, monster or pet).</summary>
    public static ActorFooting Remote(in FigureViews views, in RemoteEntityView remote, IVectorArtLibrary? art)
    {
        float radius = remote.Radius > 0f ? remote.Radius : 7f;
        float jump = MathF.Max(0f, remote.JumpHeight);
        float height = DefaultHeight;
        float draught = 0f;
        if (art is not null && TryRig(views.Profile, in remote, art, out CompiledVectorRig? rig, out _))
        {
            height = rig!.WorldHeight;
            draught = rig.LavaDraught;
        }

        bool alivePlayer = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f);
        bool aboard = BoatAboard.Is(views.Terrain, views.Inventory, in remote);
        WadingRenderer.Wade wade = aboard ? default : WadingRenderer.Resolve(views.Terrain.ChunkWorld, remote.Position, height, radius);
        wade = InLava(views.Terrain, remote.Position, height, radius, aboard, draught) ?? wade;
        CompiledRideArt? mount = alivePlayer
            ? MountRiding.ArtUnder(art, views.Terrain, views.Inventory, remote.EquippedWeaponId, remote.VisualEffects, remote.Position)
            : null;
        Vector2 foot = new(remote.Position.X, remote.Position.Y + radius);
        wade = InSpring(views.Terrain, foot, height, radius, aboard || mount is not null) ?? wade;
        bool still = !ActorGait.IsDrawnWalking(remote.Velocity) && remote.AttackAnimRemaining <= 0f;
        RestMode rest = !alivePlayer || wade.IsWading || !still ? RestMode.None : remote.Rest.Mode;
        return new ActorFooting(foot, mount?.ShadowRadius ?? radius, radius, mount?.Behind.WorldHeight ?? height, jump, aboard, aboard ? BoatAboard.ArtOf(art, remote.EquippedWeaponId) : null, wade, mount, rest)
        {
            InBed = alivePlayer && remote.Rest.InBed,
            OnWaterTile = views.Terrain.ChunkWorld.Water.GetWaterTierAt(remote.Position) != WaterDepthTier.Dry,
        };
    }

    // Where the server burns one: at the body's own position, as the slowing is read.
    private static WadingRenderer.Wade? InLava(IWorldTerrainView terrain, Vector2 position, float height, float radius, bool carried, float draught = 0f)
    {
        float depth = carried ? 0f : LavaWading.DepthAt(terrain.ChunkWorld, position);
        if (depth <= 0f)
        {
            return null;
        }

        if (draught > 0f)
        {
            return WadingRenderer.SwimmingMelt(depth, draught, height, radius);
        }

        WadingRenderer.Wade wade = WadingRenderer.Molten(depth, height, radius, 0);

        // A quarter of a ring is drawn where its widest reach is still lava.
        Vector2 widest = BodyRings.Radii(wade.HalfWidth, 1f);
        int arcs = 0;
        for (int arc = 0; arc < BodyRings.Arcs; arc++)
        {
            (float from, float sweep) = BodyRings.Arc(arc);
            float middle = from + (sweep * 0.5f);
            Vector2 at = position + new Vector2(MathF.Cos(middle) * widest.X, MathF.Sin(middle) * widest.Y);
            arcs |= LavaShore.IsInLava(terrain.ChunkWorld, at) ? 1 << arc : 0;
        }

        return wade with { RingArcs = arcs };
    }

    // A hot spring is no water of the terrain (ADR-213): only the picture stands a body in it to the waist.
    private static WadingRenderer.Wade? InSpring(IWorldTerrainView terrain, Vector2 foot, float height, float radius, bool carried) =>
        !carried && SpringPool.IsBathing(terrain.ChunkWorld, foot) ? WadingRenderer.Bathing(height, radius) : null;

    /// <summary>The rig a replicated actor is drawn with, and the colours of a player's look.</summary>
    public static bool TryRig(ICharacterProfile profile, in RemoteEntityView remote, IVectorArtLibrary art, out CompiledVectorRig? rig, out CharacterPalette palette)
    {
        rig = null;
        palette = CharacterPalette.Default;
        return remote.Kind switch
        {
            EntityKind.Player => CharacterLookResolver.TryResolve(art, profile.Races.Current, remote.Look, out rig, out palette),
            EntityKind.Npc => art.TryGetNpc(remote.ArchetypeId, out rig),
            EntityKind.Monster or EntityKind.Pet => art.TryGetMonster(remote.ArchetypeId, out rig),
            EntityKind.Projectile or EntityKind.LootDrop or _ => false,
        };
    }
}
