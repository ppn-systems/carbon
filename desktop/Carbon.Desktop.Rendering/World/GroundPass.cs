// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Draws what lies on the ground under everything that stands (SRP): shadows of trees, props and actors, the markers
/// under actors, the marks of drops and the danger zones of attacks. Nothing here can cover a body.
/// </summary>
internal sealed class GroundPass(LootDropTracker loot)
{
    /// <summary>Peak alpha of the sun shadow of a prop that is not a tree.</summary>
    private const float PropShadowDarkness = 55f;

    private readonly GroundMarkerRenderer _markers = new();
    private readonly SlowEffectTrail _slowTrail = new();
    private readonly MonsterEffectTints _monsterTints = new();
    private float _trailTime;

    /// <summary>The fade of the villagers' markers (tests).</summary>
    internal GroundMarkerRenderer Markers => _markers;

    /// <summary>The sun shadow of a tree, from the trunk's foot, as long as its crown is high.</summary>
    public static void DrawTreeShadow(GeometryBatch batch, in SunShadow.State sun, in MapProp tree) =>
        SunShadow.Draw(batch, in sun, new Vector2(tree.WorldPositionX, tree.WorldPositionY + (10f * tree.Scale)), tree.CanopyRadius * 0.75f, -2f * tree.CanopyOffsetY, 62f);

    /// <summary>Whether a prop that is no tree is solid enough to stand on a shadow.</summary>
    public static bool CastsShadow(MapPropKind kind) => kind is
        MapPropKind.Bush or MapPropKind.DryBush or MapPropKind.Cactus or MapPropKind.Boulder or MapPropKind.BasaltPillar or
        MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.GoldVein or MapPropKind.SilverVein or MapPropKind.CoalDeposit or
        MapPropKind.EmberiteVein or MapPropKind.StarfallVein or MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal or
        MapPropKind.StalagmiteSpire;

    /// <summary>The contact and sun shadow of something standing that is no tree and no actor.</summary>
    public static void DrawPropShadow(GeometryBatch batch, in SunShadow.State sun, Vector2 foot, float radius)
    {
        SunShadow.Draw(batch, in sun, foot, radius * 0.8f, radius * 1.6f, PropShadowDarkness);
        ActorFeedbackRenderer.DrawContactShadow(batch, foot, radius);
    }

    /// <summary>Shadows, markers, drop marks and then the danger zones of everyone who stands on the ground.</summary>
    public void DrawActors(
        GeometryBatch batch,
        IWorldReadModel world,
        List<Entity> entities,
        List<RemoteEntityView> remotes,
        IVectorArtLibrary? art,
        in SunShadow.State sun,
        ImpactFeelOptions feel,
        bool previewDowned,
        bool plain,
        float animTime,
        float dt)
    {
        for (int i = 0; i < entities.Count; i++)
        {
            if (ActorFooting.TryLocal(world, entities[i], art, previewDowned, animTime, out ActorFooting footing))
            {
                this.DrawLocal(batch, world, in footing, in sun, feel, animTime);
            }
        }

        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind == EntityKind.Projectile)
            {
                continue;
            }

            if (remote.Kind == EntityKind.LootDrop)
            {
                LootLook look = new(
                    LootDropRenderer.RarityOf(world.Items.Rules, in remote),
                    loot.Pose(remote.NetworkId, animTime, feel.ReduceMotion),
                    animTime,
                    feel.ReduceFlashes,
                    feel.ReduceMotion,
                    plain);
                LootDropRenderer.DrawGround(batch, in remote, in look);
                continue;
            }

            ActorFooting footing = ActorFooting.Remote(world, in remote, art);
            if (footing.IsGrounded)
            {
                ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footing.Foot, footing.Radius, footing.Height, footing.Jump);
            }

            if (remote.Kind == EntityKind.Npc)
            {
                _markers.DrawVillager(batch, remote.NetworkId, in footing, remote.Position, playerPos, dt);
            }
            else if (remote.Kind == EntityKind.Monster && remote.NetworkId == world.LockedTargetNetworkId)
            {
                GroundMarkerRenderer.DrawLock(batch, in footing, animTime, feel.ReduceFlashes);
            }

            GroundMarkerRenderer.DrawStatusRings(batch, in footing, remote.VisualEffects, animTime, feel.ReduceFlashes);
        }

        // Zones after every shadow and marker, so none of them hides where a blow reaches.
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && remote.Attack.IsActive)
            {
                float radius = remote.Radius > 0f ? remote.Radius : 7f;
                // ADR-036 D10: the zone takes the colour of the effect the monster can apply (green for poison).
                AttackTelegraphRenderer.Draw(batch, new Vector2(remote.Position.X, remote.Position.Y + radius), remote.Attack, animTime, _monsterTints.Resolve(world, remote.ArchetypeId), feel, plain);
            }
        }
    }

    private void DrawLocal(GeometryBatch batch, IWorldReadModel world, in ActorFooting footing, in SunShadow.State sun, ImpactFeelOptions feel, float animTime)
    {
        (bool slowed, ActorVisualEffectMask effects) = WorldActorRenderer.ResolveLocalStatusVisuals(world);
        _slowTrail.Update(footing.Foot, animTime - _trailTime, slowed);
        _trailTime = animTime;
        _slowTrail.Draw(batch, footing.Radius * 1.1f);
        if (footing.IsGrounded)
        {
            ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footing.Foot, footing.Radius, footing.Height, footing.Jump);
            GroundMarkerRenderer.DrawSelf(batch, in footing, animTime, feel.ReduceFlashes);
        }

        GroundMarkerRenderer.DrawStatusRings(batch, in footing, effects, animTime, feel.ReduceFlashes);
    }
}
