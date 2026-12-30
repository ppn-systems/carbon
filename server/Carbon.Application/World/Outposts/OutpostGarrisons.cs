// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Damage;
using Carbon.Application.World.Core.Time;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// Watches the outposts players are near (ADR-205): raises and withdraws their garrisons as <see cref="OutpostState"/>
/// says and counts who fell. Call under the world lock.
/// </summary>
internal sealed class OutpostGarrisons(
    WorldSimulation simulation,
    OutpostPlaces places,
    OutpostCrowd crowd,
    OutpostRaising raising,
    OutpostDocument settings,
    WorldTicks ticks)
{
    // How long the guards are seen running before they are gone.
    private const int FleeSeconds = 6;

    /// <summary>Gets or sets what mends a banner; the building rules are made after the outposts.</summary>
    public StructureStrikes? Strikes { get; set; }

    /// <summary>Counts the fallen every tick; once a second finds places and moves garrisons.</summary>
    public void StepLocked()
    {
        ulong tick = ticks.Now;
        bool isNewSecond = ticks.IsWholeSecond;
        if (isNewSecond)
        {
            places.Discover();
        }

        for (int i = 0; i < places.Count; i++)
        {
            OutpostPlace place = places[i];
            if (place.State.IsOut)
            {
                this.Count(place, tick);
            }

            if (!isNewSecond)
            {
                continue;
            }

            float nearest = crowd.NearestTiles(place);
            if (place.State.Status == OutpostStatus.Freed)
            {
                if (place.Guards.Count > 0 && (tick >= place.GoneAtTick || nearest > settings.ViewTiles))
                {
                    raising.Withdraw(place);
                }

                continue;
            }

            OutpostMove move = place.State.Step(tick, nearest);

            // A held place has a whole banner: blows of an earlier visit go with its losses.
            if (place.State.Status == OutpostStatus.Held && nearest <= settings.RaiseTiles)
            {
                this.Strikes?.MendByWorldRule(place.Site.TileX, place.Site.TileY);
            }

            switch (move)
            {
                case OutpostMove.Raise:
                    if (place.State.GuardsLeft == place.State.Size && place.State.Status == OutpostStatus.Held)
                    {
                        place.Fighters.Clear();
                    }

                    raising.Raise(place, tick, isSeen: nearest <= settings.ViewTiles);
                    break;
                case OutpostMove.Withdraw:
                    raising.Withdraw(place);
                    break;
                case OutpostMove.None:
                default:
                    break;
            }
        }
    }

    /// <summary>Names the leaders that came out this tick.</summary>
    public void NameLocked()
    {
        for (int i = 0; i < places.Count; i++)
        {
            raising.Name(places[i]);
        }
    }

    /// <summary>Turns the garrison of a fallen place to run; whoever is left is taken away a little later (D6).</summary>
    public void Rout(OutpostPlace place)
    {
        raising.Scatter(place);
        place.GoneAtTick = ticks.Now + SimulationTicks.CutOff(FleeSeconds, ticks.Rate);
    }

    // A monster of the garrison that is gone or dead was killed: only Withdraw takes one away, and it forgets them.
    private void Count(OutpostPlace place, ulong tick)
    {
        for (int i = place.Guards.Count - 1; i >= 0; i--)
        {
            if (this.IsGone(place.Guards[i]))
            {
                place.Guards.RemoveAt(i);
                place.State.GuardFell(tick);
                crowd.NoteFighters(place);
            }
        }

        if (place.Leader != Entity.Null && this.IsGone(place.Leader))
        {
            place.Leader = Entity.Null;
            place.State.LeaderFell(tick);
            crowd.NoteFighters(place);
        }
    }

    private bool IsGone(Entity monster) =>
        !simulation.Entities.IsAlive(monster) ||
        (simulation.Entities.HasHealth(monster) && simulation.Entities.GetHealth(monster).IsDead);
}
