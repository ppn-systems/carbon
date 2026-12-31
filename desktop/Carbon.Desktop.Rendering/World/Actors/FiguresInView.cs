// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Collects the figures of a frame: the hero, the dying and the others in view, their glow and their feet.</summary>
internal sealed class FiguresInView(IFigureArt art, LootDropTracker loot, ImpactPresenter impact, GrassBend grass) : IDepthSource
{
    private const float Margin = 64f;

    private readonly List<Entity> _entities = new(128);
    private readonly List<Vector2> _places = new(128);
    private readonly List<float> _depths = new(128);
    private readonly List<RemoteEntityView> _remotes = new(128);
    private readonly List<PointLight> _lights = new(32);
    private readonly FootLights _feet = new();
    private bool _underground;
    private float _tileSize;

    /// <summary>Gets the entities of the hero's own simulation.</summary>
    public List<Entity> Entities => _entities;

    /// <summary>Gets the other figures in view.</summary>
    public List<RemoteEntityView> Remotes => _remotes;

    /// <summary>Gets how many figures are falling.</summary>
    public int Dying { get; private set; }

    public void Collect(in WorldFrame frame, in FigureViews views, in HeroViews own, IWorldDyingMonsterView dead)
    {
        _entities.Clear();
        _places.Clear();
        _depths.Clear();
        _remotes.Clear();
        _lights.Clear();
        _feet.Clear();
        _underground = views.Terrain.WorldKind == WorldKind.Dungeon;
        grass.Clear(frame.Hero);

        _tileSize = views.Terrain.ChunkWorld.TileSize;
        this.CollectOwn(views.Terrain, own.Combat);

        // The dying first: what they dropped is held until they lie on the ground.
        DyingMonsterPresenter dying = art.Actors.Dying;
        this.Dying = dying.Collect(dead, in views, own.Combat, impact, new DrawMoment(frame.Feel, frame.Time, frame.Plain));
        for (int i = 0; i < this.Dying; i++)
        {
            loot.NoteDeath(dying.IdOf(i), dying.FootOf(i), frame.Time + dying.LandingIn(i));
            RemoteEntityView falling = dying.EntityOf(i);
            this.Glow(in falling, dying.FrameOf(i).Light, frame.Time);
        }

        IReadOnlyList<RemoteEntityView> remotes = views.Terrain.RemoteEntities;
        loot.Observe(remotes, frame.Hero, frame.Time);
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            // An angler outside the view is drawn while the float of their line is in it (ADR-153 D11).
            bool inView = frame.View.Reaches(remote.Position, Margin) ||
                (remote.Cast.Cast != SeenCast.None &&
                    frame.View.Reaches(CastDirector.WaterOf(remote.Cast.TileX, remote.Cast.TileY, views.Terrain.ChunkWorld.TileSize), Margin) &&
                    SeenCastStory.MomentOf(remote.Cast, frame.Feel.ReduceMotion) != CastMoment.None);
            if (inView && !(remote.Kind == EntityKind.LootDrop && loot.IsHeld(remote.NetworkId)))
            {
                _remotes.Add(remote);
                grass.Add(remote.Position);
                this.Glow(in remote, 1f, frame.Time);
            }
        }

        _feet.HandNearestTo(_lights, frame.Hero);

        // The arrivals and phases of the monsters in view move on here; the passes only draw them.
        art.Actors.Spectacle.Collect(in views, _remotes, impact, frame.Feel, frame.Plain, frame.Dt);
    }

    /// <summary>Hands over the lights of the figures, at the point of the frame where they belong.</summary>
    public void HandLightsTo(List<PointLight> lights) => lights.AddRange(_lights);

    /// <summary>
    /// Puts the hero, then the dying, then the others into the depth order. A collapsing monster stays at its own depth:
    /// whoever stands in front of it covers it.
    /// </summary>
    public void AddDepths(DepthOrder order)
    {
        ReadOnlySpan<Vector2> places = CollectionsMarshal.AsSpan(_places);
        for (int i = 0; i < places.Length; i++)
        {
            order.Add(new DepthKey(_depths[i], DepthKind.LocalEntity, i, places[i]));
        }

        DyingMonsterPresenter dying = art.Actors.Dying;
        for (int i = 0; i < this.Dying; i++)
        {
            Vector2 foot = dying.FootOf(i);
            order.Add(new DepthKey(foot.Y, DepthKind.DyingMonster, i, foot));
        }

        for (int i = 0; i < _remotes.Count; i++)
        {
            RemoteEntityView remote = _remotes[i];
            float line = remote.Rest.Depth(remote.Position.Y + remote.Radius, _tileSize);
            order.Add(new DepthKey(line, DepthKind.RemoteEntity, i, remote.Position));
        }
    }

    private void CollectOwn(IWorldTerrainView terrain, IWorldCombatView combat)
    {
        WorldSimulation simulation = terrain.Simulation;
        ReadOnlySpan<Entity> active = simulation.Entities.ActiveEntitiesSpan;
        for (int i = 0; i < active.Length; i++)
        {
            Entity entity = active[i];
            if (!simulation.Entities.HasTransform(entity) || !simulation.Entities.HasCollider(entity))
            {
                continue;
            }

            ref readonly Transform2D transform = ref simulation.Entities.GetTransform(entity);
            ref readonly Collider2D collider = ref simulation.Entities.GetCollider(entity);
            _entities.Add(entity);
            _places.Add(transform.Position);
            float line = transform.Position.Y + collider.Radius;
            _depths.Add(entity == combat.LocalPlayer ? combat.Needs.RestPicture.Depth(line, _tileSize) : line);
            grass.Add(transform.Position);
        }
    }

    private void Glow(in RemoteEntityView figure, float share, float time)
    {
        if (MonsterRankLight.TryGet(in figure, share, time, out PointLight light))
        {
            _lights.Add(light);
        }
        else if (_underground && MonsterRankLight.TryGetFootLight(in figure, share, out PointLight foot))
        {
            _feet.Add(foot);
        }
    }
}
