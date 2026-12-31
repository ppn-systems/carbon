// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Spawning;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>
/// Plays the arrivals (ADR-134) of the monsters in view: what an arrival takes from the world (the side it comes from, the
/// tile under it) is read once, the picture itself is <see cref="ArrivalPerformance"/>'s. Fixed storage, no allocation.
/// </summary>
internal sealed class ArrivalPresenter(IVectorArtLibrary? art)
{
    private const int Tracked = 32;
    private const float ThumpTrauma = 0.35f;
    private const float ThumpSight = 400f;

    private readonly Arrival[] _arrivals = new Arrival[Tracked];
    private int _count;

    /// <summary>Takes this frame's arrivals, bosses first, so that the budget of squares serves them first.</summary>
    public void Collect(IWorldReadModel world, IReadOnlyList<RemoteEntityView> remotes, ImpactPresenter impact, ImpactFeelOptions feel, bool low, SpectacleCells cells)
    {
        Span<Arrival> before = stackalloc Arrival[_count];
        _arrivals.AsSpan(0, _count).CopyTo(before);
        _count = 0;
        if (art is null)
        {
            return;
        }

        this.Take(world, remotes, before, impact, feel, low, cells, bosses: true);
        this.Take(world, remotes, before, impact, feel, low, cells, bosses: false);
    }

    /// <summary>Gets the figure of <paramref name="networkId"/> while it arrives.</summary>
    public bool TryGet(ulong networkId, out ArrivalFigure figure)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_arrivals[i].NetworkId == networkId)
            {
                figure = new ArrivalFigure(_arrivals[i].Frame, _arrivals[i].Ground, null, 0f);
                return true;
            }
        }

        figure = default;
        return false;
    }

    private void Take(
        IWorldReadModel world,
        IReadOnlyList<RemoteEntityView> remotes,
        ReadOnlySpan<Arrival> before,
        ImpactPresenter impact,
        ImpactFeelOptions feel,
        bool low,
        SpectacleCells cells,
        bool bosses)
    {
        for (int i = 0; i < remotes.Count && _count < Tracked; i++)
        {
            RemoteEntityView monster = remotes[i];
            bool boss = monster.Rank == MonsterRank.Boss;
            if (monster.Kind != EntityKind.Monster || boss != bosses || !ArrivalBeats.IsArriving(monster.Rank, monster.ArrivalSeconds) ||
                !art!.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig) || rig.Arrival is not ArrivalKind way)
            {
                continue;
            }

            Arrival arrival = Known(before, monster.NetworkId, out Arrival known) ? known : this.Meet(world, remotes, in monster);
            float height = ActorClipResolver.DrawnHeight(rig, in monster);
            ArrivalSubject subject = new(
                monster.ArrivalSeconds,
                MonsterArrival.SecondsOf(monster.Rank),
                boss,
                MathF.Max(monster.Radius * 1.4f, height * 0.28f),
                height,
                arrival.Away,
                rig.Flies,
                ImpactMaterialColors.Body(rig.ImpactMaterial),
                ImpactMaterialColors.Glint(rig.ImpactMaterial),
                arrival.Tile,
                monster.NetworkId);
            ArrivalStyle style = new(feel.ReduceMotion, feel.ReduceFlashes, low);

            ArrivalCells squares = cells.Open();
            ArrivalPerformance.Cells(way, in subject, in style, ref squares);
            cells.Close(monster.NetworkId, arrival.Ground, in squares);

            if (boss && arrival.Seconds < ArrivalBeats.ThumpSeconds && monster.ArrivalSeconds >= ArrivalBeats.ThumpSeconds &&
                feel.ScreenShake && !feel.ReduceMotion &&
                Vector2.DistanceSquared(world.LocalPlayerInterpolatedPosition, arrival.Ground) <= ThumpSight * ThumpSight)
            {
                impact.AddTrauma(ThumpTrauma);
            }

            arrival.Seconds = monster.ArrivalSeconds;
            arrival.Frame = ArrivalPerformance.Pose(way, in subject, in style);
            _arrivals[_count++] = arrival;
        }
    }

    private static bool Known(ReadOnlySpan<Arrival> before, ulong networkId, out Arrival arrival)
    {
        foreach (Arrival entry in before)
        {
            if (entry.NetworkId == networkId)
            {
                arrival = entry;
                return true;
            }
        }

        arrival = default;
        return false;
    }

    // What is read once: where the nearest player stands, and the tile the newcomer comes out of or onto.
    private Arrival Meet(IWorldReadModel world, IReadOnlyList<RemoteEntityView> remotes, in RemoteEntityView monster)
    {
        Vector2 ground = ActorFooting.Remote(world, in monster, art).Foot;
        Vector2 player = world.LocalPlayerInterpolatedPosition;
        float nearest = Vector2.DistanceSquared(player, monster.Position);
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Player && Vector2.DistanceSquared(remotes[i].Position, monster.Position) < nearest)
            {
                player = remotes[i].Position;
                nearest = Vector2.DistanceSquared(player, monster.Position);
            }
        }

        Vector2 away = monster.Position - player;
        ArrivalGround under = new(
            GroundColour.At(world, art, monster.Position),
            ActorFooting.Remote(world, in monster, art).Wade.IsWading);
        return new Arrival
        {
            NetworkId = monster.NetworkId,
            Ground = ground,
            Away = away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : new Vector2(0f, -1f),
            Tile = under,
            Seconds = monster.ArrivalSeconds,
        };
    }

    private struct Arrival
    {
        public ulong NetworkId;
        public Vector2 Ground;
        public Vector2 Away;
        public ArrivalGround Tile;
        public float Seconds;
        public ArrivalFrame Frame;
    }
}
