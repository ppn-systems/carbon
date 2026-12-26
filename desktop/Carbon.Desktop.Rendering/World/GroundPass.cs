// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;
using Carbon.Simulation.ECS;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Draws what lies on the ground under everything that stands (SRP): shadows of trees, props and actors, the markers
/// under actors, the marks of drops and the danger zones of attacks. Nothing here can cover a body.
/// </summary>
internal sealed class GroundPass(LootDropTracker loot, LoadedArt art)
{
    /// <summary>Peak alpha of the sun shadow of a prop that is not a tree.</summary>
    private const float PropShadowDarkness = 55f;

    private readonly GroundMarkerRenderer _markers = new();
    private readonly SlowEffectTrail _slowTrail = new();
    private readonly MonsterEffectTints _monsterTints = new();
    private float _trailTime;

    /// <summary>The sun shadow of a tree, from the trunk's foot, as long as its crown is high.</summary>
    public static void DrawTreeShadow(GeometryBatch batch, in SunShadow.State sun, in MapProp tree) =>
        SunShadow.Draw(batch, in sun, new Vector2(tree.WorldPositionX, tree.WorldPositionY + (10f * tree.Scale)), tree.CanopyRadius * 0.75f, -2f * tree.CanopyOffsetY, 62f);

    /// <summary>Whether a prop that is no tree is solid enough to stand on a shadow.</summary>
    public static bool CastsShadow(MapPropKind kind) => kind is
        MapPropKind.Bush or MapPropKind.DryBush or MapPropKind.Cactus or MapPropKind.Boulder or MapPropKind.BasaltPillar or
        MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.GoldVein or MapPropKind.SilverVein or MapPropKind.CoalDeposit or
        MapPropKind.EmberiteVein or MapPropKind.StarfallVein or MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal or
        MapPropKind.StalagmiteSpire;

    /// <summary>Where that shadow lies: a little under the middle of the art, or at the origin for art drawn up from its foot.</summary>
    public static Vector2 ShadowFoot(in MapProp prop) =>
        prop.StandsOnOrigin ? prop.WorldPosition : prop.WorldPosition + new Vector2(0f, prop.Radius * 0.45f);

    /// <summary>The contact and sun shadow of something standing that is no tree and no actor.</summary>
    public static void DrawPropShadow(GeometryBatch batch, in SunShadow.State sun, Vector2 foot, float radius)
    {
        SunShadow.Draw(batch, in sun, foot, radius * 0.8f, radius * 1.6f, PropShadowDarkness);
        ActorFeedbackRenderer.DrawContactShadow(batch, foot, radius);
    }

    /// <summary>The wake of whoever wades and the dust of whoever jumps.</summary>
    public void DrawWakes(in WorldFrame frame, GeometryBatch batch)
    {
        art.Actors.DrawWakes(batch, frame.Chunks, frame.Hero, frame.Feel, frame.Time);
        art.Actors.DrawJumpDust(batch);
    }

