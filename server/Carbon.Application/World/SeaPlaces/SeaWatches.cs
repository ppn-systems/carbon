// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>
/// Watches the wrecks and temples players are near (ADR-211 D3, D4): raises the guards while the chest is shut, takes
/// them away when all are far, counts who fell and opens the chest when none is left. Call under the world lock.
/// </summary>
internal sealed class SeaWatches(
    SeaKnownPlaces known,
    WorldSimulation simulation,
    WorldTables tables,
    SeaGuardRaising raising,
    SeaChestFill fill,
    IWorldClock clock,
    ushort tickRate)
{
    /// <summary>Gets the place anchored on the tile, once a player has been near it.</summary>
    public bool TryGet(int tileX, int tileY, out SeaPlace? place) => known.TryGet(tileX, tileY, out place);

    /// <summary>Counts the fallen every tick; once a second finds places and moves their guards.</summary>
    public void StepLocked()
    {
        if (tables.Treasure?.Settings.SeaPlaces is not { } settings)
        {
            return;
        }

        bool isNewSecond = (clock.CurrentTick % tickRate) == 0UL;
        if (isNewSecond)
        {
            known.Discover(settings);
        }

        for (int i = 0; i < known.All.Count; i++)
        {
            SeaPlace place = known.All[i];
            bool isOut = place.Guards.Count > 0 || place.Champion != Entity.Null;
            if (isOut)
            {
                this.Count(place);
                if (place.Left == 0)
                {
                    fill.Cleared(place, settings);
                    continue;
                }
            }

            if (!isNewSecond)
            {
                continue;
            }

            float nearest = known.NearestTiles(place);
            if (place.Guards.Count > 0 || place.Champion != Entity.Null)
            {
                if (nearest > settings.LeaveTiles)
                {
                    raising.Withdraw(place);
                }
            }
            else if (nearest <= settings.RaiseTiles && known.IsShut(place))
            {
                raising.Raise(place, settings, nearest);
            }
        }
    }

    // A guard that is gone or dead was beaten: only Withdraw takes one away, and it forgets them.
    private void Count(SeaPlace place)
    {
        for (int i = place.Guards.Count - 1; i >= 0; i--)
        {
            if (this.IsGone(place.Guards[i]))
            {
                place.Guards.RemoveAt(i);
                place.Left--;
            }
        }

        if (place.Champion != Entity.Null && this.IsGone(place.Champion))
        {
            place.Champion = Entity.Null;
            place.ChampionLeft = false;
            place.Left--;
        }
    }

    private bool IsGone(Entity monster) =>
        !simulation.Entities.IsAlive(monster) ||
        (simulation.Entities.HasHealth(monster) && simulation.Entities.GetHealth(monster).IsDead);
}
