// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.Rendering.World.Actors.Clouds;
using Carbon.App.Rendering.World.Actors.Mounts;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// Draws what lies on the ground under everything that stands (SRP): shadows of trees, props and actors, the markers
/// under actors, the marks of drops and the danger zones of attacks. Nothing here can cover a body.
/// </summary>
internal sealed class GroundPass(LootDropTracker loot, LoadedArt art)
{
    private readonly GroundMarkerRenderer _markers = new();
    private readonly SlowEffectTrail _slowTrail = new();
    private readonly BurningGroundMarks _burning = new();
    private float _trailTime;

    /// <summary>The sun shadow of a tree, from the trunk's foot, as long as its crown is high.</summary>
    public static void DrawTreeShadow(GeometryBatch batch, in SunShadow.State sun, in MapProp tree) =>
        SunShadow.Draw(batch, in sun, new Vector2(tree.WorldPositionX, tree.WorldPositionY + (10f * tree.Scale)), tree.CanopyRadius * 0.75f, -2f * tree.CanopyOffsetY, 62f);

    /// <summary>Whether a prop that is no tree is solid enough to stand on a shadow.</summary>
    public static bool CastsShadow(MapPropKind kind) => kind is
        MapPropKind.Bush or MapPropKind.DryBush or MapPropKind.Cactus or MapPropKind.Boulder or MapPropKind.GreatRock or MapPropKind.BasaltPillar or
        MapPropKind.CopperVein or MapPropKind.IronVein or MapPropKind.GoldVein or MapPropKind.SilverVein or MapPropKind.CoalDeposit or
        MapPropKind.EmberiteVein or MapPropKind.StarfallVein or MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal or
        MapPropKind.StalagmiteSpire;

    /// <summary>Where that shadow lies: a little under the middle of the art, or at the origin for art drawn up from its foot.</summary>
    public static Vector2 ShadowFoot(in MapProp prop) =>
        prop.StandsOnOrigin ? prop.WorldPosition : prop.WorldPosition + new Vector2(0f, prop.Radius * 0.45f);

    /// <summary>The wake of whoever wades and the dust of whoever jumps.</summary>
    public void DrawWakes(in WorldFrame frame, GeometryBatch batch)
    {
        art.Actors.DrawWakes(batch, frame.Chunks, frame.Hero, frame.Feel, frame.Time);
        art.Actors.DrawJumpDust(batch);
    }

    /// <summary>Shadows, markers, drop marks, then the danger zones of everyone who stands on the ground and of the dying.</summary>
    public void DrawActors(
        in WorldFrame frame, GeometryBatch batch, FiguresInView figures, in FigureViews views, in HeroViews own, ITravelSession travel)
    {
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
            if (ActorFooting.TryLocal(views, own, entities[i], art.Library, frame.Downed, animTime, out ActorFooting footing, frame.Feel.ReduceMotion))
            {
                this.DrawLocal(batch, own.Combat, in footing, in sun, mounts, feel, animTime);
                if (entities[i] == own.Combat.LocalPlayer)
                {
                    journeys.DrawOwn(batch, views.Terrain, travel, footing.Foot, animTime, feel.ReduceMotion, feel.ReduceFlashes);
                }
            }
        }

