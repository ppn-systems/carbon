// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Shots;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Draws one replicated entity that is not loot: says which picture another player, a villager, a monster, a pet or a shot gets,
/// and draws those that need no rig.
/// </summary>
internal sealed class RemoteActorPresenter(IVectorArtLibrary? art, BodySigns signs, RemoteFigurePresenter figures)
{
    /// <summary>Gets where the head of the last figure drawn carries a hat, or <see langword="null"/>.</summary>
    public Vector2? HeadSeat => figures.HeadSeat;

    /// <summary>Forgets the head of the figure drawn before, for what is drawn by another.</summary>
    public void ForgetHeadSeat() => figures.ForgetHeadSeat();

    public void Draw(
        GeometryBatch batch,
        in FigureViews views,
        IWorldCombatView combat,
        in RemoteEntityView remote,
        ImpactPresenter impact,
        List<PointLight> lights,
        in DrawMoment drawn)
    {
        (ImpactFeelOptions feel, float animTime, bool plain) = (drawn.Feel, drawn.Time, drawn.Plain);
        figures.ForgetHeadSeat();
        if (remote.Kind == EntityKind.Projectile)
        {
            ProjectileRenderer.Draw(batch, in remote, lights, animTime, new ShotSettings(plain, feel.ReduceFlashes, feel.ReduceMotion));
            return;
        }

        ActorFooting footing = ActorFooting.Remote(views, in remote, art);
        if (footing.InBed && this.DrawSleeper(batch, in views, in remote, feel, animTime))
        {
            return;
        }

        if (!figures.Draw(batch, in views, combat, new FootedActor(in remote, in footing), impact, lights, in drawn))
        {
            DrawDisc(batch, in remote, footing.Foot, new Vector2(0f, -footing.Jump), footing.BodyRadius, signs, animTime);
        }
    }

    // Stands for a body that has no rig.
    private static void DrawDisc(
        GeometryBatch batch, in RemoteEntityView remote, Vector2 footPos, Vector2 jumpOffset, float radius, BodySigns signs, float animTime)
    {
        batch.FillCircle(remote.Position + jumpOffset, radius, new ColorRgba(250, 204, 21, 255));
        SignLevels levels = signs.Of(remote.NetworkId, remote.VisualEffects);
        ActorStatusPainter.DrawBehind(batch, footPos + jumpOffset, radius, radius * 2f, in levels, animTime, remote.NetworkId);
        ActorStatusPainter.Draw(batch, footPos + jumpOffset, radius, radius * 2f, in levels, animTime, remote.NetworkId);
    }

    // A player in a bed is drawn there, with nothing in hand and nothing worn over the blanket (ADR-206 D2).
    private bool DrawSleeper(
        GeometryBatch batch, in FigureViews views, in RemoteEntityView remote, ImpactFeelOptions feel, float animTime)
    {
        if (art is null || !CharacterLookResolver.TryResolve(art, views.Profile.Races.Current, remote.Look, out CompiledVectorRig? rig, out CharacterPalette palette))
        {
            return false;
        }

        Vector2 bodyFoot = remote.Rest.Body + new Vector2(0f, remote.Radius > 0f ? remote.Radius : 7f);
        SleeperPainter.Draw(batch, art, rig!, palette, remote.Rest, bodyFoot, views.Terrain.ChunkWorld.TileSize, feel.ReduceMotion ? 0f : animTime);
        SleeperPainter.DrawSigns(batch, remote.Rest, views.Terrain.ChunkWorld.TileSize, animTime);
        return true;
    }

    // A dead player lies where they fell until they respawn (ADR-031).
    internal static bool IsDead(in RemoteEntityView remote) =>
        remote.Kind == EntityKind.Player && remote.MaxHealth > 0f && remote.CurrentHealth <= 0f;
}