    /// <summary>Shadows, markers, drop marks, then the danger zones of everyone who stands on the ground and of the dying.</summary>
    public void DrawActors(in WorldFrame frame, GeometryBatch batch, FiguresInView figures)
    {
        IWorldReadModel world = frame.World;
        SunShadow.State sun = frame.Sun;
        ImpactFeelOptions feel = frame.Feel;
        float animTime = frame.Time;
        bool plain = frame.Plain;
        MonsterSpectacle spectacle = art.Actors.Spectacle;
        MountChoreography mounts = art.Actors.Mounts;
        List<Entity> entities = figures.Entities;
        List<RemoteEntityView> remotes = figures.Remotes;
        JourneyStage journeys = art.Journeys;
        journeys.Begin();
        for (int i = 0; i < entities.Count; i++)
        {
            if (ActorFooting.TryLocal(world, entities[i], art.Library, frame.Downed, animTime, out ActorFooting footing))
            {
                this.DrawLocal(batch, world, in footing, in sun, mounts, feel, animTime);
                if (entities[i] == world.LocalPlayer)
                {
                    journeys.DrawOwn(batch, world, footing.Foot, animTime, feel.ReduceMotion, feel.ReduceFlashes);
                }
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
                LootLook look = LootLook.Of(world.Items.Rules, in remote, loot, animTime, feel, plain);
                LootDropRenderer.DrawGround(batch, in remote, in look);
                continue;
            }

            ActorFooting footing = ActorFooting.Remote(world, in remote, art.Library);
            // The shadow of an arriving figure goes where it goes and grows with it.
            (Vector2 shift, float size) = spectacle.TryGet(remote.NetworkId, out ArrivalFigure stage)
                ? (stage.Frame.Offset, stage.Frame.Shadow)
                : (Vector2.Zero, 1f);
            if (footing.IsGrounded && size > 0f)
            {
                ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footing.Foot + shift, footing.Radius * size * (footing.IsRiding ? mounts.ShadowScale(remote.NetworkId) : 1f), footing.Height * size, footing.Jump);
            }

            if (remote.Kind == EntityKind.Npc)
            {
                _markers.DrawVillager(batch, remote.NetworkId, in footing, remote.Position, playerPos, frame.Dt);
            }
            else if (remote.Kind == EntityKind.Monster && remote.NetworkId == world.LockedTargetNetworkId)
            {
                GroundMarkerRenderer.DrawLock(batch, in footing, animTime, feel.ReduceFlashes);
            }

            GroundMarkerRenderer.DrawStatusRings(batch, in footing, remote.VisualEffects, animTime, feel.ReduceFlashes);
            if ((remote.VisualEffects & ActorVisualEffectMask.Preparing) != 0)
            {
                journeys.DrawOther(batch, world, remote.NetworkId, footing.Foot, animTime, feel.ReduceMotion, feel.ReduceFlashes);
            }
        }

        // The squares of arrivals and phases that lie flat, over the shadows.
        spectacle.DrawGround(batch);

        // Zones after every shadow and marker, so none of them hides where a blow reaches.
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && (remote.Attack.IsActive || remote.Attack.StrikeSeconds < MathF.Max(AttackTelegraphRenderer.StrikeFlashSeconds, StrikeBursts.Seconds)))
            {
                Vector2 foot = ActorFooting.Remote(world, in remote, art.Library).Foot;
                // ADR-036 D10: the zone takes the colour of the effect the monster can apply (green for poison).
                AttackTelegraphRenderer.Draw(batch, foot, remote.Attack, animTime, _monsterTints.Resolve(world, remote.ArchetypeId), feel, plain);
                StrikeBurstRenderer.DrawGround(batch, foot, remote.Attack, feel.ReduceMotion);
            }
        }

        art.Actors.Dying.DrawShadows(batch, figures.Dying, in sun);
    }

    private void DrawLocal(GeometryBatch batch, IWorldReadModel world, in ActorFooting footing, in SunShadow.State sun, MountChoreography mounts, ImpactFeelOptions feel, float animTime)
    {
        (bool slowed, ActorVisualEffectMask effects) = WorldActorRenderer.ResolveLocalStatusVisuals(world);
        _slowTrail.Update(footing.Foot, animTime - _trailTime, slowed);
        _trailTime = animTime;
        _slowTrail.Draw(batch, footing.Radius * 1.1f);
        if (footing.IsGrounded)
        {
            float size = footing.IsRiding ? mounts.ShadowScale(LocalActorPresenter.LocalActorTrackKey) : 1f;
            ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footing.Foot, footing.Radius * size, footing.Height, footing.Jump);
            GroundMarkerRenderer.DrawSelf(batch, in footing, animTime, feel.ReduceFlashes);
        }

        GroundMarkerRenderer.DrawStatusRings(batch, in footing, effects, animTime, feel.ReduceFlashes);
    }
}