        Vector2 playerPos = views.Terrain.LocalPlayerInterpolatedPosition;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind == EntityKind.Projectile)
            {
                continue;
            }

            if (remote.Kind == EntityKind.LootDrop)
            {
                LootLook look = LootLook.Of(views.Inventory.Items.Rules, in remote, loot, animTime, feel, plain);
                LootDropRenderer.DrawGround(batch, in remote, in look);
                continue;
            }

            ActorFooting footing = ActorFooting.Remote(views, in remote, art.Library);
            FlightClouds clouds = art.Actors.Clouds;
            if (clouds.IsAloft(remote.NetworkId))
            {
                footing = FlightClouds.Aloft(in footing);
            }

            // The shadow of an arriving figure goes where it goes and grows with it.
            (Vector2 shift, float size) = spectacle.TryGet(remote.NetworkId, out ArrivalFigure stage)
                ? (stage.Frame.Offset, stage.Frame.Shadow)
                : (Vector2.Zero, 1f);
            if (footing.IsGrounded && size > 0f)
            {
                float cast = size * (footing.IsRiding ? mounts.ShadowScale(remote.NetworkId) : 1f);
                DrawShadow(batch, in sun, footing.Foot + shift, in footing, cast, size, clouds.Presence(remote.NetworkId));
            }

            if (remote.Kind == EntityKind.Npc)
            {
                _markers.DrawVillager(batch, remote.NetworkId, in footing, remote.Position, playerPos, frame.Chunks.Hand, frame.Dt);
            }
            else if (remote.Kind == EntityKind.Monster && remote.NetworkId == own.Combat.LockedTargetNetworkId)
            {
                GroundMarkerRenderer.DrawLock(batch, in footing, animTime, feel.ReduceFlashes);
            }

            GroundMarkerRenderer.DrawStatusRings(batch, in footing, remote.VisualEffects, animTime, feel.ReduceFlashes);
            if ((remote.VisualEffects & ActorVisualEffectMask.Preparing) != 0)
            {
                journeys.DrawOther(batch, views.Terrain, remote.NetworkId, footing.Foot, animTime, feel.ReduceMotion, feel.ReduceFlashes);
            }
        }

        // The squares of arrivals and phases that lie flat, over the shadows.
        spectacle.DrawGround(batch);

        // What still burns lies under the zones of the blows that are coming.
        _burning.Update(views.Terrain.RemoteEntities, own.Combat.Monsters.Current, frame.Dt);
        _burning.Draw(batch, animTime, feel.ReduceMotion);

        // Zones after every shadow and marker, so none of them hides where a blow reaches.
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && (remote.Attack.IsActive || remote.Attack.StrikeSeconds < MathF.Max(AttackTelegraphRenderer.StrikeFlashSeconds, StrikeBursts.Seconds)))
            {
                Vector2 foot = ActorFooting.Remote(views, in remote, art.Library).Foot;
                AttackTelegraphRenderer.Draw(batch, foot, remote.Attack, animTime, feel: feel, plain: plain);
                StrikeBurstRenderer.DrawGround(batch, foot, remote.Attack, feel.ReduceMotion, remote.ArchetypeId);
            }
        }

        art.Actors.Dying.DrawShadows(batch, figures.Dying, in sun);
    }

    // The shadow of one who flies is their cloud's, gathering with it.
    private static void DrawShadow(
        GeometryBatch batch, in SunShadow.State sun, Vector2 foot, in ActorFooting footing, float radiusScale, float heightScale, float cloud)
    {
        float radius = float.Lerp(footing.Radius * radiusScale, FlightCloudLook.ShadowRadius, cloud);
        float height = float.Lerp(footing.Height * heightScale, FlightCloudLook.ShadowHeight, cloud);
        ActorFeedbackRenderer.DrawActorShadow(batch, in sun, foot, radius, height, footing.Jump);
    }

    private void DrawLocal(GeometryBatch batch, IWorldCombatView combat, in ActorFooting footing, in SunShadow.State sun, MountChoreography mounts, ImpactFeelOptions feel, float animTime)
    {
        // ADR-202 D11: who looks on casts no shadow and has no ring at their feet.
        if (combat.Death.IsLookingOn)
        {
            return;
        }

        (bool slowed, ActorVisualEffectMask effects) = WorldActorRenderer.ResolveLocalStatusVisuals(combat);
        _slowTrail.Update(footing.Foot, animTime - _trailTime, slowed);
        _trailTime = animTime;
        _slowTrail.Draw(batch, footing.Radius * 1.1f);
        if (footing.IsGrounded)
        {
            float size = footing.IsRiding ? mounts.ShadowScale(LocalActorPresenter.LocalActorTrackKey) : 1f;
            DrawShadow(batch, in sun, footing.Foot, in footing, size, 1f, art.Actors.Clouds.Presence(LocalActorPresenter.LocalActorTrackKey));
            GroundMarkerRenderer.DrawSelf(batch, in footing, animTime, feel.ReduceFlashes);
        }

        GroundMarkerRenderer.DrawStatusRings(batch, in footing, effects, animTime, feel.ReduceFlashes);
    }
}
